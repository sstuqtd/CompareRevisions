using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace CompareRevisions.Core;

/// <summary>Shared UI, diagnostics and manifest translations. Never translate repository data.</summary>
public static class Strings
{
    private static readonly CultureInfo SystemLanguage = CultureInfo.CurrentUICulture;
    private static readonly Dictionary<string,Dictionary<string,string>> Catalogs = Load();
    private static string _active = DefaultLanguage();

    public static IReadOnlyDictionary<string,string> Current { get; private set; } = Catalogs[_active];
    public static string Language => _active;
    public static IEnumerable<string> Languages => Catalogs.Keys;
    public static string NativeName(string language) => Catalogs[language]["NativeName"];
    private static string DefaultLanguage() => Resolve(SystemLanguage);

    public static string Resolve(CultureInfo culture)
    {
        if (Catalogs.ContainsKey(culture.Name)) return culture.Name;
        var code=culture.TwoLetterISOLanguageName;
        if (code=="zh") return culture.Name is "zh-HK" or "zh-MO" or "zh-TW" ||
            culture.Name.StartsWith("zh-Hant",StringComparison.OrdinalIgnoreCase) ? "zh-TW" : "zh-CN";
        return Languages.FirstOrDefault(x=>x.StartsWith(code+"-",StringComparison.OrdinalIgnoreCase)) ?? "en-US";
    }

    private static Dictionary<string,Dictionary<string,string>> Load()
    {
        var result=new Dictionary<string,Dictionary<string,string>>(StringComparer.OrdinalIgnoreCase);
        var assembly=typeof(Strings).Assembly;
        foreach (string name in assembly.GetManifestResourceNames()
                     .Where(n=>n.StartsWith("lang.",StringComparison.Ordinal) && n.EndsWith(".json",StringComparison.Ordinal)))
        {
            using var resource=assembly.GetManifestResourceStream(name)!;
            result.Add(name[5..^5],JsonSerializer.Deserialize<Dictionary<string,string>>(resource)!);
        }
        return result;
    }

    public static void Select(string? language)
    {
        _active = language != null && Catalogs.ContainsKey(language) ? language : DefaultLanguage();
        Current=Catalogs[_active];
        var culture = CultureInfo.GetCultureInfo(_active);
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    public static void CreateTemplate(string directory)
    {
        Directory.CreateDirectory(directory);
        var path=Path.Combine(directory,Language+".json");
        if (File.Exists(path)) return;
        using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write);
        JsonSerializer.Serialize(file,Catalogs[Language],new JsonSerializerOptions {
            WriteIndented=true, Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }

    public static void Reload(string directory)
    {
        var path=Path.Combine(directory,Language+".json");
        var merged=new Dictionary<string,string>(Catalogs[Language]);
        if (File.Exists(path))
        {
            using var file=File.OpenRead(path);
            if (file.Length>1024*1024) throw new InvalidDataException(path);
            var edits=JsonSerializer.Deserialize<Dictionary<string,string>>(file,
                new JsonSerializerOptions { AllowDuplicateProperties=false }) ?? throw new InvalidDataException(path);
            foreach (var (key,value) in edits)
            {
                if (!merged.TryGetValue(key,out var original)) continue;
                if (string.IsNullOrWhiteSpace(value) || value.Length>4096 ||
                    !Tokens(original).SequenceEqual(Tokens(value)) ||
                    key=="CsvHeader" && (value.Split(',').Length!=12 || value.IndexOfAny(['\r','\n'])>=0 ||
                        value.Split(',').Any(x=>x.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@')))
                    throw new InvalidDataException(key);
                merged[key]=value;
            }
        }
        Current=merged;

        static IEnumerable<string> Tokens(string text)
        {
            System.Text.CompositeFormat.Parse(text);
            return System.Text.RegularExpressions.Regex.Matches(text,@"\{[^{}]*\}|[{}]")
                .Select(x=>x.Value).Order(StringComparer.Ordinal);
        }
    }
    public static string T(string key, params object?[] args)
    {
        string template = Current.TryGetValue(key, out var value) ? value : Catalogs["en-US"][key];
        return args.Length == 0 ? template : string.Format(CultureInfo.CurrentCulture, template, args);
    }
    public static LocalMessage Msg(string key, params object?[] args) => new(key,args);
}

/// <summary>Defers formatting so an open report switches languages without more SVN requests.</summary>
public sealed record LocalMessage(string Key, object?[] Arguments)
{
    public override string ToString() => Key.Length == 0 ? (string)Arguments[0]! : Strings.T(Key,Arguments);
    public static implicit operator LocalMessage(string literal) => new("",[literal]);
}
