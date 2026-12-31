using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace CompareRevisions.UiChecks;

internal static partial class Program
{
    private static void Press(Button button)
    {
        if(!button.IsEffectivelyEnabled) throw new Exception("Disabled "+button.Name);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static async Task CheckHistory(Window main)
    {
        main.Get<ComboBox>("LanguageBox").SelectedIndex=1;
        var panel=main.Get<RecentPathsPanel>("RecentPaths");
        var source=main.Get<TextBox>("SourceBox");
        var original=source.Text!;
        string? clipboard=null;
        panel.CopyPath=value=> {clipboard=value;return Task.CompletedTask;};
        void PressNamed(string name)=>Press(panel.FindControl<Button>(name)!);
        void RowAction(string path,int index)=>Press(panel.GetVisualDescendants().OfType<Button>()
            .Single(btn=>btn.DataContext is RecentPathRow row && row.Path==path && Grid.GetColumn(btn)==index));
        main.Click("RecentButton");
        await Until(()=>panel.IsVisible && panel.Bounds.Width>300,"opened recent path list");
        var initial=panel.Bounds.Width;
        Check(Math.Abs(initial-source.Bounds.Width)<2,"history starts at the address box width");
        var editor=panel.FindControl<TextBox>("PathEditor")!;
        PressNamed("NewPath");
        editor.Text="https://sample:fake@example.invalid/svn";
        PressNamed("SavePath");
        Check(editor.IsEffectivelyVisible && LocalSettings.Load().Recent.Count==1,"reject URLs with a password before saving");
        string path="https://example.invalid/svn/客户端资源/美术/Release_2026/项目目录/Assets/Images/Long_Path_"+
            new string('a',64)+"/末尾";
        editor.Text=path;
        PressNamed("SavePath");
        await Task.Delay(150);
        Check(LocalSettings.Load().Recent.SequenceEqual([path,original]),"add a long Unicode path without loading it");
        RowAction(path,3);
        Check(clipboard==path,"copy the full untrimmed path without writing to the desktop clipboard");
        RowAction(path,4);
        await Save(main,"24-history-edit");
        string updated=path.Replace("末尾","更新后的路径");
        editor.Text=updated;
        PressNamed("SavePath");
        await Task.Delay(160);
        RowAction(updated,2);
        await Task.Delay(140);
        var settings=LocalSettings.Load();
        Check(settings.KeepRecentOrder && settings.Recent.SequenceEqual([original,updated]),"editing and moving paths persists manual order");
        settings.Remember(updated);
        Check(settings.Recent[0]==original,"reopening a path preserves a manual order");
        await Save(main,"23-history");
        RowAction(updated,5);
        Check(!LocalSettings.Load().Recent.Contains(updated),"remove only the specified path");
        PressNamed("UndoPath");
        await Task.Delay(150);
        Check(LocalSettings.Load().Recent.Contains(updated) && Directory.Exists(original)
            && main.Get<Button>("ExportButton").IsEnabled && source.Text==original,"undo restores history without changing work or active comparison");
        main.Width=960;
        await Task.Delay(250);
        Check(panel.Bounds.Width<initial-100 && Math.Abs(panel.Bounds.Width-Math.Max(source.Bounds.Width,320))<2,
            "path list tracks a resized window");
        await Save(main,"25-history-compact");
        var grip=panel.FindControl<Border>("Grip")!;
        var start=grip.TranslatePoint(new Point(8,8),main)!.Value;
        using var mouse=new Pointer(Pointer.GetNextFreeId(),PointerType.Mouse,true);
        var time=(ulong)Environment.TickCount64;
        var props=new PointerPointProperties(RawInputModifiers.LeftMouseButton,PointerUpdateKind.LeftButtonPressed);
        var end=start+new Point(182,80);
        grip.RaiseEvent(new PointerPressedEventArgs(grip,mouse,main,start,time,props,KeyModifiers.None,1));
        grip.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent,grip,mouse,main,end,time+10,props,KeyModifiers.None));
        grip.RaiseEvent(new PointerReleasedEventArgs(grip,mouse,main,end,time+20,
            new PointerPointProperties(RawInputModifiers.None,PointerUpdateKind.LeftButtonReleased),KeyModifiers.None,MouseButton.Left));
        await Task.Delay(160);
        Check(panel.Bounds.Width>source.Bounds.Width+170 && LocalSettings.Load().HistoryHeight>150,"corner drag changes width and height");
        double adjusted=panel.Bounds.Width;
        main.Click("RecentButton");
        main.Click("RecentButton");
        await Task.Delay(180);
        Check(Math.Abs(adjusted-panel.Bounds.Width)<2,"manual size retained after reopening");
        PressNamed("AutoSizeButton");
        await Task.Delay(160);
        Check(LocalSettings.Load().HistoryWidthOffset==0 && Math.Abs(panel.Bounds.Width-Math.Max(320,source.Bounds.Width))<2,
            "automatic sizing can be restored");
        main.Click("RecentButton");
        main.Width=1240;
        await Task.Delay(120);
    }

    private static async Task CheckSettings(Window main)
    {
        var a=main.Get<TextBox>("RevisionA");
        var b=main.Get<TextBox>("RevisionB");
        var initial=(a.Text,b.Text);
        main.Click("SettingsButton");
        var settings=await Dialog<SettingsWindow>();
        Check(settings.Get<CheckBox>("KeepOrder").IsChecked==true && settings.Get<CheckBox>("AnimationToggle").IsChecked==true
            && settings.Get<CheckBox>("SoundToggle").IsChecked==true,"effect settings and pinned history order");
        await Save(settings,"26-settings");
        settings.Get<Slider>("Volume").Value=10;
        settings.Click("PreviewSwap");
        Check(settings.Get<Canvas>("DemoLayer").Children.Count==2,"swap preview started");
        await Task.Delay(380);
        Check(settings.Get<Canvas>("DemoLayer").Children.Count==0 && (a.Text,b.Text)==initial
            && main.Get<Button>("ExportButton").IsEnabled,"preview does not change revisions or clear current results");
        settings.Get<CheckBox>("SoundToggle").IsChecked=false;
        settings.Click("SaveSettings");
        await Task.Delay(150);
        Check(!LocalSettings.Load().SwapSound && LocalSettings.Load().SwapAnimation,"sound can be disabled separately");
        main.Click("SwapButton");
        var layer=main.Get<Canvas>("SwapLayer");
        Check(layer.Children.Count==2 && (a.Text,b.Text)==(initial.Item2,initial.Item1),"A/B updated immediately before visual animation");
        main.Click("SwapButton");
        await Task.Delay(420);
        Check((a.Text,b.Text)==initial && a.Opacity==1 && b.Opacity==1 && layer.Children.Count==0,
            "rapid swaps clear old animations and restore controls");
        main.Get<ComboBox>("LanguageBox").SelectedIndex=2;
        main.Click("SettingsButton");
        var en=await Dialog<SettingsWindow>();
        await Save(en,"27-settings-en");
        Check(en.Get<CheckBox>("AnimationToggle").Content!.ToString()=="Swap animation" &&
            en.Get<Slider>("Volume").IsEnabled==false,"localized settings retain disabled sound");
        en.Get<CheckBox>("AnimationToggle").IsChecked=false;
        en.Get<CheckBox>("KeepOrder").IsChecked=false;
        en.Click("SaveSettings");
        await Task.Delay(150);
        main.Click("SwapButton");
        Check(layer.Children.Count==0 && (a.Text,b.Text)==(initial.Item2,initial.Item1) && a.Opacity==1 && b.Opacity==1,
            "disabled effects exchange revisions immediately");
        var saved=LocalSettings.Load();
        Check(!saved.SwapAnimation && !saved.SwapSound && !saved.KeepRecentOrder && saved.SoundVolume==10,
            "effect settings persist across reload");
        main.Click("SettingsButton");
        var cancel=await Dialog<SettingsWindow>();
        cancel.Get<CheckBox>("SoundToggle").IsChecked=true;
        cancel.Click("CancelSettings");
        await Task.Delay(120);
        Check(!LocalSettings.Load().SwapSound,"cancel leaves preferences untouched");
        var original=SwapAudio.Clip(100);
        var quiet=SwapAudio.Clip(0);
        Check(original.Length==22124 && quiet.Skip(44).All(x=>x==0) && original.Skip(44).Any(x=>x!=0),
            "embedded 230 ms PCM cue with local volume control");
        if (Environment.GetEnvironmentVariable("COMPARE_TEST_AUDIO")=="1")
            Check(await SwapAudio.PlayAsync(5),"native audio output accepted swap cue");
    }
}
