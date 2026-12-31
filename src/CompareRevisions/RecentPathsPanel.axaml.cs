using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using CompareRevisions.Core;

namespace CompareRevisions;

public sealed record RecentPathRow(string Path, bool CanUp, bool CanDown);

public partial class RecentPathsPanel : UserControl
{
    private LocalSettings _settings = null!;
    private TextBox _source = null!;
    private Grid _host = null!;
    private int _editIndex;
    private Point? _resizeAt;
    private Size _initialSize;
    private (int Index,string Path)? _removed;
    internal Func<string,Task> CopyPath { get; set; } = null!;
    internal event Action<string>? Selected;

    public RecentPathsPanel() => InitializeComponent();

    internal void Attach(LocalSettings settings,TextBox source,Grid host)
    {
        _settings=settings;
        _source=source;
        _host=host;
        host.SizeChanged+=(_,_)=>Fit();
        source.SizeChanged+=(_,_)=>Fit();
    }

    internal void Show()
    {
        _removed=null;
        IsVisible=true;
        PathScroll.Offset=default;
        Refresh();
        Fit();
        NewPath.Focus();
    }
    internal void Hide()
    {
        IsVisible=false;
        PathEditor.Text="";
        _removed=null;
    }
    private void Refresh(string? note=null)
    {
        var paths=_settings.Recent;
        PathList.ItemsSource=paths.Select((path,i)=>new RecentPathRow(path,i>0,i<paths.Count-1)).ToArray();
        Heading.Text=T("PathHistory")+"  ·  "+paths.Count;
        NewPath.IsVisible=PathScroll.IsVisible=true;
        Editor.IsVisible=false;
        NoPaths.IsVisible=paths.Count==0;
        UndoPath.IsVisible=_removed!=null;
        Note(note??T("HistoryHint"));
        Fit();
    }
    private void Note(string message,bool error=false)
    {
        HistoryNote.Text=message;
        HistoryNote.Foreground=error ? Palette.Red : Palette.Gray;
    }
    private void Persist()
    {
        if (_settings.Save() is { } error) Note(T("SettingError",error),true);
    }
    private void Fit()
    {
        if (!IsVisible || _source==null || _host.Bounds.Width<=0) return;
        var origin=_source.TranslatePoint(new Point(0,_source.Bounds.Height+4),_host)??new Point(20,56);
        Margin=new Thickness(origin.X,origin.Y,0,0);
        double maxWidth=Math.Max(320,_host.Bounds.Width-origin.X-18);
        Width=Math.Clamp(_source.Bounds.Width+_settings.HistoryWidthOffset,320,maxWidth);
        MaxHeight=Math.Max(240,_host.Bounds.Height-origin.Y-24);
        if (Editor.IsVisible) Height=double.NaN;
        else if (_settings.HistoryHeight>0) Height=Math.Clamp(_settings.HistoryHeight,135,MaxHeight);
        else { Height=double.NaN; MaxHeight=Math.Min(460,MaxHeight); }
    }
    private void ResizeStart(object? sender,PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(Grip).Properties.IsLeftButtonPressed) return;
        _resizeAt=e.GetPosition(_host);
        _initialSize=Bounds.Size;
        e.Pointer.Capture(Grip);
        e.Handled=true;
    }
    private void ResizeMove(object? sender,PointerEventArgs e)
    {
        if (_resizeAt is not { } start || e.Pointer.Captured!=Grip) return;
        var delta=e.GetPosition(_host)-start;
        double maxWidth=Math.Max(320,_host.Bounds.Width-Margin.Left-18);
        _settings.HistoryWidthOffset=Math.Clamp(_initialSize.Width+delta.X,320,maxWidth)-_source.Bounds.Width;
        if (!Editor.IsVisible && Math.Abs(delta.Y)>2)
            _settings.HistoryHeight=Math.Clamp(_initialSize.Height+delta.Y,135,Math.Max(240,_host.Bounds.Height-Margin.Top-24));
        Fit();
    }
    private void ResizeEnd(object? sender,PointerReleasedEventArgs e)
    {
        if (e.Pointer.Captured==Grip) e.Pointer.Capture(null);
    }
    private void ResizeLost(object? sender,PointerCaptureLostEventArgs e)
    {
        if (_resizeAt==null) return;
        _resizeAt=null;
        Persist();
    }
    private void AutoSizeClick(object? sender,RoutedEventArgs e)
    {
        _settings.HistoryHeight=_settings.HistoryWidthOffset=0;
        Fit();
        Persist();
    }
    private void LoadClick(object? sender,RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: RecentPathRow row }) return;
        Hide();
        Selected?.Invoke(row.Path);
    }
    private async void CopyClick(object? sender,RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: RecentPathRow row }) return;
        try { await CopyPath(row.Path); Note(T("Copied")); }
        catch (Exception ex) { Note(ex.Message,true); }
    }
    private void Move(object? sender,int offset)
    {
        if (sender is not Button { DataContext: RecentPathRow row }) return;
        var paths=_settings.Recent;
        int i=paths.IndexOf(row.Path),j=i+offset;
        if (i<0 || j<0 || j>=paths.Count) return;
        (paths[i],paths[j])=(paths[j],paths[i]);
        _settings.KeepRecentOrder=true;
        Refresh(T("ManualOrder"));
        Persist();
        PathList.ContainerFromIndex(j)?.BringIntoView();
    }
    private void MoveUp(object? sender,RoutedEventArgs e) => Move(sender,-1);
    private void MoveDown(object? sender,RoutedEventArgs e) => Move(sender,1);
    private void RemoveClick(object? sender,RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: RecentPathRow row }) return;
        int i=_settings.Recent.IndexOf(row.Path);
        if (i<0) return;
        _removed=(i,row.Path);
        _settings.Recent.RemoveAt(i);
        Refresh(T("HistoryRemoved"));
        Persist();
    }
    private void UndoClick(object? sender,RoutedEventArgs e)
    {
        if (_removed is not { } last) return;
        if (!_settings.Recent.Contains(last.Path))
            _settings.Recent.Insert(Math.Min(last.Index,_settings.Recent.Count),last.Path);
        _removed=null;
        Refresh();
        Persist();
    }

    private void EditClick(object? sender,RoutedEventArgs e)
    {
        if (sender is Button { DataContext: RecentPathRow row }) Edit(_settings.Recent.IndexOf(row.Path),row.Path);
    }
    private void AddClick(object? sender,RoutedEventArgs e) => Edit(-1,_source.Text??"");
    private void Edit(int index,string path)
    {
        _editIndex=index;
        Heading.Text=T(index<0?"AddPath":"EditPath");
        Editor.IsVisible=true;
        NewPath.IsVisible=PathScroll.IsVisible=NoPaths.IsVisible=UndoPath.IsVisible=false;
        PathEditor.Text=path;
        Note(T("HistoryEditHint"));
        Fit();
        PathEditor.Focus();
        PathEditor.SelectAll();
    }
    private void SaveClick(object? sender,RoutedEventArgs e)
    {
        string value=PathEditor.Text?.Trim().Trim('"')??"";
        var paths=_settings.Recent;
        try
        {
            if (string.IsNullOrWhiteSpace(value) || value.IndexOfAny(['\r','\n','\0'])>=0)
                throw new ArgumentException(T("NeedSource"));
            if (value.Contains("://",StringComparison.Ordinal)) _=SvnClient.AsciiUrl(value);
            else if (!Path.IsPathFullyQualified(value) && !Directory.Exists(value) && !File.Exists(value))
                throw new ArgumentException(T("HistoryInvalid"));
            if (paths.IndexOf(value) is int existing && existing>=0 && existing!=_editIndex)
                throw new ArgumentException(T("DuplicatePath"));
        }
        catch (Exception ex) when (ex is ArgumentException or UriFormatException)
        {
            Note(ex.Message,true);
            return;
        }
        if (_editIndex<0) _settings.Remember(value);
        else paths[_editIndex]=value;
        _removed=null;
        Refresh(T("HistorySaved"));
        Persist();
    }
    private void CancelClick(object? sender,RoutedEventArgs e) => Refresh();
    private void CloseClick(object? sender,RoutedEventArgs e) { Hide(); _source.Focus(); }
    private void EditorKeyDown(object? sender,KeyEventArgs e)
    {
        if (e.Key==Key.Enter) { e.Handled=true; SaveClick(sender,e); }
    }
    private void PanelKeyDown(object? sender,KeyEventArgs e)
    {
        if (e.Key!=Key.Escape) return;
        e.Handled=true;
        if (Editor.IsVisible) Refresh();
        else CloseClick(sender,e);
    }
}
