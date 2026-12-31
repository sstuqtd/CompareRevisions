using System.Globalization;
using System.Text;
using System.Text.Json;
using CompareRevisions.Core;

namespace CompareRevisions.Checks;

internal static partial class Program
{
    private static void CheckLanguagePacks(string root)
    {
        string folder = Path.Combine(root,"语言包");
        string sample = Path.Combine(AppContext.BaseDirectory,"da-DK.json");
        string danish = Path.Combine(folder,"da-DK.json");
        string english = Path.Combine(folder,"en-US.json");
        var bundled = Strings.Languages.Order().ToArray();
        Strings.Reload(folder);
        Check(Strings.TranslationErrors.Count == 0 && !Directory.Exists(folder),
            "a clean profile starts with embedded languages and creates no files");
        foreach (string code in bundled)
        {
            Strings.Select(code);
            Strings.CreateTemplate(folder);
        }
        Strings.Reload(folder);
        Check(Strings.TranslationErrors.Count == 0 && bundled.SequenceEqual(Strings.Languages.Order()),
            "all generated templates reload without duplicates, including CSV and formatted values");

        Strings.Select("en-US");
        File.WriteAllText(english, """{"Save":"Keep","Loaded":"Loaded {0} entries"}""");
        Strings.CreateTemplate(folder);
        Strings.Reload(folder);
        Check(Strings.T("Save") == "Keep" && Strings.T("Loaded",3) == "Loaded 3 entries" &&
              Strings.T("Compare") == "Compare", "template never overwrites a partial local edit");

        File.Copy(sample, danish);
        Strings.Reload(folder);
        Check(Strings.Resolve(CultureInfo.GetCultureInfo("da-DK")) == "da-DK" &&
              Strings.NativeName("da-DK") == "Dansk", "README language pack discovered and matched");
        Strings.Select("da-DK");
        Check(Strings.T("Loaded",12) == "12 logposter indlæst" && Strings.T("Save") == "Gem" &&
              Strings.LanguageFile == "da-DK.json", "README example loaded with parameters");
        File.WriteAllText(danish, """{"NativeName":"Dansk","Settings":"Indstillinger"}""", Encoding.UTF8);
        Strings.Reload(folder);
        Check(Strings.T("Save") == "Save" && Strings.T("Settings") == "Indstillinger",
            "partial packs inherit original English, not a local English override or stale edits");

        void Reject(string text, string label)
        {
            var before = Strings.Current;
            File.WriteAllText(danish,text);
            Strings.Reload(folder);
            Check(Strings.TranslationErrors.Count == 1 &&
                  Strings.TranslationErrors[0].Contains("da-DK.json") &&
                  ReferenceEquals(Strings.Current,before), label);
        }
        Reject("{","bad JSON retains last valid custom language");
        Reject("""{"Save":"Gem","Save":"Gem igen"}""","duplicate key rejected");
        Reject("""{"Save":null}""","null value rejected");
        Reject("""{"Save":"  "}""","empty value rejected");
        Reject("""{"Loaded":"Mangler"}""","missing placeholder rejected");
        Reject("""{"Loaded":"{1}"}""","incorrect placeholder index rejected");
        Reject("""{"Loaded":"{0} {0}"}""","extra placeholder rejected");
        Reject("""{"ByteDiff":"0x{0}"}""","lost hex format rejected");
        Reject("""{"CsvHeader":"a,b"}""","short CSV header rejected");
        Reject("""{"CsvHeader":"a,b,c,d,e,f,g,h,i,j,k, =1+1"}""","unsafe CSV header rejected");
        Reject("""{"NativeName":"One\nTwo"}""","multi-line menu entry rejected");
        Reject(JsonSerializer.Serialize(new { Save = new string('x',4097) }),"long label rejected");
        Reject(new string(' ',1024*1024)+"{}","oversized language file rejected");

        File.WriteAllText(danish, """{"NativeName":"Dansk","HexPage":"{1} / {0}"}""");
        var bad = Path.Combine(folder,"wrong name.json");
        File.WriteAllText(bad, "{}");
        Strings.Reload(folder);
        Check(Strings.T("HexPage",1,10) == "10 / 1" && Strings.TranslationErrors.Count == 1 &&
              Strings.TranslationErrors.Single().Contains("wrong name.json"),
            "a broken neighbor does not block a corrected pack or reordered placeholders");
        File.Delete(bad);
        File.Delete(danish);
        File.Delete(english);
        Strings.Reload(folder);
        Check(!Strings.Languages.Contains("da-DK") && Strings.Language != "da-DK" &&
              Strings.TranslationErrors.Count == 0,"removed language falls back without stale menu data");
        Strings.Select("en-US");
        Check(Strings.T("Save") == "Save","deleting an override restores embedded translations");

        File.WriteAllText(Path.Combine(folder,"sr-Latn-RS.json"),"""{"NativeName":"Srpski","Save":"Sačuvaj"}""");
        Strings.Reload(folder);
        Strings.Select("sr-Latn-RS");
        Check(Strings.T("Save") == "Sačuvaj", "script and region in locale filename");
        Strings.Reload(Path.Combine(root,"other-profile"));
        Check(bundled.SequenceEqual(Strings.Languages.Order()),"local catalogs do not leak into another profile");
        Strings.Select("zh-CN");
    }
}
