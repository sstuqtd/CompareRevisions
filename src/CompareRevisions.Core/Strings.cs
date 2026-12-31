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

    public static IReadOnlyDictionary<string,string> Current => Catalogs[_active];
    public static string Language => _active;
    public static IEnumerable<string> Languages => Catalogs.Keys;
    private static string DefaultLanguage() => SystemLanguage.TwoLetterISOLanguageName == "zh" ? "zh-CN" : "en-US";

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
        var culture = CultureInfo.GetCultureInfo(_active);
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentUICulture = culture;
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
