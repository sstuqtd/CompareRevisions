using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using CompareRevisions.Core;

namespace CompareRevisions;

public sealed record CodeSide(string Prefix, string Change, string Suffix, IBrush Fill, IBrush Highlight);
public sealed class PreviewRow
{
    public PreviewLine Line { get; }
    public CodeSide Left { get; }
    public CodeSide Right { get; }
    public TranslateTransform Scroll { get; }
    public double NumberWidth { get; }
    private static readonly IBrush Old = Brush.Parse("#FFEDEE"), New = Brush.Parse("#E4F8EF"),
        OldHighlight = Brush.Parse("#FFC7CF"), NewHighlight = Brush.Parse("#A2EACF"),
        Missing = Brush.Parse("#F3F5F9");

    public PreviewRow(PreviewLine line,bool hex,TranslateTransform scroll)
    {
        Line=line;
        Scroll=scroll;
        NumberWidth=hex?82:54;
        string a=line.TextA??"", b=line.TextB??"";
        int start=0,end=0;
        bool highlight = line.Changed && line.TextA != null && line.TextB != null;
        if (highlight)
        {
            start=a.AsSpan().CommonPrefixLength(b.AsSpan());
            int remaining=Math.Min(a.Length,b.Length)-start;
            while (end < remaining && a[^(end+1)]==b[^(end+1)]) end++;
            if (start>0 && char.IsHighSurrogate(a[start-1])) start--;
            if (end>0 && char.IsLowSurrogate(a[^end])) end--;
        }
        CodeSide Side(string? input, IBrush fill, IBrush emphasis)
        {
            if (input == null) return new("","","",Missing,Brushes.Transparent);
            if (!highlight) return new(input,"","",line.Changed?fill:Brushes.White,Brushes.Transparent);
            return new(input[..start],input[start..^end],input[^end..],fill,emphasis);
        }
        Left=Side(line.TextA,Old,OldHighlight);
        Right=Side(line.TextB,New,NewHighlight);
    }
}

public partial class PreviewWindow : Window
{
    private readonly PreviewService? _service;
    private readonly ComparisonReport? _report;
    private readonly ComparisonRow? _row;
    private readonly TranslateTransform _scroll = new();
    private readonly CancellationTokenSource _stop = new();
    private PreviewMode _mode;
    private int[] _blocks = [];
    private int _current=-1;
    private bool _started,_loading;
    private double _longest;
    private PreviewPage? _page;

    public PreviewWindow() => InitializeComponent();

    public PreviewWindow(PreviewService service,ComparisonReport report,ComparisonRow row,bool properties=false) : this()
    {
        _service=service; _report=report; _row=row;
        _mode=properties || row.Entry.IsDirectory || row.Kind==ResultKind.Properties ? PreviewMode.Properties : PreviewMode.Auto;
        FileName.Text=row.Path;
        ToolTip.SetTip(FileName,row.Path);
        Title=$"CompareRevisions - r{report.Pair.A.Revision} vs r{report.Pair.B.Revision}";
        Result.Text=row.Label + "   ·   " + row.Detail;
        TitleA.Text=$"A   r{report.Pair.A.Revision}";
        TitleB.Text=$"B   r{report.Pair.B.Revision}";
        AutoView.IsEnabled=HexView.IsEnabled=!row.Entry.IsDirectory;
        ApplyRules.IsChecked=report.Options.Mode==ComparisonMode.Rules;
        InitializeImages();
        Closed+=(_,_)=> { _stop.Cancel(); _stop.Dispose(); ReleaseImages(); };
        SizeChanged+=(_,_)=>UpdateHorizontal();
        Opened+=async (_,_)=> { _started=true; await ReloadAsync(); };
    }

