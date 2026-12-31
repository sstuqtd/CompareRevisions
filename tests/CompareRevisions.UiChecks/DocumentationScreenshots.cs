using System.Text.Json;
using Avalonia.Controls;
using Avalonia.VisualTree;
using CompareRevisions.Core;

namespace CompareRevisions.UiChecks;

internal static partial class Program
{
    // Render live windows. Only this test supplies localized example log messages.
    // Real SVN messages must never change when a user switches languages.
    private static async Task CaptureDocumentation(MainWindow main, List<LogRow> original)
    {
        var messages = JsonSerializer.Deserialize<Dictionary<string,string[]>>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ScreenshotMessages.json")))!;
        Check(messages.Keys.Order().SequenceEqual(Strings.Languages.Order()), "one demo log per locale");
        var menu = main.Get<ComboBox>("LanguageBox");
        var log = main.Get<DataGrid>("LogGrid");
        var files = main.Get<DataGrid>("FileGrid");
        main.Width=1440; main.Height=880;
        log.Columns[0].Width = new DataGridLength(166);
        files.Columns[0].Width = new DataGridLength(185);
        foreach (var code in messages.Keys)
        {
            var labels = messages[code];
            Check(labels.Length == 5 && labels.All(x=>!string.IsNullOrWhiteSpace(x)), "five messages "+code);
            var rows = original.Select(r=>new LogRow(new LogEntry(r.Revision, r.Author,
                new DateTimeOffset(2026,12,18,9,0,0,TimeSpan.Zero).AddMinutes(37*r.Revision),
                labels[(int)r.Revision-1])) { Side = r.Side }).ToArray();
            log.ItemsSource = rows;
            log.SelectedItems.Add(rows[0]);
            log.SelectedItems.Add(rows[3]);
            await Until(()=>log.GetVisualDescendants().OfType<TextBlock>().Any(t=>t.Text==labels[4]),
                "rendered sample log "+code);
            // Let DataGrid finish its selection events before localizing the final summary.
            await Task.Delay(80);
            if (Strings.Language == code) menu.SelectedIndex = code == "en-US" ? 1 : 2;
            menu.SelectedIndex = Array.IndexOf(main.LanguageCodes,code);
            await Task.Delay(60);
            Check(Strings.Language==code && log.Columns[0].Header?.ToString()==Strings.T("Revision") &&
                  main.Get<TextBox>("FileSearch").Watermark==Strings.T("SearchFiles") &&
                  main.Get<TextBox>("SourceBox").Text=="DemoProject" &&
                  main.Get<TextBlock>("Status").Text==Strings.T("Compared",12,2,3) &&
                  main.Get<Button>("ExportButton").IsEnabled, "localized comparison "+code);
            string suffix = code switch { "zh-CN"=>"zh", "en-US"=>"en", _=>code };
            await Save(main,"compare-"+suffix);
            main.Click("SettingsButton");
            var settings = await Dialog<SettingsWindow>();
            settings.Width=660;
            settings.Height=760;
            Check(settings.Get<TextBlock>("LanguageStatus").Text!.StartsWith(code+".json") &&
                  settings.Get<Button>("ReloadLanguages").Content?.ToString()==Strings.T("ReloadLanguages"),
                  "localized settings "+code);
            await Save(settings,"languages-"+suffix);
            settings.Click("CancelSettings");
            await Until(()=>!settings.IsVisible,"closed settings "+code);
        }
    }
}
