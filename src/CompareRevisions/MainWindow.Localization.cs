using Avalonia;
using Avalonia.Controls;
using CompareRevisions.Core;

namespace CompareRevisions;

public partial class MainWindow
{
    private static void LoadLanguage(string language)
    {
        Strings.Select(language);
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
        if (!_ready || !IsIdle || LanguageBox.SelectedIndex < 0) return;
        var selected = SelectedRows.Select(x=>x.Value).ToHashSet();
        _settings.Language = LanguageBox.SelectedIndex switch {1=>"zh-CN",2=>"en-US",_=>"auto"};
        LoadLanguage(_settings.Language);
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
