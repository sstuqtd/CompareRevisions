using System.Buffers;
using System.Text;
using System.Text.RegularExpressions;

namespace CompareRevisions.Core;

public sealed record TextLine(int Number, string Value, string Ending, string Key);
public sealed record TextFormat(Encoding Encoding, int Preamble, string DisplayName);
internal sealed class NonTextException(LocalMessage reason) : Exception(reason.ToString())
{
    public LocalMessage Reason => reason;
}

public sealed class TextRules
{
    private readonly RuleOptions _options;
    private readonly Regex[] _filters;

    public TextRules(RuleOptions options)
    {
        _options = options;
        var flags = RegexOptions.CultureInvariant | (_options.IgnoreCase ? RegexOptions.IgnoreCase : RegexOptions.None);
        _filters = IgnoreOptions.Patterns(options.ExcludeExpressions)
            .Select(pattern => new Regex(pattern, flags, TimeSpan.FromMilliseconds(200))).ToArray();
    }

    public string? KeyFor(string line, string ending)
    {
        string text = line;
        foreach (var filter in _filters)
        {
            var stripped = filter.Replace(text, "");
            if (text.Length != 0 && stripped.Length == 0) return null;
            text = stripped;
        }
        if (_options.IgnoreEmptyLines && string.IsNullOrWhiteSpace(text)) return null;
        if (_options.IgnoreWhitespace) text = string.Concat(text.Where(c => !char.IsWhiteSpace(c)));
        else if (_options.TrimTrailingSpace) text = text.TrimEnd();
        if (_options.IgnoreCase) text = text.ToUpperInvariant();
        return _options.IgnoreLineEndings ? text : text + ending;
    }

    public bool IgnoreEncoding => _options.IgnoreEncoding;
    public int LegacyCodePage => _options.LegacyCodePage;
}

public static class TextFiles
{
    private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
    private static readonly Encoding[] UnicodeFormats =
    [
        new UTF32Encoding(false, true, true), new UTF32Encoding(true, true, true),
        new UTF8Encoding(true, true), new UnicodeEncoding(false, true, true), new UnicodeEncoding(true, true, true)
    ];
    private static readonly HashSet<string> LegacyText = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt",".csv",".ini",".lua",".cs",".js",".ts",".c",".cpp",".hpp",".h",".bat",".cmd",".ps1",
        ".json",".config",".xml",".yaml",".yml",".md",".html",".htm",".sql",".shader",".cginc",".log",
        ".java",".py",".properties",".strings",".tsv",".php",".conf",".css",".as",".m",".mm",".swift"
    };
    static TextFiles()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    // Unicode always takes precedence. A legacy encoding only participates
    // after strict UTF-8 validation fails and binary controls are ruled out.
    public static TextFormat? Identify(string filename, string relativePath, int codePage = 0)
    {
        using var stream = File.OpenRead(filename);
        byte[] chunk = ArrayPool<byte>.Shared.Rent(65536);
        try
        {
            int n = stream.ReadAtLeast(chunk, 65536, false);
            var bytes = chunk.AsSpan(0, n);
            foreach (Encoding encoding in UnicodeFormats)
                if (bytes.StartsWith(encoding.Preamble))
                    return new(encoding, encoding.Preamble.Length, encoding.WebName.ToUpperInvariant() + " BOM");

            foreach (byte b in bytes)
                if (b < 32 && b is not (9 or 10 or 12 or 13)) return null;
            if (ValidPrefix(Utf8, bytes, stream.Position == stream.Length))
                return new(Utf8, 0, "UTF-8");
            if (codePage == 0 && LegacyText.Contains(Path.GetExtension(relativePath))) codePage = 54936;
            if (codePage is 54936 or 950 or 932 or 949 or 1252 or 1251)
            {
                Encoding legacy = Encoding.GetEncoding(codePage,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback);
                if (ValidPrefix(legacy, bytes, stream.Position == stream.Length))
                    return new(legacy,0,legacy.WebName.ToUpperInvariant());
            }
            return null;
        }
        finally { ArrayPool<byte>.Shared.Return(chunk); }
    }

    private static bool ValidPrefix(Encoding encoding, ReadOnlySpan<byte> data, bool last)
    {
        try { encoding.GetDecoder().GetCharCount(data, last); return true; }
        catch (DecoderFallbackException) { return false; }
    }

    public static IEnumerable<TextLine> Lines(string filename, TextFormat format, TextRules rules, CancellationToken token)
    {
        using var stream = File.OpenRead(filename);
        stream.Position = format.Preamble;
        using var reader = new StreamReader(stream, format.Encoding, false, 32768);
        var buffer = new char[16384];
        var line = new StringBuilder();
        int number = 0;
        bool pendingCr = false;
        TextLine? Finish(string ending)
        {
            number++;
            string value = line.ToString();
            line.Clear();
            string? key = rules.KeyFor(value, ending);
            return key is null ? null : new(number, value, ending, key);
        }

        int count;
        while ((count = reader.Read(buffer, 0, buffer.Length)) > 0)
        {
            token.ThrowIfCancellationRequested();
            for (int i = 0; i < count; i++)
            {
                char c = buffer[i];
                if (pendingCr)
                {
                    if (Finish(c == '\n' ? "\r\n" : "\r") is { } completed) yield return completed;
                    pendingCr = false;
                    if (c == '\n') continue;
                }
                switch (c)
                {
                    case '\r': pendingCr = true; break;
                    case '\n':
                        if (Finish("\n") is { } completedLf) yield return completedLf;
                        break;
                    case < ' ' when c is not ('\t' or '\f'):
                        throw new NonTextException(Msg("BinaryData"));
                    default:
                        if (line.Length >= 4 * 1024 * 1024) throw new NonTextException(Msg("LongLine"));
                        line.Append(c);
                        break;
                }
            }
        }
        if ((pendingCr || line.Length != 0) && Finish(pendingCr ? "\r" : "") is { } last) yield return last;
    }
}