    private async Task ReloadAsync(long? offset=null)
    {
        if (!_started || _loading || _service==null || _report==null || _row==null) return;
        _loading=true;
        AutoView.Classes.Set("current",_mode==PreviewMode.Auto);
        HexView.Classes.Set("current",_mode==PreviewMode.Hex);
        PropertyView.Classes.Set("current",_mode==PreviewMode.Properties);
        ViewButtons.IsEnabled=ApplyRules.IsEnabled=Spaces.IsEnabled=PageButtons.IsEnabled=Prev.IsEnabled=Next.IsEnabled=false;
        Empty.Text=T("ReadingFiles");
        Empty.IsVisible=true;
        _blocks=[];
        _current=-1;
        _page=null;
        _longest=0;
        Horizontal.IsVisible=PageButtons.IsVisible=false;
        Lines.ItemsSource=null;
        InfoA.Text=InfoB.Text=Footnote.Text=DiffCount.Text="";
        bool imageMode=_mode==PreviewMode.Auto && ImagePreview.Supports(_row.Path);
        TextOptions.IsVisible=DiffNavigation.IsVisible=Lines.IsVisible=!imageMode;
        ZoomButtons.IsVisible=ImagePanes.IsVisible=false;
        var token=_stop.Token;
        try
        {
            if (imageMode)
            {
                if (_images == null)
                {
                    var decoded=await _service.ReadFilesAsync(_report.Pair,_row.Entry,
                        (left,right)=>ImagePreview.Load(left,right,token),token);
                    if (token.IsCancellationRequested) { decoded.Dispose(); return; }
                    _images=decoded;
                }
                ShowImages(_images);
                return;
            }
            var opt = new PreviewOptions(ApplyRules.IsChecked==true,Spaces.IsChecked==true,_mode,offset);
            _page=await _service.LoadAsync(_report,_row,opt,token);
            if (token.IsCancellationRequested) return;
            _blocks=_page.Blocks;
            InfoA.Text=_page.FormatA;
            InfoB.Text=_page.FormatB;
            Footnote.Text=_page.Note;
            PageButtons.IsVisible=_page.IsHex && _page.Total>PreviewService.HexPageSize;
            PageBack.IsEnabled=_page.Offset>0;
            PageForward.IsEnabled=_page.Offset+PreviewService.HexPageSize<_page.Total;
            var rows=_page.Lines.Select(line=>new PreviewRow(line,_page.IsHex,_scroll)).ToList();
            static int Columns(string? text) => text==null?0:text.Length+text.Count(c=>c>255);
            foreach (var row in _page.Lines) _longest=Math.Max(_longest,Math.Max(Columns(row.TextA),Columns(row.TextB))*8.6);
            Lines.ItemsSource=rows;
            Empty.Text=_mode==PreviewMode.Properties?T("NoProperties"):T("NoContents");
            Empty.IsVisible=rows.Count==0;
            Prev.IsEnabled=Next.IsEnabled=_blocks.Length!=0;
            _current=-1;
            DiffCount.Text=T("NoChangesHere");
            if (_blocks.Length>0) Jump(1);
            else if (rows.Count>0) Lines.ScrollIntoView(0);
            Horizontal.Value=0;
            UpdateHorizontal();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Empty.Text=T("PreviewProblem")+"\n"+ex.Message;
            Empty.IsVisible=true;
            PageButtons.IsVisible=false;
            Footnote.Text=T("PreviewError");
        }
        finally
        {
            if (!token.IsCancellationRequested)
            {
                ViewButtons.IsEnabled=PageButtons.IsEnabled=true;
                ApplyRules.IsEnabled=_mode==PreviewMode.Auto && _page?.IsHex==false;
                Spaces.IsEnabled=_page?.IsHex==false;
            }
            _loading=false;
        }
    }

    private void UpdateHorizontal()
    {
        double width=Math.Max(200,(Lines?.Bounds.Width??0)/2-(_page?.IsHex==true?100:72));
        Horizontal.ViewportSize=width;
        Horizontal.Maximum=Math.Max(0,_longest-width+16);
        Horizontal.IsVisible=Horizontal.Maximum>0;
    }
    private void HorizontalChanged(object? sender,RangeBaseValueChangedEventArgs e) => _scroll.X=-e.NewValue;

    private void Jump(int step)
    {
        if (_blocks.Length==0) return;
        _current=(_current+step+_blocks.Length)%_blocks.Length;
        Lines.SelectedIndex=_blocks[_current];
        Lines.ScrollIntoView(_blocks[_current]);
        DiffCount.Text=T("BlockCount",_current+1,_blocks.Length);
    }
    private void SelectionChanged(object? sender,SelectionChangedEventArgs e)
    {
        if (_loading || Lines.SelectedIndex<0 || _blocks.Length==0) return;
        int index=Array.FindLastIndex(_blocks,i=>i<=Lines.SelectedIndex);
        _current=index;
        DiffCount.Text=T("BlockCount",index+1,_blocks.Length);
    }
    private async void ViewChanged(object? sender,RoutedEventArgs e)
    {
        _mode=sender==HexView?PreviewMode.Hex:sender==PropertyView?PreviewMode.Properties:PreviewMode.Auto;
        await ReloadAsync();
    }
    private async void OptionChanged(object? sender,RoutedEventArgs e) => await ReloadAsync();
    private void PrevClick(object? sender,RoutedEventArgs e) => Jump(-1);
    private void NextClick(object? sender,RoutedEventArgs e) => Jump(1);
    private async void PageBackClick(object? sender,RoutedEventArgs e) => await ReloadAsync(_page?.Offset-PreviewService.HexPageSize);
    private async void PageForwardClick(object? sender,RoutedEventArgs e) => await ReloadAsync(_page?.Offset+PreviewService.HexPageSize);
    private async void CopyAClick(object? sender,RoutedEventArgs e) => await CopyLines(true);
    private async void CopyBClick(object? sender,RoutedEventArgs e) => await CopyLines(false);
    private async Task CopyLines(bool a)
    {
        if (Clipboard==null || Lines.SelectedItems==null) return;
        var selection=Lines.SelectedItems.OfType<PreviewRow>().ToHashSet();
        var data=Lines.ItemsSource?.Cast<PreviewRow>().Where(selection.Contains)
            .Select(x=>a?x.Line.TextA:x.Line.TextB).OfType<string>() ?? [];
        try { await Clipboard.SetTextAsync(string.Join(Environment.NewLine,data)); }
        catch (Exception ex) { Footnote.Text=ex.Message; }
    }
    private void PreviewKeyDown(object? sender,KeyEventArgs e)
    {
        if (e.Key==Key.F7) { Jump(e.KeyModifiers.HasFlag(KeyModifiers.Shift)?-1:1); e.Handled=true; }
    }
    private void CloseClick(object? sender,RoutedEventArgs e) => Close();
}
