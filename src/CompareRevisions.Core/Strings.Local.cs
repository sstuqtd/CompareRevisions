using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CompareRevisions.Core;

public static partial class Strings
{
    private static readonly JsonSerializerOptions PackJson = new() { AllowDuplicateProperties = false };
    private static Dictionary<string,string> _files = new(StringComparer.OrdinalIgnoreCase);
    private static string? _directory;
    public static string LanguageFile => _files.GetValueOrDefault(Language, Language + ".json");
    public static IReadOnlyList<string> TranslationErrors { get; private set; } = [];

    // Run on startup and explicit reload only. A broken edit must not hide other packs.
    public static void Reload(string directory)
    {
        var next = new Dictionary<string,Dictionary<string,string>>(BuiltIn, StringComparer.OrdinalIgnoreCase);
        var files = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var errors = new List<string>();
        string[] paths;
        try
        {
            paths = Directory.GetFiles(directory, "*.json", new EnumerationOptions {
                MatchCasing = MatchCasing.CaseInsensitive, IgnoreInaccessible = false,
                AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Hidden });
        }
        catch (DirectoryNotFoundException) { paths = []; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TranslationErrors = [directory];
            return;
        }

        foreach (var group in paths.Order(StringComparer.Ordinal)
                     .GroupBy(p=>Path.GetFileNameWithoutExtension(p), StringComparer.OrdinalIgnoreCase))
        {
            string path = group.First();
            string file = Path.GetFileName(path);
            string code = group.Key;
            try
            {
                // Accept language, optional script and optional region, e.g. da-DK or sr-Latn-RS.
                if (!Regex.IsMatch(code, @"\A[A-Za-z]{2,3}(-[A-Za-z]{4})?(-[A-Za-z]{2}|-[0-9]{3})?\z"))
                    throw new InvalidDataException(file);
                var culture = CultureInfo.GetCultureInfo(code);
                code = culture.Name;
                if (group.Count() != 1 || files.ContainsKey(code))
                    throw new InvalidDataException(file);
                next[code] = ReadPack(path, culture);
                files[code] = file;
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException
                                       or InvalidDataException or CultureNotFoundException)
            {
                string detail = ex switch {
                    InvalidDataException e when e.Message != file => " · " + e.Message,
                    JsonException { LineNumber: long line } => $" · {line + 1}",
                    _ => ""
                };
                errors.Add(file + detail);
                // Keep only the last good copy of this file in the same profile.
                if (_directory == directory && _files.TryGetValue(code, out var previous) && previous == file)
                {
                    next[code] = Catalogs[code];
                    files[code] = file;
                }
            }
        }

        _directory = directory;
        _files = files;
        Catalogs = next;
        TranslationErrors = errors;
        Select(Language);
    }

    private static Dictionary<string,string> ReadPack(string path, CultureInfo culture)
    {
        using var file = File.OpenRead(path);
        if (file.Length > 1024 * 1024) throw new InvalidDataException("1 MiB");
        var edits = JsonSerializer.Deserialize<Dictionary<string,string>>(file, PackJson)
            ?? throw new InvalidDataException("JSON");
        // Always inherit original strings, never another local override or the prior edit.
        bool custom = !BuiltIn.TryGetValue(culture.Name, out var original);
        var merged = new Dictionary<string,string>(original ?? BuiltIn["en-US"]);
        if (custom) merged["NativeName"] = culture.NativeName;
        int recognized = 0;
        foreach (var (key, value) in edits)
        {
            if (!merged.TryGetValue(key, out var template)) continue;
            if (string.IsNullOrWhiteSpace(value) || value.Length > 4096 ||
                key == "NativeName" && (value.Length > 80 || value.Any(char.IsControl)) ||
                key == "CsvHeader" && !ValidCsvHeader(value) || !SamePlaceholders(template, value))
                throw new InvalidDataException(key);
            merged[key] = value;
            recognized++;
        }
        if (custom && recognized == 0) throw new InvalidDataException("NativeName");
        return merged;
    }

    private static bool ValidCsvHeader(string value)
    {
        var fields = value.Split(',');
        return fields.Length == 12 && !value.Any(char.IsControl) && !value.Contains('"') &&
               fields.All(x=>!string.IsNullOrWhiteSpace(x) && x.TrimStart()[0] is not ('=' or '+' or '-' or '@'));
    }

    private static bool SamePlaceholders(string template, string value)
    {
        static IEnumerable<string> Tokens(string text) =>
            Regex.Matches(text, @"\{[^{}]*\}|[{}]").Select(x=>x.Value).Order(StringComparer.Ordinal);
        if (!Tokens(template).SequenceEqual(Tokens(value))) return false;
        try { CompositeFormat.Parse(value); return true; }
        catch (FormatException) { return false; }
    }
}
