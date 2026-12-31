using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using CompareRevisions.Core;

namespace CompareRevisions;

public partial class MainWindow
{
    private void BuildFilters()
    {
        _filters.Clear();
        Filters.Children.Clear();
        void Add(string label, ResultKind? kind)
        {
            var count = new TextBlock { Text="0", FontWeight=FontWeight.SemiBold };
            if (kind != null) count.Foreground = FileRow.Color(kind.Value);
            var content = new StackPanel { Orientation=Orientation.Horizontal, Spacing=6 };
            content.Children.Add(new TextBlock { Text=label });
            content.Children.Add(count);
            var button = new Button { Content=content };
            button.Classes.Add("filter");
            button.Classes.Set("current", kind == null);
            button.Click += (_,_) => { _filter = kind; DisplayResults(); };
            Filters.Children.Add(button);
            _filters.Add((button, count, kind));
        }
        Add(T("AllChanges"),null);
        Add(T("Added"),ResultKind.Added);
        Add(T("Modified"),ResultKind.Modified);
        Add(T("Deleted"),ResultKind.Deleted);
        Add(T("Properties"),ResultKind.Properties);
        Add(T("Equal"),ResultKind.Equal);
        Add(T("Ignored"),ResultKind.Ignored);
        Add(T("Error"),ResultKind.Error);
    }

    private void ResetReport()
    {
        _report = null;
        _filter = null;
        _results.Clear();
        _lastExport = null;
        FileSearch.Text = "";
        DisplayResults();
        ResultCaption.Text = T("ResultsTip");
        ShowRevisionPrompt();
    }

    private void ShowRevisionPrompt()
    {
        FileEmptyTitle.Text = CanCompare ? T("ReadyCompare",A,B) : A.HasValue && A == B ? T("SameRev") : T("Choose");
        FileEmptyTip.Text = CanCompare ? T("CompareTip") : T("ChooseTip");
    }

