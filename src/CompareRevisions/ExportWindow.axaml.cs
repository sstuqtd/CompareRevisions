using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using CompareRevisions.Core;

namespace CompareRevisions;

public sealed record ExportChoice(string Parent, ExportMode Mode, ComparisonRow[] Entries);

public partial class ExportWindow : Window
{
    private readonly ComparisonRow[] _all = [], _visible = [], _selected = [];
    private readonly bool _ready;
    private ComparisonRow[] Rows => Selected.IsChecked == true ? _selected : VisibleRows.IsChecked == true ? _visible : _all;
    private ExportMode Mode => (ExportMode)ContentMode.SelectedIndex;

    public ExportWindow() => InitializeComponent();

    public ExportWindow(ComparisonReport report,ComparisonRow[] visible, ComparisonRow[] selected, bool selectedOnly,string previous) : this()
    {
        _all = report.Rows.Where(x=>x.IsExportable).ToArray();
        _visible=visible.Where(x=>x.IsExportable).ToArray();
        _selected=selected.Where(x=>x.IsExportable).ToArray();
        Caption.Text = report.Pair.Title + "    ·    " + report.Options.ModeName;
        All.Content = T("AllEligible",_all.Length);
        VisibleRows.Content = T("Visible",_visible.Length);
        Selected.Content = T(_selected.Any(row=>row.Entry.IsDirectory) ? "SelectedFolder" : "Selected",_selected.Length);
        VisibleRows.IsEnabled = _visible.Length>0;
        Selected.IsEnabled = _selected.Length>0;
        if (selectedOnly || _selected.Length > 0) Selected.IsChecked=true;
        else if (_visible.Length>0 && _visible.Length<_all.Length) VisibleRows.IsChecked=true;
        else All.IsChecked=true;
        string a = $"A_r{report.Pair.A.Revision}", b = $"B_r{report.Pair.B.Revision}";
        ContentMode.ItemsSource = new[]
        {
            T("ExportB",b),
            T("ExportAB",a,b),
            T("ExportA",a),
            T("ExportLists")
        };
        ContentMode.SelectedIndex=0;
        Destination.Text = Directory.Exists(previous) ? previous : "";
        if (report.ErrorCount>0)
        {
            Warning.IsVisible=true;
            Warning.Text=T("ExportErrors",report.ErrorCount);
        }
        _ready=true;
        ChoiceChanged(null,new());
    }

    private void ChoiceChanged(object? sender,RoutedEventArgs e)
    {
        if (!_ready) return;
        var rows=Rows;
        int a = Mode is ExportMode.Both or ExportMode.OlderSide ? rows.Count(r=>!r.Entry.IsDirectory && r.Entry.HasA) : 0;
        int b = Mode is ExportMode.Both or ExportMode.NewerSide ? rows.Count(r=>!r.Entry.IsDirectory && r.Entry.HasB) : 0;
        Summary.Text=T("ExportSummary",rows.Length,a+b);
        Confirm.IsEnabled=rows.Length>0;
    }
    private async void BrowseClick(object? sender,RoutedEventArgs e)
    {
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new() {Title=T("PickExport"),AllowMultiple=false});
            if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path) Destination.Text=path;
        }
        catch (Exception ex) { Problem.Text=ex.Message; }
    }
    private void ConfirmClick(object? sender,RoutedEventArgs e)
    {
        string parent=Destination.Text?.Trim().Trim('"') ?? "";
        if (!Directory.Exists(parent)) { Problem.Text=T("NeedDir"); return; }
        Close(new ExportChoice(parent,Mode,Rows));
    }
    private void CancelClick(object? sender,RoutedEventArgs e) => Close();
}
