using Avalonia.Controls;
using CompareRevisions.Core;

namespace CompareRevisions.UiChecks;

internal static partial class Program
{
    private static async Task CheckLanguages(MainWindow main)
    {
        var menu = main.Get<ComboBox>("LanguageBox");
        var search = main.Get<TextBox>("FileSearch");
        var log = main.Get<DataGrid>("LogGrid");
        var results = main.Get<DataGrid>("FileGrid");
        int builtInCount = Strings.Languages.Count();
        Check(menu.ItemCount == builtInCount + 1,"language menu includes each built-in language and System");
        void Choose(string code)
        {
            int index = Array.IndexOf(main.LanguageCodes,code);
            if (index < 0) throw new Exception($"Missing menu item {code}");
            menu.SelectedIndex = index;
        }
        bool PairPreserved() => main.Get<TextBox>("RevisionA").Text == "2" &&
            main.Get<TextBox>("RevisionB").Text == "5" && log.SelectedItems.Count == 2 &&
            main.Get<Button>("ExportButton").IsEnabled;

        foreach (var code in Strings.Languages.Order())
        {
            Choose(code);
            await Task.Delay(45);
            Check(Strings.Language == code && search.Watermark == Strings.T("SearchFiles") &&
                log.Columns[0].Header?.ToString() == Strings.T("Revision") && PairPreserved(), "switch "+code);
            await Save(main,"locale-"+code);
        }

        Choose("en-US");
        var result = results.ItemsSource!.Cast<FileRow>().First(x=>x.Value.Kind == ResultKind.Modified);
        results.SelectedItem = result;
        main.Click("SettingsButton");
        var dialog = await Dialog<SettingsWindow>();
        var errors = dialog.Get<TextBlock>("LanguageErrors");
        var dir = LocalSettings.LanguageDirectory;
        Strings.CreateTemplate(dir);
        var english = Path.Combine(dir,"en-US.json");
        File.WriteAllText(english, """{"SearchFiles":"Custom label"}""");
        Strings.CreateTemplate(dir);
        dialog.Click("ReloadLanguages");
        Check(search.Watermark == "Custom label" && !errors.IsVisible,"live translation reload");
        File.WriteAllText(english, """{"SearchFiles":"{0}"}""");
        dialog.Click("ReloadLanguages");
        Check(Strings.T("SearchFiles") == "Custom label" && errors.IsVisible &&
              errors.Text!.Contains("en-US.json") && errors.Text.Contains("SearchFiles"),"reject invalid placeholder");
        File.WriteAllText(english,"{");
        dialog.Click("ReloadLanguages");
        Check(Strings.T("SearchFiles") == "Custom label","malformed JSON retains last valid translation");

        var danish = Path.Combine(dir,"da-DK.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory,"da-DK.json"),danish);
        dialog.Click("ReloadLanguages");
        Check(menu.ItemCount == builtInCount + 2 && Strings.Language == "en-US" && errors.IsVisible &&
              dialog.Get<TextBlock>("LanguageStatus").Text!.Contains("Dansk"),
              "discover README pack alongside a malformed override and keep current language");
        File.Delete(english);
        dialog.Click("ReloadLanguages");
        Check(search.Watermark == "Search name or path" && !errors.IsVisible &&
              menu.ItemCount == builtInCount + 2,"restore translation without adding duplicate entries");
        dialog.Click("CancelSettings");
        Choose("da-DK");
        Check(search.Watermark == "Søg efter fil eller sti" && Strings.T("Compare") == "Sammenlign" &&
              LocalSettings.Load().Language == "da-DK" && PairPreserved() &&
              results.SelectedItems.Cast<FileRow>().Any(row=>row.Value == result.Value),
              "new language selected, saved and original report selection preserved");

        // A second main window loads the saved profile just as a fresh launch would.
        var reopened = new MainWindow();
        reopened.Show();
        try
        {
            Check(reopened.Get<ComboBox>("LanguageBox").SelectedIndex == Array.IndexOf(reopened.LanguageCodes,"da-DK") &&
                  reopened.Get<TextBox>("FileSearch").Watermark == "Søg efter fil eller sti",
                  "reopen with saved custom language");
        }
        finally { reopened.Close(); }

        main.Click("SettingsButton");
        dialog = await Dialog<SettingsWindow>();
        File.WriteAllText(danish, """{"NativeName":"Dansk","SearchFiles":"Søg i filer"}""");
        dialog.Click("ReloadLanguages");
        Check(search.Watermark == "Søg i filer" && Strings.Language == "da-DK" &&
              Strings.T("Compare") == "Compare","edit active custom language with English fallback");
        File.Delete(danish);
        dialog.Click("ReloadLanguages");
        Check(menu.ItemCount == builtInCount + 1 && menu.SelectedIndex == 0 &&
              !Strings.Languages.Contains("da-DK") && LocalSettings.Load().Language == "auto" && PairPreserved(),
              "remove active custom pack and fall back to System");
        dialog.Click("CancelSettings");
        Choose("en-US");
        results.SelectedItems.Clear();
    }
}