    private void DisplayResults()
    {
        if (!_ready) return;
        string q = FileSearch.Text?.Trim() ?? "";
        var shown = q.Length == 0 ? _results : _results.Where(x => x.Path.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        var counts = shown.GroupBy(r => r.Value.Kind).ToDictionary(g => g.Key,g => g.Count());
        foreach (var (button, count, kind) in _filters)
        {
            count.Text = (kind.HasValue ? counts.GetValueOrDefault(kind.Value) : shown.Count(r => r.Value.IsDifference)).ToString();
            button.Classes.Set("current", _filter == kind);
        }
        var items = shown.Where(x => _filter.HasValue ? x.Value.Kind == _filter : x.Value.IsDifference).ToList();
        FileGrid.ItemsSource = items;
        FileGrid.SelectedItems.Clear();
        FileEmpty.IsVisible = items.Count == 0;
        if (_report != null)
        {
            bool none = _report.DifferenceCount == 0 && _filter == null && q.Length == 0;
            FileEmptyTitle.Text = none
                ? (_report.ErrorCount > 0 ? T("SomeErrors") : T("NoDifferences"))
                : T("NoMatches");
            FileEmptyTip.Text = _report.ErrorCount > 0 ? T("CheckErrors")
                : none ? T("CheckFilters") : T("CheckSearch");
        }
        UpdateResultCaption();
    }

    private void UpdateResultCaption()
    {
        if (_report == null) return;
        int count = FileGrid.SelectedItems.Count;
        ResultCaption.Text = $"{_report.Pair.Title}    ·    {_report.Options.ModeName}" +
            "    ·    " + (count > 0 ? T("SelectedCount",count) : T("ResultActions"));
    }

    private async Task RunCompareAsync()
    {
        if (!IsIdle) return;
        if (!CanCompare)
        {
            SetStatus(HasSource ? T("InvalidRevs") : T("NeedLog"),true);
            return;
        }
        long a = A!.Value, b = B!.Value;
        var repo = _repo!;
        var options = _options with { Mode=Mode };
        await WorkAsync(T("Querying",a,b), async token =>
        {
            ResetReport();
            FileEmptyTitle.Text = T("ComparingPair",a,b);
            FileEmptyTip.Text = T("ExcludeFirst");
            var service = new ComparisonService(_svn,_cache);
            try
            {
                _report = await service.CompareAsync(repo, a, b, options, Reporter(T("Comparing")), token);
                _results.AddRange(_report.Rows.Select(r => new FileRow(r)));
                if (_report.ErrorCount > 0 && _report.DifferenceCount == 0) _filter = ResultKind.Error;
                DisplayResults();
                ShowSummary();
            }
            catch { ResetReport(); throw; }
        });
    }
    private async void CompareClick(object? sender, RoutedEventArgs e) => await RunCompareAsync();
    private void FileSearchChanged(object? sender,TextChangedEventArgs e)
    {
        if (_ready && !_syncing && _report != null) DisplayResults();
    }
    private void LogSearchChanged(object? sender,TextChangedEventArgs e)
    {
        if (_ready && !_syncing && HasSource) DisplayLog();
    }
    private void FileSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_ready) UpdateResultCaption();
    }
    private void FilePointerPressed(object? sender,PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(FileGrid).Properties.IsRightButtonPressed &&
            RowAt(e.Source)?.DataContext is FileRow row && !FileGrid.SelectedItems.Contains(row))
            FileGrid.SelectedItem = row;
    }
    private async void FileKeyDown(object? sender,KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; await PreviewAsync(); }
        if (e.Key == Key.C && HasModifier(e)) { e.Handled = true; await CopySelectedAsync(); }
    }
    private async void CopyPathClick(object? sender,RoutedEventArgs e) => await CopySelectedAsync();
    private Task CopySelectedAsync() => CopyAsync(string.Join(Environment.NewLine,SelectedRows.Select(x=>x.Value.Path)));
    private async void FileDoubleTapped(object? sender,TappedEventArgs e)
    {
        if (RowAt(e.Source)?.DataContext is FileRow row) await PreviewAsync(row);
    }
    private async Task PreviewAsync(FileRow? selected = null,bool properties = false)
    {
        selected ??= FileGrid.SelectedItem as FileRow;
        if (_report == null || selected == null || !IsIdle) return;
        if (selected.Value.Kind == ResultKind.Error && !properties)
        {
            await MessageWindow.ShowAsync(this,selected.Path,selected.Value.Detail,true);
            return;
        }
        if (selected.Value.Kind == ResultKind.Ignored)
        {
            await MessageWindow.ShowAsync(this, T("IgnoredTitle"), selected.Path + "\n" + selected.Detail + "\n"+T("RemoveIgnore"));
            return;
        }
        await new PreviewWindow(new PreviewService(_svn,_cache),_report,selected.Value,properties)
            .ShowDialog(this);
    }
    private async void PreviewClick(object? sender,RoutedEventArgs e) => await PreviewAsync();
    private async void PropertiesClick(object? sender,RoutedEventArgs e) => await PreviewAsync(properties:true);

    private async void OptionsClick(object? sender,RoutedEventArgs e)
    {
        if (!IsIdle) return;
        var result = await new OptionsWindow(_options).ShowDialog<CompareOptions?>(this);
        if (result == null || result == _options) return;
        bool repeat = _report != null;
        _options = result;
        _syncing = true;
        SetMode(_options.Mode);
        _syncing = false;
        Remember();
        CriteriaChanged();
        if (repeat) await RunCompareAsync();
    }
    private async Task IgnoreAsync(int type)
    {
        if (!IsIdle || _report == null) return;
        var options = _options.Ignore;
        var files = IgnoreOptions.Patterns(options.Files).ToList();
        var folders = IgnoreOptions.Patterns(options.Directories).ToList();
        var suffixes = IgnoreOptions.Patterns(options.Extensions).ToList();
        foreach (var selected in SelectedRows)
        {
            var item = selected.Value.Entry;
            if (item.Path == "." || item.Path.IndexOfAny(['*','?','\r','\n']) >= 0) continue;
            if (type == 2)
            {
                if (!item.IsDirectory && Path.GetExtension(item.Name) is { Length: > 1 } suffix) suffixes.Add(suffix);
            }
            else if (type == 1)
            {
                if (item.Folder.Length > 0) folders.Add("/" + item.Folder);
            }
            else if (item.IsDirectory) folders.Add("/" + item.Path);
            else files.Add("/" + item.Path);
        }
        var updated = options with
        {
            Files=string.Join("\n",files.Distinct()), Directories=string.Join("\n",folders.Distinct()),
            Extensions=string.Join("\n",suffixes.Distinct())
        };
        if (updated.Count == options.Count) { SetStatus(T("NothingToIgnore"),true); return; }
        _options = _options with { Ignore=updated };
        Remember();
        CriteriaChanged();
        await RunCompareAsync();
    }
    private async void IgnorePathClick(object? sender,RoutedEventArgs e) => await IgnoreAsync(0);
    private async void IgnoreFolderClick(object? sender,RoutedEventArgs e) => await IgnoreAsync(1);
    private async void IgnoreSuffixClick(object? sender,RoutedEventArgs e) => await IgnoreAsync(2);

    private async void ExportClick(object? sender,RoutedEventArgs e) => await ShowExportAsync(false);
    private async void ExportSelectionClick(object? sender,RoutedEventArgs e) => await ShowExportAsync(true);
    private async Task ShowExportAsync(bool selectedOnly)
    {
        if (!IsIdle || _report == null) return;
        var selected = _report.ExpandSelected(SelectedRows.Select(x=>x.Value));
        var visible = FileGrid.ItemsSource?.Cast<FileRow>().Select(x=>x.Value).Where(r=>r.IsExportable).ToArray() ?? [];
        if (selected.Length == 0 && (selectedOnly || FileGrid.SelectedItems.Count != 0 || visible.Length == 0))
        {
            SetStatus(T("NothingToExport"),true);
            return;
        }
        var report = _report;
        var dialog = new ExportWindow(report,visible,selected,selectedOnly,_settings.ExportParent);
        var choice = await dialog.ShowDialog<ExportChoice?>(this);
        if (choice == null) return;
        await WorkAsync(T("Preparing"),async token =>
        {
            var export = new ExportService(_cache);
            var result = await export.ExportAsync(report,choice.Entries,choice.Parent,choice.Mode,Reporter(T("Exporting")),token);
            _lastExport = result.Folder;
            _settings.ExportParent = choice.Parent;
            Remember();
            SetStatus(T("Exported",result.Items,result.Files,ComparisonRow.FormatSize(result.Bytes)) + "    ·    " + result.Folder);
        });
    }
    private async void OpenFolderClick(object? sender,RoutedEventArgs e)
    {
        if (_lastExport == null) return;
        try
        {
            var folder = await StorageProvider.TryGetFolderFromPathAsync(_lastExport);
            if (folder == null || !await Launcher.LaunchFileAsync(folder)) SetStatus(T("CannotOpen",_lastExport),true);
        }
        catch (Exception e1) { SetStatus(e1.Message,true); }
    }
}
