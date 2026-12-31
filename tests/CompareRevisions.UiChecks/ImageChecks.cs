using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using SkiaSharp;

namespace CompareRevisions.UiChecks;

internal static partial class Program
{
    private const string Picture = "Assets/Images/奖励徽章.PNG";
    private const string NewPicture = "Assets/Images/new.webp";
    private const string OldPicture = "Assets/Images/old.jpg";
    private const string Broken = "Assets/Images/corrupt.png";

    private static byte[] CreateImageRevisions()
    {
        // Known opaque centre and transparent corners make both colour and alpha testable.
        static byte[] Badge(bool changed, SKEncodedImageFormat format)
        {
            using var bitmap=new SKBitmap(480,360);
            using var canvas=new SKCanvas(bitmap);
            using var paint=new SKPaint { IsAntialias=true };
            canvas.Clear(format==SKEncodedImageFormat.Jpeg ? SKColors.White : SKColors.Transparent);
            paint.Color=SKColor.Parse("#203960");
            canvas.DrawRoundRect(96,36,288,288,62,62,paint);
            paint.Color=SKColor.Parse(changed ? "#07937A" : "#356BDA");
            canvas.DrawRoundRect(96,28,288,288,62,62,paint);
            paint.Color=SKColors.White;
            canvas.DrawCircle(240,172,109,paint);
            paint.Color=SKColor.Parse(changed ? "#F29924" : "#356BDA");
            using var path=new SKPath();
            for (int i=0;i<10;i++)
            {
                double angle=Math.PI*(i/5.0-0.5);
                int r=i%2==0 ? 93 : 47;
                var p=new SKPoint(240+(float)Math.Cos(angle)*r,172+(float)Math.Sin(angle)*r);
                if (i==0) path.MoveTo(p); else path.LineTo(p);
            }
            path.Close();
            canvas.DrawPath(path,paint);
            if (changed)
            {
                paint.Color=SKColors.White;
                canvas.DrawCircle(362,63,39,paint);
                paint.Color=SKColor.Parse("#DC4145");
                canvas.DrawCircle(362,63,30,paint);
            }
            using var data=bitmap.Encode(format,95);
            return data.ToArray();
        }
        byte[] old=Badge(false,SKEncodedImageFormat.Png);
        _fixture.Write(Picture,old);
        _fixture.Write(OldPicture,Badge(false,SKEncodedImageFormat.Jpeg));
        _fixture.Write(Broken,old);
        _fixture.Commit("新增图片测试资源","qa");
        _fixture.Write(Picture,Badge(true,SKEncodedImageFormat.Png));
        _fixture.Svn("delete",OldPicture);
        _fixture.Write(NewPicture,Badge(true,SKEncodedImageFormat.Webp));
        _fixture.Write(Broken,new byte[] { 137,80,78,71,13,10,26,10 });
        _fixture.Commit("修改徽章，更新图片","qa");
        _fixture.Svn("update","-q");
        return old;
    }

