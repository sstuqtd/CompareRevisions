using System.Text;
using DiffPlex;

namespace CompareRevisions.Core;

public enum PreviewMode { Auto, Hex, Properties }
public sealed record PreviewOptions(bool ApplyRules, bool ShowWhitespace, PreviewMode Mode = PreviewMode.Auto, long? Start = null);
public sealed record PreviewLine(string NumberA, string? TextA, string NumberB, string? TextB, bool Changed);
public sealed record PreviewPage(List<PreviewLine> Lines, string FormatA, string FormatB, string Note,
    bool IsHex = false, long Offset = 0, long Total = 0)
{
    public int[] Blocks => Enumerable.Range(0, Lines.Count).Where(i =>
        Lines[i].Changed && (i == 0 || !Lines[i - 1].Changed)).ToArray();
}

public sealed class PreviewService(SvnClient svn, RevisionCache cache)
{
    public const int HexPageSize = 4096;
    private const int MaxLines = 12000, MaxChars = 4 * 1024 * 1024;
    private static readonly TextRules Exact = new(new(false, false));

    // Keep both cached files pinned until a background reader has finished with them.
    public async Task<T> ReadFilesAsync<T>(RevisionPair pair, PathChange item,
        Func<string?, string?, T> read, CancellationToken token)
    {
        using var left = item.HasA ? await cache.AcquireAsync(pair.A, item.Path, token).ConfigureAwait(false) : null;
        using var right = item.HasB ? await cache.AcquireAsync(pair.B, item.Path, token).ConfigureAwait(false) : null;
        return await Task.Run(() => read(left?.Path, right?.Path), token).ConfigureAwait(false);
    }

    public async Task<PreviewPage> LoadAsync(ComparisonReport report, ComparisonRow row, PreviewOptions options,
        CancellationToken token = default)
    {
        var pair = report.Pair;
        var item = row.Entry;
        if (options.Mode == PreviewMode.Properties || item.IsDirectory)
        {
            async Task<TextLine[]> Read(RevisionSide side, bool has)
            {
                if (!has) return [];
                string props = await svn.PropertiesAsync(side, row.Path, token).ConfigureAwait(false);
                return props.Length == 0 ? [] : props.Split('\n').Select((s, i) => new TextLine(i + 1,s,"",s)).ToArray();
            }
            var a = await Read(pair.A, item.HasA).ConfigureAwait(false);
            var b = await Read(pair.B, item.HasB).ConfigureAwait(false);
            return new(Align(a, b, options.ShowWhitespace, token),
                item.HasA ? T("SvnProps") : T("NotPresent"), item.HasB ? T("SvnProps") : T("NotPresent"), T("PropertyView"));
        }

        return await ReadFilesAsync(pair, item, (left, right) =>
        {
            token.ThrowIfCancellationRequested();
            if (options.Mode != PreviewMode.Hex)
            {
                int encoding=report.Options.Rules.LegacyCodePage;
                var a = left == null ? null : TextFiles.Identify(left,row.Path,encoding);
                var b = right == null ? null : TextFiles.Identify(right,row.Path,encoding);
                if ((a != null || left == null) && (b != null || right == null))
                {
                    var rules = options.ApplyRules ? new TextRules(report.Options.Rules) : Exact;
                    bool clipped = false;
                    TextLine[] ReadLines(string? file, TextFormat? format)
                    {
                        if (file == null || format == null) return [];
                        int chars = 0;
                        var lines = new List<TextLine>();
                        foreach (var line in TextFiles.Lines(file, format, rules, token))
                        {
                            chars += line.Value.Length;
                            if (lines.Count >= MaxLines || chars > MaxChars || line.Value.Length > 16384)
                            {
                                clipped = true;
                                break;
                            }
                            lines.Add(line);
                        }
                        return lines.ToArray();
                    }
                    try
                    {
                        var linesA = ReadLines(left,a);
                        var linesB = ReadLines(right,b);
                        if (!clipped || (linesA.Length > 0 && linesB.Length > 0))
                        {
                            string note = clipped ? T("Truncated") :
                                options.ApplyRules ? T("RulesAligned") : T("RawAligned");
                            if (!clipped && a != null && b != null && a.DisplayName != b.DisplayName)
                                note += " · " + T("DifferentEncoding");
                            return new PreviewPage(Align(linesA, linesB, options.ShowWhitespace, token),
                                a?.DisplayName ?? T("NotPresent"), b?.DisplayName ?? T("NotPresent"), note);
                        }
                    }
                    catch (Exception ex) when (ex is DecoderFallbackException or NonTextException) { }
                }
            }
            long offset = options.Start ?? row.FirstDifference ??
                (left != null && right != null ? ContentComparer.FirstDifference(left, right, token) : null) ?? 0;
            return Hex(left, right, offset);
        }, token).ConfigureAwait(false);
    }

