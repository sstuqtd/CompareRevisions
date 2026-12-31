using System.Buffers;
using System.IO.Hashing;
using System.Text;

namespace CompareRevisions.Core;

public sealed class ContentComparer
{
    private readonly ComparisonMode _mode;
    private readonly TextRules? _rules;
    public ContentComparer(CompareOptions options)
    {
        _mode = options.Mode;
        if (_mode == ComparisonMode.Rules) _rules = new(options.Rules);
    }

    public ComparisonRow Compare(PathChange entry, string a, string b, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        long left = new FileInfo(a).Length, right = new FileInfo(b).Length;
        ComparisonRow Row(bool equal, LocalMessage detail, uint? crcA = null, uint? crcB = null, long? first = null)
        {
            ResultKind kind = equal ? (entry.PropertyChanged ? ResultKind.Properties : ResultKind.Equal) : ResultKind.Modified;
            if (entry.PropertyChanged) detail = Msg("PropsChanged",detail);
            return new(entry, kind, detail, left, right, crcA, crcB, first);
        }

        if (_mode == ComparisonMode.Crc32)
        {
            uint crcA = Crc(a, token), crcB = Crc(b, token);
            bool same = left == right && crcA == crcB;
            return Row(same, $"CRC-32  {crcA:X8}  {(same ? "=" : "→")}  {crcB:X8}", crcA, crcB);
        }

        LocalMessage? reason = null;
        if (_rules != null)
        {
            var fa = TextFiles.Identify(a, entry.Path,_rules.LegacyCodePage);
            var fb = TextFiles.Identify(b, entry.Path,_rules.LegacyCodePage);
            if (fa != null && fb != null)
            {
                try
                {
                    if (!_rules.IgnoreEncoding && fa.DisplayName != fb.DisplayName)
                        return Row(false, Msg("EncodingDiff",fa.DisplayName,fb.DisplayName));
                    using var la = TextFiles.Lines(a, fa, _rules, token).GetEnumerator();
                    using var lb = TextFiles.Lines(b, fb, _rules, token).GetEnumerator();
                    while (true)
                    {
                        bool ma = la.MoveNext(), mb = lb.MoveNext();
                        if (!ma && !mb) return Row(true, Msg("RulesEqual"));
                        if (!ma || !mb) return Row(false, Msg("LineCountDiff"));
                        if (la.Current.Key != lb.Current.Key)
                        {
                            return Row(false, la.Current.Number == lb.Current.Number
                                ? Msg("TextLineDiff",la.Current.Number)
                                : Msg("TextLinePair",la.Current.Number,lb.Current.Number));
                        }
                    }
                }
                catch (DecoderFallbackException) { reason = Msg("DecodeError"); }
                catch (NonTextException ex) { reason = ex.Reason; }
            }
            else reason = Msg("BinaryData");
        }

        long? offset = FirstDifference(a, b, token);
        var details = offset == null ? Msg("ByteEqual") : Msg("ByteDiff",offset);
        return Row(offset == null, reason == null ? details : Msg("ByteFallback",reason,details), first: offset);
    }

    public static uint Crc(string file, CancellationToken token)
    {
        using var input = File.OpenRead(file);
        var crc = new Crc32();
        byte[] buffer = ArrayPool<byte>.Shared.Rent(128 * 1024);
        try
        {
            int count;
            while ((count = input.Read(buffer)) != 0)
            {
                token.ThrowIfCancellationRequested();
                crc.Append(buffer.AsSpan(0, count));
            }
            return crc.GetCurrentHashAsUInt32();
        }
        finally { ArrayPool<byte>.Shared.Return(buffer); }
    }

    public static long? FirstDifference(string left, string right, CancellationToken token)
    {
        using var a = File.OpenRead(left);
        using var b = File.OpenRead(right);
        const int size = 128 * 1024;
        byte[] ba = ArrayPool<byte>.Shared.Rent(size), bb = ArrayPool<byte>.Shared.Rent(size);
        try
        {
            long offset = 0;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                int na = a.ReadAtLeast(ba, size, false), nb = b.ReadAtLeast(bb, size, false);
                int same = ba.AsSpan(0, na).CommonPrefixLength(bb.AsSpan(0, nb));
                if (same != na || na != nb) return offset + same;
                if (na == 0) return null;
                offset += na;
            }
        }
        finally { ArrayPool<byte>.Shared.Return(ba); ArrayPool<byte>.Shared.Return(bb); }
    }
}
