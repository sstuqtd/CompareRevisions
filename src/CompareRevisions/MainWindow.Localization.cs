using Avalonia;
using Avalonia.Controls;
using CompareRevisions.Core;

namespace CompareRevisions;

public partial class MainWindow
{
    internal string[] LanguageCodes { get; private set; } = [];
    private bool _updatingLanguages;

    private void PopulateLanguages()
    {
        _updatingLanguages = true;
        try
        {
            LanguageCodes = ["auto","zh-CN","en-US",..Strings.Languages
                .Except(["zh-CN","en-US"]).Order(StringComparer.Ordinal)];
            // The first item uses a dynamic resource for "System".
            while (LanguageBox.Items.Count > 1)
                LanguageBox.Items.RemoveAt(LanguageBox.Items.Count - 1);
            foreach (var code in LanguageCodes.Skip(1))
            {
                string name = Strings.NativeName(code);
                var item = new ComboBoxItem { Content = Strings.IsBuiltIn(code) ? name : $"{name} ({code})" };
                ToolTip.SetTip(item, $"{name} · {code}");
                LanguageBox.Items.Add(item);
            }
            int index = Array.FindIndex(LanguageCodes, x=>x.Equals(_settings.Language, StringComparison.OrdinalIgnoreCase));
            LanguageBox.SelectedIndex = Math.Max(0, index);
            _settings.Language = LanguageCodes[LanguageBox.SelectedIndex];
        }
        finally { _updatingLanguages = false; }
    }

    internal void ReloadLanguages()
    {
        Strings.Reload(LocalSettings.LanguageDirectory);
        PopulateLanguages();
        Strings.Select(_settings.Language);
        RefreshTranslations();
    }

    private static void ApplyResources()
    {
        var resources=Application.Current!.Resources;
        foreach (var (key,text) in Strings.Current) resources["L."+key]=text;
    }

    private void TranslateHeaders()
    {
        string[] logKeys=["Revision","Author","Date","Message"];
        string[] fileKeys=["Status","Path","SizeA","SizeB","Result"];
        for (int i=0;i<logKeys.Length;i++) LogGrid.Columns[i].Header=T(logKeys[i]);
        for (int i=0;i<fileKeys.Length;i++) FileGrid.Columns[i].Header=T(fileKeys[i]);
        LogTip.Text = T(OperatingSystem.IsMacOS() ? "LogTipMac" : "LogTip");
    }

    private void ShowSummary()
    {
        if (_report == null) return;
        int errors = _report.ErrorCount;
        string summary = T("Compared",_report.DifferenceCount,_results.Count(x => x.Value.Kind == ResultKind.Equal),
            _results.Count(x => x.Value.Kind == ResultKind.Ignored));
        if (errors > 0) summary += "    ·    " + T("CompareErrors",errors);
        SetStatus(summary,errors > 0);
    }

    private void LanguageChanged(object? sender,SelectionChangedEventArgs e)
    {
        if (!_ready || _updatingLanguages || !IsIdle || LanguageBox.SelectedIndex < 0) return;
        _settings.Language = LanguageCodes[LanguageBox.SelectedIndex];
        Strings.Select(_settings.Language);
        RefreshTranslations();
    }

    private void RefreshTranslations()
    {
        var selected = SelectedRows.Select(x=>x.Value).ToHashSet();
        ApplyResources();
        TranslateHeaders();
        BuildFilters();
        if (HasSource)
        {
            // Replacing the item source here would reset a manually entered or reversed pair.
            if (string.IsNullOrWhiteSpace(LogSearch.Text)) LogCount.Text=T("LogCount",_log.Count);
            if (LogEmpty.IsVisible)
            {
                LogEmptyTitle.Text=T(string.IsNullOrWhiteSpace(LogSearch.Text) ? "NoLogYet" : "NoLogMatch");
                LogEmptyTip.Text=T(_next.HasValue ? "MoreAvailable" : "CheckQuery");
            }
            SetStatus(T("Loaded",_log.Count) + "    ·    " + _repo!.DisplayUrl);
        }
        else
        {
            LogCount.Text=T("NoLogs");
            LogEmptyTitle.Text=T("OpenSource");
            LogEmptyTip.Text=T("DropTip");
            SetStatus(T("Ready"));
        }
        if (_report == null) ResetReport();
        else
        {
            _results.Clear();
            _results.AddRange(_report.Rows.Select(r=>new FileRow(r)));
            DisplayResults();
            foreach (var row in FileGrid.ItemsSource!.Cast<FileRow>().Where(x=>selected.Contains(x.Value)))
                FileGrid.SelectedItems.Add(row);
            ShowSummary();
        }
        UpdateControls();
        Remember();
    }
}