    private sealed class LineKeys(TextLine[] a, TextLine[] b) : IChunker
    {
        public IReadOnlyList<string> Chunk(string text) => Array.ConvertAll(text == "a" ? a : b, line => line.Key);
    }

    public static List<PreviewLine> Align(TextLine[] a, TextLine[] b, bool whitespace, CancellationToken token)
    {
        string? Show(TextLine? line)
        {
            if (line == null) return null;
            if (!whitespace) return line.Value.Replace("\t", "    ");
            return line.Value.Replace(" ", "·").Replace("\t","→   ") + (line.Ending switch
            {
                "\r\n" => "↵", "\n" => "↓", "\r" => "←", _ => ""
            });
        }
        var lines = new List<PreviewLine>(Math.Max(a.Length, b.Length));
        int ai = 0, bi = 0;
        void Append(bool hasA, bool hasB, bool changed)
        {
            var left = hasA ? a[ai++] : null;
            var right = hasB ? b[bi++] : null;
            lines.Add(new(left?.Number.ToString() ?? "", Show(left), right?.Number.ToString() ?? "", Show(right), changed));
        }

        token.ThrowIfCancellationRequested();
        // Private chunker preserves the source line numbers even after rule-based exclusions.
        var diff = Differ.Instance.CreateDiffs("a", "b", false, false, new LineKeys(a,b));
        foreach (var hunk in diff.DiffBlocks)
        {
            token.ThrowIfCancellationRequested();
            while (ai < hunk.DeleteStartA && bi < hunk.InsertStartB) Append(true, true, false);
            int count = Math.Max(hunk.DeleteCountA, hunk.InsertCountB);
            for (int i=0; i<count; i++) Append(i < hunk.DeleteCountA, i < hunk.InsertCountB, true);
        }
        while (ai < a.Length || bi < b.Length) Append(ai < a.Length, bi < b.Length, ai >= a.Length || bi >= b.Length);
        return lines;
    }

    private static PreviewPage Hex(string? a, string? b, long start)
    {
        long sa = a == null ? 0 : new FileInfo(a).Length, sb = b == null ? 0 : new FileInfo(b).Length;
        long total = Math.Max(sa, sb);
        long offset = Math.Clamp(start, 0, Math.Max(total - 1, 0)) / HexPageSize * HexPageSize;
        byte[] Read(string? file)
        {
            if (file == null) return [];
            using var stream = File.OpenRead(file);
            if (stream.Length <= offset) return [];
            stream.Position = offset;
            var buffer = new byte[Math.Min(stream.Length - offset, HexPageSize)];
            stream.ReadExactly(buffer);
            return buffer;
        }
        string? Render(byte[] data, int i)
        {
            if (i >= data.Length) return null;
            return BitConverter.ToString(data, i, Math.Min(16,data.Length-i)).Replace('-', ' ');
        }
        byte[] ba = Read(a), bb = Read(b);
        var lines = new List<PreviewLine>();
        for (int i = 0; i < Math.Max(ba.Length,bb.Length); i+=16)
        {
            string number = (offset+i).ToString("X8");
            string? ha = Render(ba,i), hb = Render(bb,i);
            lines.Add(new(ha == null ? "" : number,ha,hb == null ? "" : number,hb,ha!=hb));
        }
        return new(lines, a == null ? T("NotPresent") : ComparisonRow.FormatSize(sa),
            b == null ? T("NotPresent") : ComparisonRow.FormatSize(sb),
            T("HexPage",offset / HexPageSize + 1,Math.Max(1, (total + HexPageSize-1) / HexPageSize)), true,offset,total);
    }
}
