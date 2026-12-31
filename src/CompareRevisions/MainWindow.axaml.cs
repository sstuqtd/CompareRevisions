using System.Globalization;
using CompareOptions = CompareRevisions.Core.CompareOptions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CompareRevisions.Core;

namespace CompareRevisions;

public partial class MainWindow : Window
{
    private readonly SvnClient _svn = new();
    private readonly RevisionCache _cache;
    private readonly LocalSettings _settings = LocalSettings.Load();
    private readonly List<LogRow> _log = [];
    private readonly List<FileRow> _results = [];
    private readonly List<(Button Button, TextBlock Count, ResultKind? Kind)> _filters = [];
    private CompareOptions _options = CompareOptions.Default;
    private CancellationTokenSource? _busy;
    private bool _ready, _syncing, _closeAfterCancel;
    private Repository? _repo;
    private string? _loadedSource;
    private long? _next;
    private ComparisonReport? _report;
    private ResultKind? _filter;
    private string? _lastExport;
    private LogRow? _contextLog;
    private readonly SwapMotion _swapMotion = new();

    public MainWindow() : this(null) { }
    public MainWindow(string? startupTarget)
    {
        _cache = new RevisionCache(_svn);
        LoadLanguage(_settings.Language);
        ApplyResources();
        InitializeComponent();
        foreach (var code in LanguageCodes.Skip(1))
            LanguageBox.Items.Add(new ComboBoxItem {Content=Strings.NativeName(code)});
        LanguageBox.SelectedIndex = Math.Max(0,Array.IndexOf(LanguageCodes,_settings.Language));
        TranslateHeaders();
        BuildFilters();
        BinaryMode.IsChecked = true;
        SourceBox.Text = startupTarget ?? _settings.Recent.FirstOrDefault() ?? "";
        RecentPaths.Attach(_settings,SourceBox,Workspace);
        RecentPaths.Selected+=async path=>
        {
            SourceBox.Text=path;
            await LoadSourceAsync();
        };
        RecentPaths.CopyPath=path=>Clipboard?.SetTextAsync(path) ??
            Task.FromException(new InvalidOperationException(T("ClipboardUnavailable")));
        AddHandler(PointerPressedEvent,(_,e)=>
        {
            if (RecentPaths.IsVisible && e.Source is Visual target &&
                target!=RecentPaths && !RecentPaths.IsVisualAncestorOf(target) &&
                target!=RecentButton && !RecentButton.IsVisualAncestorOf(target))
                RecentPaths.Hide();
        },RoutingStrategies.Tunnel,true);
        SourceBox.TextChanged += (_,_) =>
        {
            if (_ready && !_syncing && _repo != null && Source != _loadedSource) ResetSource();
        };
        LogGrid.AddHandler(PointerPressedEvent, LogPointerPressed, RoutingStrategies.Tunnel);
        LogGrid.ContextMenu!.Closed += (_,_) => _contextLog = null;
        FileGrid.AddHandler(PointerPressedEvent, FilePointerPressed, RoutingStrategies.Tunnel);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, Dropped);
        _ready = true;
        UpdateControls();
        Opened += async (_, _) =>
        {
            if (Screens.ScreenFromWindow(this) is { } screen)
            {
                double w = screen.WorkingArea.Width / screen.Scaling, h = screen.WorkingArea.Height / screen.Scaling;
                Width = Math.Min(Width, Math.Max(MinWidth, w - 36));
                Height = Math.Min(Height, Math.Max(MinHeight, h - 64));
                if (w < MinWidth + 15 || h < MinHeight + 46) WindowState = WindowState.Maximized;
            }
            if (!string.IsNullOrWhiteSpace(startupTarget)) await LoadSourceAsync();
        };
        Closing += (_, e) =>
        {
            if (_busy == null) return;
            e.Cancel = true;
            _closeAfterCancel = true;
            _busy.Cancel();
        };
        Closed += (_, _) => { _swapMotion.Stop(); _cache.Dispose(); };
    }

    private string Source => SourceBox.Text?.Trim().Trim('"') ?? "";
    private bool IsIdle => _busy == null;
    private bool HasSource => _repo != null && _loadedSource == Source;
    private ComparisonMode Mode => RulesMode.IsChecked == true ? ComparisonMode.Rules :
        CrcMode.IsChecked == true ? ComparisonMode.Crc32 : ComparisonMode.Binary;
    private static long? ParseRevision(string? text) => long.TryParse(text?.Trim().TrimStart('r','R'),
        NumberStyles.None, CultureInfo.InvariantCulture, out var rev) ? rev : null;
    private long? A => ParseRevision(RevisionA.Text);
    private long? B => ParseRevision(RevisionB.Text);
    private bool CanCompare => HasSource && A.HasValue && B.HasValue && A != B;
    private List<FileRow> SelectedRows => FileGrid.SelectedItems.OfType<FileRow>().ToList();

    private void SetStatus(string message, bool error = false)
    {
        Status.Text = message.Replace('\n', ' ').Replace('\r',' ');
        ToolTip.SetTip(Status, message);
        StatusDot.Fill = error ? Palette.Red : IsIdle ? Palette.BTeal : Palette.ABlue;
        Status.Foreground = error ? Palette.Red : Palette.Gray;
    }
    private void Remember()
    {
        if (_repo != null) _settings.Profiles[_repo.Url] = _options;
        if (_settings.Save() is { } error) SetStatus(T("SettingError",error), true);
    }
    private void UpdateControls()
    {
        if (!_ready) return;
        bool idle = IsIdle;
        LanguageBox.IsEnabled = SourceBox.IsEnabled = BrowseButton.IsEnabled = LoadButton.IsEnabled = idle;
        RecentButton.IsEnabled = SettingsButton.IsEnabled = idle;
        if (!idle && RecentPaths.IsVisible) RecentPaths.Hide();
        MoreButton.IsEnabled = idle && _next.HasValue && HasSource;
        RevisionControls.IsEnabled = Modes.IsEnabled = OptionsButton.IsEnabled = idle;
        LogGrid.IsEnabled = FileGrid.IsEnabled = LogSearch.IsEnabled = FileSearch.IsEnabled = Filters.IsEnabled = idle;
        CompareButton.IsEnabled = idle && CanCompare;
        ExportButton.IsEnabled = idle && _report is { ExportableCount: > 0 };
        Progress.IsVisible = CancelButton.IsVisible = !idle;
        OptionsLabel.Text = T("Options") + (_options.Ignore.Count > 0 ? $" · {_options.Ignore.Count}" : "");
        OpenFolderButton.IsVisible = idle && _lastExport != null;
        ReadOnlyLabel.Text = T("ReadOnly") + (_repo == null ? "" : $"   ·   HEAD r{_repo.Head}");
    }

    private async Task WorkAsync(string message, Func<CancellationToken, Task> work)
    {
        if (!IsIdle) return;
        using var cancel = new CancellationTokenSource();
        _busy = cancel;
        Progress.IsIndeterminate = true;
        UpdateControls();
        SetStatus(message);
        try
        {
            await work(cancel.Token);
            if (StatusDot.Fill != Palette.Red) StatusDot.Fill = Palette.BTeal;
        }
        catch (OperationCanceledException) { SetStatus(T("Cancelled")); StatusDot.Fill = Palette.Gray; }
        catch (Exception ex)
        {
            SetStatus(ex.Message, true);
            if (!_closeAfterCancel) await MessageWindow.ShowAsync(this,T("OperationFailed"),ex.Message,true);
        }
        finally
        {
            _busy = null;
            UpdateControls();
            if (_closeAfterCancel) Dispatcher.UIThread.Post(Close);
        }
    }

    private IProgress<WorkProgress> Reporter(string label)
    {
        var job = _busy;
        return new Progress<WorkProgress>(p =>
        {
            if (job != _busy || job!.IsCancellationRequested || p.Total == 0 || p.Completed >= p.Total) return;
            Progress.IsIndeterminate = false;
            Progress.Maximum = p.Total;
            Progress.Value = p.Completed;
            SetStatus($"{label}  {p.Completed} / {p.Total}    {p.Path}");
        });
    }

    private void ResetSource()
    {
        _syncing = true;
        if (_repo != null)
        {
            _options = CompareOptions.Default;
            SetMode(_options.Mode);
        }
        _log.Clear();
        _next = null;
        _repo = null;
        _loadedSource = null;
        _lastExport = null;
        LogGrid.ItemsSource = null;
        LogCount.Text = T("NoLogs");
        LogEmptyTitle.Text = T("OpenSource");
        LogEmptyTip.Text = T("DropTip");
        LogEmpty.IsVisible = true;
        RevisionA.Text = RevisionB.Text = "";
        LogSearch.Text = "";
        _syncing = false;
        ResetReport();
        SetStatus(T("PressEnter"));
        UpdateControls();
    }

    private async Task LoadSourceAsync()
    {
        string target = Source;
        if (target.Length == 0)
        {
            SetStatus(T("SelectSource"), true);
            SourceBox.Focus();
            return;
        }
        await WorkAsync(T("Loading"), async token =>
        {
            if (_loadedSource != target) ResetSource();
            SetStatus(T("Loading"));
            var repo = await _svn.OpenAsync(target,token);
            var page = await _svn.LogAsync(repo,token:token);
            token.ThrowIfCancellationRequested();
            var profile = _settings.Profiles.GetValueOrDefault(repo.Url);
            _syncing = true;
            _repo = repo;
            _loadedSource = target;
            _next = page.NextRevision;
            _options = profile is { Ignore:not null, Rules:not null } ? profile : _options;
            _log.Clear();
            _log.AddRange(page.Entries.Select(l => new LogRow(l)));
            LogSearch.Text = "";
            FileSearch.Text = "";
            SetMode(_options.Mode);
            DisplayLog();
            if (_log.FirstOrDefault() is { } latest)
            {
                LogGrid.SelectedItem = latest;
                SetPair(Math.Max(0, latest.Revision-1), latest.Revision);
            }
            else SetPair(null,null);
            _syncing = false;
            ResetReport();
            _settings.Remember(target);
            SetStatus(T("Loaded",_log.Count) + "    ·    " + repo.DisplayUrl);
            Remember();
        });
    }

    private void DisplayLog()
    {
        if (!_ready) return;
        bool previous = _syncing;
        _syncing = true;
        var selected = LogGrid.SelectedItems.OfType<LogRow>().ToArray();
        string q = LogSearch.Text?.Trim() ?? "";
        var visible = q.Length == 0 ? _log.ToList() : _log.Where(r => r.Matches(q)).ToList();
        LogGrid.ItemsSource = visible;
        LogGrid.SelectedItems.Clear();
        foreach (var item in selected)
            if (visible.Contains(item)) LogGrid.SelectedItems.Add(item);
        LogCount.Text = q.Length == 0 ? T("LogCount",_log.Count) : $"{visible.Count} / {_log.Count}";
        LogEmpty.IsVisible = visible.Count == 0;
        if (HasSource)
        {
            LogEmptyTitle.Text = q.Length == 0 ? T("NoLogYet") : T("NoLogMatch");
            LogEmptyTip.Text = _next.HasValue ? T("MoreAvailable") : T("CheckQuery");
        }
        _syncing = previous;
    }

    private void MarkRevisions()
    {
        long? a = A, b = B;
        foreach (var row in _log)
            row.Side = (row.Revision == a, row.Revision == b) switch
            {
                (true, true) => "A/B",
                (true, false) => "A",
                (false, true) => "B",
                _ => ""
            };
    }

    private void SetPair(long? a, long? b)
    {
        bool previous = _syncing;
        _syncing = true;
        RevisionA.Text = a?.ToString() ?? "";
        RevisionB.Text = b?.ToString() ?? "";
        _syncing = previous;
        CriteriaChanged();
    }

    private void CriteriaChanged()
    {
        if (!_ready) return;
        MarkRevisions();
        if (_report != null && (A != _report.Pair.A.Revision || B != _report.Pair.B.Revision || _options != _report.Options))
            ResetReport();
        if (_report == null) ShowRevisionPrompt();
        UpdateControls();
    }
    private void SetMode(ComparisonMode mode)
    {
        CrcMode.IsChecked = mode == ComparisonMode.Crc32;
        BinaryMode.IsChecked = mode == ComparisonMode.Binary;
        RulesMode.IsChecked = mode == ComparisonMode.Rules;
    }

    private void ModeChanged(object? sender, RoutedEventArgs e)
    {
        if (!_ready || _syncing || sender is not RadioButton { IsChecked:true }) return;
        _options = _options with { Mode = Mode };
        CriteriaChanged();
        Remember();
    }

    private void RevisionTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_syncing || !_ready) return;
        CriteriaChanged();
        if (sender is TextBox { IsFocused: true }) ShowPairStatus();
    }

    private void ShowPairStatus()
    {
        if (!IsIdle || !HasSource || _report != null) return;
        SetStatus(CanCompare ? T("VersionsSelected",A,B) : A.HasValue && A == B ? T("SameRev") : T("Choose"));
    }

    private void LogSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        // Browsing a row or opening its menu must never replace either endpoint.
        if (!_ready || _syncing || !IsIdle || _contextLog != null || LogGrid.SelectedItems.Count < 2) return;
        var selected = LogGrid.SelectedItems.OfType<LogRow>().Select(r => r.Revision).ToArray();
        SetPair(selected.Min(), selected.Max());
        SetStatus(T(selected.Length > 2 ? "RangeNotice" : "VersionsSelected",A,B));
    }

    private async void MoreClick(object? sender,RoutedEventArgs e)
    {
        if (!HasSource || _next == null) return;
        await WorkAsync(T("OlderLogs"), async token =>
        {
            var page = await _svn.LogAsync(_repo!, _next, token: token);
            _log.AddRange(page.Entries.Select(l => new LogRow(l)));
            _next = page.NextRevision;
            DisplayLog();
            MarkRevisions();
            SetStatus(T("Loaded",_log.Count) + (_next == null ? " · " + T("Oldest") : ""));
        });
    }

    private async void BrowseClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            var dirs = await StorageProvider.OpenFolderPickerAsync(new() { Title=T("PickSource"), AllowMultiple=false });
            if (dirs.FirstOrDefault()?.TryGetLocalPath() is { } dir)
            {
                SourceBox.Text = dir;
                await LoadSourceAsync();
            }
        }
        catch (Exception ex) { SetStatus(T("NoPicker") + ex.Message,true); }
    }
    private void RecentClick(object? sender, RoutedEventArgs e)
    {
        if (RecentPaths.IsVisible) RecentPaths.Hide();
        else if (IsIdle) RecentPaths.Show();
    }

    private async void SettingsClick(object? sender,RoutedEventArgs e)
    {
        if (!IsIdle) return;
        RecentPaths.Hide();
        var choice=await new SettingsWindow(_settings).ShowDialog<SettingsChoice?>(this);
        if (choice==null) return;
        _settings.SwapAnimation=choice.Animation;
        _settings.SwapSound=choice.Sound;
        _settings.SoundVolume=choice.Volume;
        _settings.KeepRecentOrder=choice.KeepOrder;
        if (choice.ResetSize) _settings.HistoryWidthOffset=_settings.HistoryHeight=0;
        Remember();
    }
    private void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = IsIdle && e.DataTransfer.Contains(DataFormat.File) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }
    private async void Dropped(object? sender, DragEventArgs e)
    {
        if (IsIdle && e.DataTransfer.TryGetFiles()?.FirstOrDefault()?.TryGetLocalPath() is { } file)
        {
            e.Handled = true;
            SourceBox.Text = file;
            await LoadSourceAsync();
        }
    }

    private async void LoadClick(object? sender, RoutedEventArgs e) => await LoadSourceAsync();
    private async void SourceKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key==Key.Down && e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        { e.Handled=true; RecentClick(sender,e); return; }
        if (e.Key == Key.Enter) { e.Handled = true; await LoadSourceAsync(); }
    }
    private async void WindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled) return;
        if (RecentPaths.IsVisible)
        {
            if (e.Key==Key.Escape) { RecentPaths.Hide(); SourceBox.Focus(); e.Handled=true; }
            return;
        }
        if (e.Key == Key.F5 && IsIdle) { e.Handled = true; await LoadSourceAsync(); }
        if (e.Key == Key.Escape && !IsIdle) { e.Handled = true; _busy?.Cancel(); }
        if (e.Key == Key.E && HasModifier(e) && ExportButton.IsEnabled)
        { e.Handled = true; await ShowExportAsync(false); }
    }
    private static bool HasModifier(KeyEventArgs e) => (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;
    private void CancelClick(object? sender, RoutedEventArgs e) => _busy?.Cancel();
    private void SwapClick(object? sender, RoutedEventArgs e)
    {
        long? beforeA=A, beforeB=B;
        SetPair(B,A);
        ShowPairStatus();
        if (beforeA==beforeB) return;
        _swapMotion.Stop();
        if (_settings.SwapAnimation) _swapMotion.Play(SwapLayer,RevisionA,RevisionB,beforeA,beforeB);
        if (_settings.SwapSound) _=SwapAudio.PlayAsync(_settings.SoundVolume);
    }

    private static DataGridRow? RowAt(object? element) => (element as Visual)?.FindAncestorOfType<DataGridRow>(true);
    private void LogPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        _contextLog = e.GetCurrentPoint(LogGrid).Properties.IsRightButtonPressed
            ? RowAt(e.Source)?.DataContext as LogRow : null;
    }
    private LogRow? CurrentLog => _contextLog ?? LogGrid.SelectedItem as LogRow;
    private void SetEndpoint(TextBox target)
    {
        if (!IsIdle || CurrentLog is not { } row) return;
        target.Text = row.Revision.ToString(CultureInfo.InvariantCulture);
        CriteriaChanged();
        ShowPairStatus();
    }
    private void SetAClick(object? sender, RoutedEventArgs e) => SetEndpoint(RevisionA);
    private void SetBClick(object? sender, RoutedEventArgs e) => SetEndpoint(RevisionB);
    private async void LogDetailsClick(object? sender, RoutedEventArgs e)
    {
        if (CurrentLog is { } row)
            await MessageWindow.ShowAsync(this, $"r{row.Revision}    {row.Author}    {row.Date}",row.Message);
    }
    private async void CopyRevisionClick(object? sender, RoutedEventArgs e) => await CopyAsync(CurrentLog?.Revision.ToString());
    private async void CopyMessageClick(object? sender, RoutedEventArgs e) => await CopyAsync(CurrentLog?.Message);
    private async Task CopyAsync(string? text)
    {
        if (string.IsNullOrEmpty(text) || Clipboard == null) return;
        try { await Clipboard.SetTextAsync(text); SetStatus(T("Copied")); }
        catch (Exception ex) { SetStatus(ex.Message,true); }
    }
    private async void ComparePreviousClick(object? sender, RoutedEventArgs e)
    {
        if (CurrentLog is not { } log) return;
        SetPair(log.Revision-1, log.Revision);
        await RunCompareAsync();
    }
    private async void LogDoubleTapped(object? sender,TappedEventArgs e)
    {
        if (RowAt(e.Source)?.DataContext is not LogRow row) return;
        if (LogGrid.SelectedItems.Count < 2) SetPair(row.Revision-1,row.Revision);
        await RunCompareAsync();
    }
    private async void LogKeyDown(object? sender, KeyEventArgs e)
    {
        _contextLog = null;
        if (e.Key == Key.Enter) { e.Handled = true; await RunCompareAsync(); }
        if (e.Key == Key.C && HasModifier(e)) { e.Handled = true; await CopyAsync((LogGrid.SelectedItem as LogRow)?.Revision.ToString()); }
    }
    private async void RevisionKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; await RunCompareAsync(); }
    }
}
