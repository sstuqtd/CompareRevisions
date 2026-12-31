using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CompareRevisions.Checks;
using CompareRevisions.Core;

namespace CompareRevisions.UiChecks;

internal static partial class Program
{
    private static string _output = "";
    private static Fixture _fixture = null!;
    private static IClassicDesktopStyleApplicationLifetime Desktop =>
        (IClassicDesktopStyleApplicationLifetime)Application.Current!.ApplicationLifetime!;
    private static T Get<T>(this Window window,string name) where T:Control
        => window.FindControl<T>(name) ?? throw new Exception($"Cannot find {name} in {window.Title}");
    private static void Click(this Window window,string name)
    {
        var button = window.Get<Button>(name);
        if (!button.IsEffectivelyEnabled) throw new Exception("Disabled button "+name);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    private static void Check(bool value,string name)
    {
        if (!value) throw new Exception(name);
        Console.WriteLine("ok: " + name);
    }
    private static async Task Until(Func<bool> test,string name,int millis = 30000)
    {
        var timer=System.Diagnostics.Stopwatch.StartNew();
        while (!test())
        {
            if (Desktop.Windows.FirstOrDefault(w=>w.GetType().Name=="MessageWindow") is { } message)
                throw new Exception("Error dialog: "+string.Join(" ",message.GetVisualDescendants().OfType<TextBox>().Select(t=>t.Text)));
            if (timer.ElapsedMilliseconds>millis)
                throw new TimeoutException(name+" "+Desktop.MainWindow?.FindControl<TextBlock>("Status")?.Text);
            await Task.Delay(60);
        }
        Console.WriteLine("ok: "+name);
    }
    private static async Task<T> Dialog<T>() where T:Window
    {
        await Until(()=>Desktop.Windows.OfType<T>().Any(),"opened "+typeof(T).Name);
        await Task.Delay(200);
        return Desktop.Windows.OfType<T>().First();
    }
    private static async Task Save(Window w,string name)
    {
        await Task.Delay(300);
        var size = PixelSize.FromSize(w.Bounds.Size,1);
        if (size.Width<=0 || size.Height<=0) throw new Exception("Empty viewport");
        using var bitmap = new RenderTargetBitmap(size,new Vector(96,96));
        bitmap.Render(w);
        bitmap.Save(Path.Combine(_output,name+".png"));
        Console.WriteLine($"render: {name} {size}");
    }

    [STAThread]
    public static int Main(string[] args)
    {
        Console.OutputEncoding=Encoding.UTF8;
        _output=Directory.CreateDirectory(args.FirstOrDefault()??"artifacts/ui").FullName;
        using var fixture = new Fixture();
        _fixture=fixture;
        _fixture.Create();
        Environment.SetEnvironmentVariable("COMPARE_REVISIONS_HOME",Path.Combine(_fixture.Base,"settings"));
        var builder=CompareRevisions.Program.BuildAvaloniaApp();
        builder.AfterSetup(_=>Dispatcher.UIThread.Post(PerformChecks));
        return builder.StartWithClassicDesktopLifetime([]);
    }

    private static async Task OpenRowMenu(Window main, DataGrid grid, object row)
    {
        grid.ScrollIntoView(row,null);
        await Task.Delay(80);
        var cell=grid.GetVisualDescendants().OfType<DataGridRow>().First(r=>ReferenceEquals(r.DataContext,row))
            .GetVisualDescendants().OfType<DataGridCell>().First();
        var point=cell.TranslatePoint(new Point(10,10),main)!.Value;
        using var mouse=new Pointer(Pointer.GetNextFreeId(),PointerType.Mouse,true);
        var down=new PointerPointProperties(RawInputModifiers.RightMouseButton,PointerUpdateKind.RightButtonPressed);
        var up=new PointerPointProperties(RawInputModifiers.None,PointerUpdateKind.RightButtonReleased);
        var now=(ulong)Environment.TickCount64;
        cell.RaiseEvent(new PointerPressedEventArgs(cell,mouse,main,point,now,down,KeyModifiers.None,1));
        cell.RaiseEvent(new PointerReleasedEventArgs(cell,mouse,main,point,now+10,up,KeyModifiers.None,MouseButton.Right));
        await Task.Delay(100);
        Check(grid.ContextMenu!.IsOpen,"opened log context menu on requested row");
    }

    private static async Task CheckEndpoints(Window main, DataGrid log, List<LogRow> rows)
    {
        var a=main.Get<TextBox>("RevisionA");
        var b=main.Get<TextBox>("RevisionB");
        async Task SetFromLog(LogRow row, string side, bool rightClick=false)
        {
            var menu=log.ContextMenu!;
            if (rightClick) await OpenRowMenu(main,log,row);
            else
            {
                log.SelectedItem=row;
                await Task.Delay(60);
                menu.Open(log);
                await Task.Delay(80);
            }
            var item=menu.Items.OfType<MenuItem>().Single(i=>i.Header?.ToString()=="设为版本 "+side);
            item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            menu.Close();
            await Task.Delay(60);
            Console.WriteLine($"Set {side} to r{row.Revision}: A={a.Text}, B={b.Text}");
        }
        await SetFromLog(rows[3],"A");
        Check(a.Text=="2" && b.Text=="5","setting A preserves B");
        await SetFromLog(rows[0],"B");
        Check(a.Text=="2" && b.Text=="5","setting B to r5 preserves the previously chosen A=r2");
        await SetFromLog(rows[1],"B",true);
        Check(a.Text=="2" && b.Text=="4" && rows[3].Side=="A" && rows[1].Side=="B","right-click B changes only B and its marker");
        await Save(main,"15-independent");
        await SetFromLog(rows[2],"A",true);
        Check(a.Text=="3" && b.Text=="4","right-click A changes only A");
        a.Text="r0002";
        await SetFromLog(rows[2],"B",true);
        Check(a.Text=="r0002" && b.Text=="3","setting B preserves exact typed A");
        b.Text="";
        await SetFromLog(rows[4],"A",true);
        Check(a.Text=="1" && string.IsNullOrEmpty(b.Text),"setting A leaves a blank B untouched");
        await SetFromLog(rows[4],"B");
        Check(a.Text=="1" && b.Text=="1" && rows[4].Side=="A/B" && !main.Get<Button>("CompareButton").IsEnabled,
            "same revision marks both sides without shifting either");
        b.Text="5";
        await Task.Delay(100);
        Check(a.Text=="1" && b.Text=="5" && main.Get<Button>("CompareButton").IsEnabled,"manual B does not change A");
        log.SelectedItem=rows[2];
        await Task.Delay(80);
        Check(a.Text=="1" && b.Text=="5","browsing a single log row leaves both versions unchanged");
    }

    private static async Task CheckChangeOptions(Window main)
    {
        var grid=main.Get<DataGrid>("FileGrid");
        var language=main.Get<ComboBox>("LanguageBox");
        var status=main.Get<TextBlock>("Status");
        var export=main.Get<Button>("ExportButton");
        FileRow[] Rows()=>grid.ItemsSource!.Cast<FileRow>().ToArray();
        var initial=Rows();
        var modified=initial.Where(x=>x.Value.Kind==ResultKind.Modified).Select(x=>x.Path).ToArray();
        string[] names=["IgnoreAdded","IgnoreDeleted","IgnoreModified","IgnoreProperties"];
        async Task<OptionsWindow> OpenOptions()
        {
            main.Click("OptionsButton");
            return await Dialog<OptionsWindow>();
        }
        var options=await OpenOptions();
        Check(names.All(name=>options.Get<CheckBox>(name).IsChecked==false),"all change types are included by default");
        foreach (var name in names.Where(x=>x!="IgnoreModified")) options.Get<CheckBox>(name).IsChecked=true;
        Check(options.Get<CheckBox>("UseRules").IsChecked==false,"ignoring types keeps the chosen comparison mode");
        await Save(options,"19-type-options");
        options.Click("SaveOptions");
        await Until(()=>export.IsEnabled && Rows().Select(r=>r.Path).SequenceEqual(modified)
            && status.Text!.Contains($"{initial.Length-modified.Length} 项已忽略"),"apply filters and compare only modified files");
        Check(main.Get<TextBlock>("OptionsLabel").Text=="规则与忽略 · 3" &&
            LocalSettings.Load().Profiles.Values.Single().Ignore==new IgnoreOptions(IgnoreAdded:true,IgnoreDeleted:true,IgnoreProperties:true),
            "change filters are counted and stored in the current repository profile");
        await Save(main,"20-modified-only");
        language.SelectedIndex=2;
        options=await OpenOptions();
        Check(options.Get<CheckBox>("IgnoreAdded").Content!.ToString()=="Added"
            && options.Get<CheckBox>("IgnoreDeleted").IsChecked==true && options.Get<CheckBox>("IgnoreModified").IsChecked==false,
            "reopening in English preserves checked types");
        options.Get<CheckBox>("IgnoreModified").IsChecked=true;
        options.Width=options.MinWidth;
        options.Height=options.MinHeight;
        await Save(options,"21-types-compact-en");
        var rulesToggle=options.Get<CheckBox>("UseRules");
        var instructions=options.Get<TextBox>("Expressions");
        var bottom=rulesToggle.TranslatePoint(new Point(0,rulesToggle.Bounds.Height),options)!.Value;
        Check(bottom.Y<options.Get<Button>("SaveOptions").TranslatePoint(default,options)!.Value.Y-12 &&
            instructions.Bounds.Height>=34 && instructions.TranslatePoint(new Point(0,instructions.Bounds.Height),options)!.Value.Y
            <=rulesToggle.TranslatePoint(default,options)!.Value.Y,"all rule controls fit at minimum height");
        options.Click("SaveOptions");
        await Until(()=>main.Get<Button>("CompareButton").IsEnabled && !export.IsEnabled && Rows().Length==0
            && status.Text!.Contains($"{initial.Length} ignored"),"ignore all categories and disable empty export");
        var ignored=main.Get<StackPanel>("Filters").Children.OfType<Button>()
            .Single(button=>button.GetVisualDescendants().OfType<TextBlock>().Any(t=>t.Text=="Ignored"));
        ignored.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Until(()=>Rows().Length==initial.Length && Rows().All(r=>r.Value.Kind==ResultKind.Ignored &&
            r.Detail.StartsWith("Change type · ")),"ignored tab includes every original path and reason");
        language.SelectedIndex=1;
        Check(Rows().Any(r=>r.Detail=="变更类型 · 修改"),"existing ignored reasons switch to Chinese");
        await Save(main,"22-ignored-types");
        options=await OpenOptions();
        options.Click("ResetOptions");
        Check(names.All(name=>options.Get<CheckBox>(name).IsChecked==false),"reset clears all change filters");
        options.Close();
        await Task.Delay(140);
        options=await OpenOptions();
        Check(names.All(name=>options.Get<CheckBox>(name).IsChecked==true),"cancel leaves applied filters in place");
        options.Click("ResetOptions");
        options.Click("SaveOptions");
        await Until(()=>export.IsEnabled && Rows().Length==initial.Length && status.Text!.Contains("0 项已忽略"),
            "reset and apply restores all categories");
    }

    private static async void PerformChecks()
    {
        try
        {
            await Until(()=>Desktop.MainWindow is { IsVisible:true },"started desktop");
            var main=Desktop.MainWindow!;
            main.Width=1240; main.Height=840;
            Check(main.Title=="CompareRevisions","ASCII-only native window title");
            var language=main.Get<ComboBox>("LanguageBox");
            language.SelectedIndex=1;
            await Save(main,"01-empty");
            var source=main.Get<TextBox>("SourceBox");
            source.Text=_fixture.Wc;
            main.Click("LoadButton");
            var log=main.Get<DataGrid>("LogGrid");
            var results=main.Get<DataGrid>("FileGrid");
            var status=main.Get<TextBlock>("Status");
            await Until(()=>log.ItemsSource?.Cast<object>().Count()==5 && main.Get<Button>("CompareButton").IsEnabled, "loaded five revisions");
            Check(main.Get<TextBox>("RevisionA").Text=="4" && main.Get<TextBox>("RevisionB").Text=="5","latest vs previous");
            var rows=log.ItemsSource!.Cast<LogRow>().ToList();
            await CheckEndpoints(main,log,rows);
            log.SelectedItems.Clear();
            log.SelectedItems.Add(rows[0]);
            log.SelectedItems.Add(rows[3]);
            Check(main.Get<TextBox>("RevisionA").Text=="2" && main.Get<TextBox>("RevisionB").Text=="5","select two revisions");
            main.Click("CompareButton");
            await Until(()=>status.Text?.Contains("比较完成")==true,"binary comparison");
            await Save(main,"02-binary");
            await CheckChangeOptions(main);
            main.Click("OptionsButton");
            var options=await Dialog<OptionsWindow>();
            options.Get<TextBox>("Folders").Text="Library";
            options.Get<TextBox>("Files").Text="Assets/Scripts/Local-*.cs";
            options.Get<TextBox>("Suffixes").Text=".meta";
            options.Get<CheckBox>("AllWhitespace").IsChecked=true;
            options.Get<CheckBox>("EmptyLines").IsChecked=true;
            options.Get<CheckBox>("IgnoreCase").IsChecked=true;
            options.Get<TextBox>("Expressions").Text=@"^build:\s*\d+$";
            await Save(options,"03-rules");
            options.Click("SaveOptions");
            await Until(()=>status.Text?.Contains("3 项已忽略")==true && main.Get<Button>("ExportButton").IsEnabled,"apply three ignores");
            Check(status.Text!.Contains("2 项相同"),"rule equal counts");
            await Save(main,"04-results");
            language.SelectedIndex=2;
            await Until(()=>status.Text?.Contains("Comparison complete")==true,"live English switch");
            Check(log.SelectedItems.Count==2 && main.Get<TextBox>("RevisionA").Text=="2" &&
                main.Get<TextBox>("RevisionB").Text=="5","language change preserves revisions");
            Check(results.ItemsSource!.Cast<FileRow>().Any(r=>r.Detail.Contains("Text · line")),"localized results");
            Check(main.Get<TextBox>("FileSearch").Watermark=="Search name or path","localization updates XAML labels");
            await Save(main,"10-english");
            foreach(var code in Strings.Languages.Order())
            {
                language.SelectedIndex=Array.IndexOf(MainWindow.LanguageCodes,code);
                await Task.Delay(45);
                Check(Strings.Language==code && main.Get<TextBox>("FileSearch").Watermark==Strings.T("SearchFiles")
                    && main.Get<TextBox>("RevisionA").Text=="2" && main.Get<TextBox>("RevisionB").Text=="5"
                    && main.Get<Button>("ExportButton").IsEnabled, "switch "+code);
                await Save(main,"locale-"+code);
            }
            language.SelectedIndex=2;
            main.Click("SettingsButton");
            var translations=await Dialog<SettingsWindow>();
            Strings.CreateTemplate(LocalSettings.LanguageDirectory);
            var editPath=Path.Combine(LocalSettings.LanguageDirectory,"en-US.json");
            File.WriteAllText(editPath,"{\"SearchFiles\":\"Custom label\"}");
            Strings.CreateTemplate(LocalSettings.LanguageDirectory);
            translations.Click("ReloadLanguages");
            Check(main.Get<TextBox>("FileSearch").Watermark=="Custom label","live translation reload");
            File.WriteAllText(editPath,"{\"SearchFiles\":\"{0}\"}");
            translations.Click("ReloadLanguages");
            Check(Strings.T("SearchFiles")=="Custom label" && translations.Get<TextBlock>("LanguageStatus").Text!.Contains("en-US.json"),"reject invalid placeholder");
            File.WriteAllText(editPath,"{");
            translations.Click("ReloadLanguages");
            Check(Strings.T("SearchFiles")=="Custom label","malformed JSON retains last valid translation");
            File.Delete(editPath);
            translations.Click("ReloadLanguages");
            translations.Click("CancelSettings");
            Check(main.Get<TextBox>("FileSearch").Watermark=="Search name or path","restore translation");
            Check(status.Text?.StartsWith("Comparison complete")==true,"localized summary remains active");
            await OpenRowMenu(main,log,rows[1]);
            log.ContextMenu!.Close();
            log.SelectedItem=rows[2];
            await Task.Delay(100);
            Check(main.Get<TextBox>("RevisionA").Text=="2" && main.Get<TextBox>("RevisionB").Text=="5"
                && main.Get<Button>("ExportButton").IsEnabled && results.ItemsSource!.Cast<FileRow>().Any(),
                "closing the log menu and browsing preserves comparison and export");
            results.ContextMenu!.Open(results);
            await Task.Delay(150);
            Check(results.ContextMenu.Items.OfType<MenuItem>().First().Header?.ToString()=="Compare side by side","context menu language");
            results.ContextMenu.Close();
            var selectedDeletion=results.ItemsSource!.Cast<FileRow>().First(r=>r.Value.Path==Fixture.Old);
            results.SelectedItem=selectedDeletion;
            main.Click("ExportButton");
            await Until(()=>status.Text?.Contains("Deleted items are skipped")==true,"deletion-only export refused in UI");
            results.SelectedItems.Clear();
            main.Click("ExportButton");
            var englishExport=await Dialog<ExportWindow>();
            Check(englishExport.Get<RadioButton>("All").Content!.ToString()=="All eligible (10)","deletions excluded from default count");
            await Save(englishExport,"11-export-en");
            englishExport.Close();
            await Task.Delay(200);
            main.Click("OptionsButton");
            var englishOptions=await Dialog<OptionsWindow>();
            await Save(englishOptions,"12-options-en");
            englishOptions.Close();
            await Task.Delay(150);
            language.SelectedIndex=1;
            await Until(()=>status.Text?.Contains("比较完成")==true,"switch back to Chinese");
            var search=main.Get<TextBox>("FileSearch");
            search.Text="Reward";
            await Until(()=>results.ItemsSource?.Cast<FileRow>().Count()==1,"result path search");
            var reward=results.ItemsSource!.Cast<FileRow>().Single();
            results.SelectedItem=reward;
            var menu=results.ContextMenu!.Items.OfType<MenuItem>().ToList();
            menu[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            var preview=await Dialog<PreviewWindow>();
            await Until(()=>preview.Get<ListBox>("Lines").ItemCount>10,"read preview");
            await Save(preview,"05-text");
            preview.Click("Next");
            Check(preview.Get<TextBlock>("DiffCount").Text!.StartsWith("2"),"next diff");
            preview.Click("HexView");
            await Until(()=>preview.Get<TextBlock>("Footnote").Text?.StartsWith("十六进制")==true,"hex view");
            await Save(preview,"06-hex");
            preview.Close();
            await Task.Delay(200);
            main.Click("ExportButton");
            var export=await Dialog<ExportWindow>();
            export.Get<ComboBox>("ContentMode").SelectedIndex=1;
            export.Get<TextBox>("Destination").Text=Directory.CreateDirectory(Path.Combine(_fixture.Base,"export")).FullName;
            Check(export.Get<RadioButton>("Selected").IsChecked==true,"export selection default");
            await Save(export,"07-export");
            export.Click("Confirm");
            await Until(()=>main.Get<Button>("OpenFolderButton").IsVisible,"exported selected files");
            Check(Directory.EnumerateFiles(Path.Combine(_fixture.Base,"export"),"RewardPanel.cs",SearchOption.AllDirectories).Count()==2,
                "exported original and revised files");
            search.Text="";
            main.Width=960; main.Height=620;
            await Save(main,"08-compact");
            main.Click("SwapButton");
            await Until(()=>!main.Get<Button>("ExportButton").IsEnabled,"swapping invalidates previous report");
            main.Get<RadioButton>("CrcMode").IsChecked=true;
            main.Click("CompareButton");
            await Until(()=>status.Text?.StartsWith("比较完成")==true && main.Get<Button>("ExportButton").IsEnabled,"CRC comparison");
            Check(results.ItemsSource!.Cast<FileRow>().Any(r=>r.Detail.Contains("CRC-32")),"CRC values are displayed");
            await Save(main,"09-crc");
            language.SelectedIndex=2;
            await Save(main,"13-compact-en");
            Check(main.Get<TextBox>("RevisionA").Text=="5" && main.Get<TextBox>("RevisionB").Text=="2","reversed revisions survive language switch");
            search.Text="café";
            await Until(()=>results.ItemsSource?.Cast<FileRow>().Count()==1,"multilingual filename search");
            results.SelectedItem=results.ItemsSource!.Cast<FileRow>().Single();
            menu[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            var multilingual=await Dialog<PreviewWindow>();
            await Until(()=>multilingual.Get<ListBox>("Lines").ItemCount>0,"multilingual file preview");
            await Save(multilingual,"14-multilingual");
            Check(multilingual.Title!.All(c=>c<128) && multilingual.Get<TextBlock>("FileName").Text==Fixture.Localized,"native title is ASCII, original filename is retained");
            multilingual.Close();
            await Task.Delay(150);
            menu.First(item=>item.Header?.ToString()=="Ignore selected paths").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            await Until(()=>status.Text?.Contains("4 ignored")==true,"right-click ignore and recalculate");
            Check(LocalSettings.Load().Language=="en-US","language preference stored");
            await CheckImages(main);
            await CheckHistory(main);
            await CheckSettings(main);
            Console.WriteLine("PASS: desktop UI workflow");
            Desktop.Shutdown(0);
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            try
            {
                foreach (var window in Desktop.Windows.ToList()) await Save(window,"failed-"+window.GetType().Name);
            }
            catch (Exception error) { Console.Error.WriteLine(error); }
            Desktop.Shutdown(1);
        }
    }
}