    private static async Task DoubleClickRow(Window owner,DataGrid grid,object row)
    {
        grid.SelectedItem=row;
        grid.ScrollIntoView(row,null);
        await Task.Delay(100);
        var cell=grid.GetVisualDescendants().OfType<DataGridRow>().First(r=>ReferenceEquals(r.DataContext,row))
            .GetVisualDescendants().OfType<DataGridCell>().First();
        using var mouse=new Pointer(Pointer.GetNextFreeId(),PointerType.Mouse,true);
        var down=new PointerPointProperties(RawInputModifiers.LeftMouseButton,PointerUpdateKind.LeftButtonPressed);
        var pos=cell.TranslatePoint(new Point(10,10),owner)!.Value;
        var press=new PointerPressedEventArgs(cell,mouse,owner,pos,(ulong)Environment.TickCount64,down,KeyModifiers.None,2);
        cell.RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent,press));
    }

    private static void CheckImageNavigation(PreviewWindow win)
    {
        var frameA=win.Get<Border>("FrameA");
        var frameB=win.Get<Border>("FrameB");
        var pane=win.Get<Canvas>("PaneB");
        win.Click("ZoomActual");
        Check(win.Get<TextBlock>("ZoomLabel").Text=="100%" && Math.Abs(frameA.Width * win.RenderScaling-480)<0.01,
            "actual image pixels");
        win.Click("ZoomIn");
        var centre=pane.TranslatePoint(new Point(pane.Bounds.Width/2,pane.Bounds.Height/2),win)!.Value;
        using var mouse=new Pointer(Pointer.GetNextFreeId(),PointerType.Mouse,true);
        var now=(ulong)Environment.TickCount64;
        var wheel=new PointerWheelEventArgs(pane,mouse,win,centre,now,new PointerPointProperties(),KeyModifiers.None,new Vector(0,4));
        pane.RaiseEvent(wheel);
        Check(frameA.Width==frameB.Width && frameA.Width*win.RenderScaling>1400,"buttons and wheel zoom both images");
        double startA=Canvas.GetLeft(frameA),startB=Canvas.GetLeft(frameB);
        var down=new PointerPointProperties(RawInputModifiers.LeftMouseButton,PointerUpdateKind.LeftButtonPressed);
        var up=new PointerPointProperties(RawInputModifiers.None,PointerUpdateKind.LeftButtonReleased);
        var moved=centre+new Point(20,10);
        pane.RaiseEvent(new PointerPressedEventArgs(pane,mouse,win,centre,now+10,down,KeyModifiers.None,1));
        pane.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent,pane,mouse,win,moved,now+20,down,KeyModifiers.None));
        pane.RaiseEvent(new PointerReleasedEventArgs(pane,mouse,win,moved,now+30,up,KeyModifiers.None,MouseButton.Left));
        Check(Math.Abs(Canvas.GetLeft(frameA)-startA-20)<1 && Math.Abs(Canvas.GetLeft(frameB)-startB-20)<1,
            "dragging B pans A and B by the same distance");
        win.Click("ZoomFit");
        Check(frameA.Width<pane.Bounds.Width && frameB.Height<pane.Bounds.Height,"fit resets both panes");
    }

    private static async Task CheckImages(Window main)
    {
        byte[] original=await Task.Run(CreateImageRevisions);
        main.Get<ComboBox>("LanguageBox").SelectedIndex=1;
        main.Width=1240;
        main.Height=840;
        main.Click("LoadButton");
        var log=main.Get<DataGrid>("LogGrid");
        var files=main.Get<DataGrid>("FileGrid");
        await Until(()=>main.Get<TextBox>("RevisionB").Text=="7" && main.Get<Button>("CompareButton").IsEnabled,
            "loaded real PNG, WebP and JPEG revisions");
        main.Get<TextBox>("RevisionA").Text="2";
        await DoubleClickRow(main,log,log.ItemsSource!.Cast<LogRow>().First(r=>r.Revision==7));
        await Until(()=>main.Get<TextBox>("RevisionA").Text=="6" && files.ItemsSource!.Cast<FileRow>().Count()==4
            && main.Get<Button>("ExportButton").IsEnabled,"double-click compares the previous revision");
        async Task<PreviewWindow> Open(string file)
        {
            await DoubleClickRow(main,files,files.ItemsSource!.Cast<FileRow>().Single(f=>f.Value.Path==file));
            var w=await Dialog<PreviewWindow>();
            await Until(()=>w.Get<Grid>("ImagePanes").IsVisible && w.Get<Canvas>("PaneA").Bounds.Width>0,"image preview "+file);
            return w;
        }
        var win=await Open(Picture);
        static uint Pixel(Image image,int x,int y)
        {
            using var p=((WriteableBitmap)image.Source!).Lock();
            return unchecked((uint)Marshal.ReadInt32(p.Address, y*p.RowBytes + 4*x));
        }
        var a=win.Get<Image>("ImageA");
        var b=win.Get<Image>("ImageB");
        Check(Pixel(a,240,172)==0xFF356BDA && Pixel(b,240,172)==0xFFF29924 && Pixel(a,0,0)==0 && Pixel(b,0,0)==0,
            "decoded A and B match revision-specific pixels and transparency");
        Check(win.Get<TextBlock>("InfoA").Text!.Contains("480 × 360") && win.Get<TextBlock>("InfoB").Text!.Contains("PNG"),
            "both image dimensions and formats shown");
        await Save(win,"16-images");
        CheckImageNavigation(win);
        win.Click("HexView");
        await Until(()=>win.Get<ListBox>("Lines").ItemCount>0 && !win.Get<Grid>("ImagePanes").IsVisible,"image hex fallback");
        win.Click("PropertyView");
        await Until(()=>win.Get<StackPanel>("ViewButtons").IsEnabled && win.Get<TextBlock>("Footnote").Text=="属性视图","image SVN properties");
        win.Click("AutoView");
        await Until(()=>win.Get<Grid>("ImagePanes").IsVisible && !win.Get<ListBox>("Lines").IsVisible,"back to picture");
        win.Close();
        await Task.Delay(120);
        var added=await Open(NewPicture);
        Check(added.Get<Image>("ImageA").Source==null && added.Get<Image>("ImageB").Source!=null
            && added.Get<TextBlock>("ImageNoteA").Text!.Contains("没有") && added.Get<TextBlock>("InfoB").Text!.StartsWith("WebP"),
            "new WebP appears only in B");
        await Save(added,"17-added");
        added.Close();
        await Task.Delay(120);
        var broken=await Open(Broken);
        Check(broken.Get<Image>("ImageA").Source!=null && broken.Get<TextBlock>("ImageNoteB").Text!.Contains("无法解码"),
            "corrupt PNG leaves valid side visible");
        broken.Close();
        await Task.Delay(120);
        main.Get<ComboBox>("LanguageBox").SelectedIndex=2;
        var deleted=await Open(OldPicture);
        Check(deleted.Get<Image>("ImageA").Source!=null && deleted.Get<Image>("ImageB").Source==null
            && deleted.Get<TextBlock>("InfoA").Text!.StartsWith("JPEG")
            && deleted.Get<TextBlock>("ImageNoteB").Text!.Contains("No image"),"deleted JPEG appears only in A, in English");
        await Save(deleted,"18-deleted-en");
        deleted.Close();
        await Task.Delay(120);
        files.SelectedItems.Clear();
        main.Click("ExportButton");
        var export=await Dialog<ExportWindow>();
        string destination=Directory.CreateDirectory(Path.Combine(_fixture.Base,"image-export")).FullName;
        export.Get<ComboBox>("ContentMode").SelectedIndex=1;
        export.Get<RadioButton>("All").IsChecked=true;
        export.Get<TextBox>("Destination").Text=destination;
        export.Click("Confirm");
        await Until(()=>main.Get<Button>("OpenFolderButton").IsVisible,"exported both image revisions");
        var folder=Directory.GetDirectories(destination).Single();
        Check(File.ReadAllBytes(Path.Combine(folder,"A_r6",Picture)).SequenceEqual(original)
            && new[] { Picture, NewPicture, Broken }.All(file=>File.ReadAllBytes(Path.Combine(folder,"B_r7",file))
                .SequenceEqual(File.ReadAllBytes(Path.Combine(_fixture.Wc,file)))),
            "preview leaves exported PNG, WebP and undecodable image bytes intact");
        Check(!Directory.EnumerateFiles(folder,"old.jpg",SearchOption.AllDirectories).Any()
            && !File.ReadAllText(Path.Combine(folder,"changes.csv")).Contains(OldPicture)
            && !File.ReadAllText(Path.Combine(folder,"manifest.json")).Contains(OldPicture),
            "deleted JPEG excluded from both sides and manifests");
    }
}
