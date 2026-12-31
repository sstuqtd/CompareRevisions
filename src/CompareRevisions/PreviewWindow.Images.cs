using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace CompareRevisions;

public partial class PreviewWindow
{
    private ImagePreview? _images;
    private bool _fit = true;
    private double _scale = 1;
    private Vector _pan;
    private Point? _dragStart;
    private Vector _dragOrigin;
    private const double ZoomStep = 1.25;
    private static readonly Cursor PanCursor = new(StandardCursorType.SizeAll);

    private void InitializeImages()
    {
        if (_row == null || _row.Entry.IsDirectory || !ImagePreview.Supports(_row.Path)) return;
        AutoView.Content = T("ImageView");
        foreach (var pane in new[] { PaneA, PaneB })
        {
            pane.SizeChanged += (_,_) => PositionImages();
            pane.PointerWheelChanged += (_,e) =>
            {
                if (e.Delta.Y == 0) return;
                ZoomAt(_scale * Math.Pow(ZoomStep, e.Delta.Y), e.GetPosition(pane) - new Rect(pane.Bounds.Size).Center);
                e.Handled = true;
            };
            pane.PointerPressed += (_,e) =>
            {
                if (!e.GetCurrentPoint(pane).Properties.IsLeftButtonPressed) return;
                _dragStart = e.GetPosition(pane);
                _dragOrigin = _pan;
                e.Pointer.Capture(pane);
                e.Handled = true;
            };
            pane.PointerMoved += (_,e) =>
            {
                if (_dragStart is not { } start || e.Pointer.Captured != pane) return;
                _pan = _dragOrigin + (e.GetPosition(pane) - start);
                PositionImages();
            };
            pane.PointerReleased += (_,e) =>
            {
                if (e.Pointer.Captured == pane) e.Pointer.Capture(null);
            };
            pane.PointerCaptureLost += (_,_) => _dragStart = null;
        }
    }

    private void ShowImages(ImagePreview images)
    {
        ImageA.Source = images.A.Bitmap;
        ImageB.Source = images.B.Bitmap;
        FrameA.IsVisible = images.A.Bitmap != null;
        FrameB.IsVisible = images.B.Bitmap != null;
        FrameA.RenderTransform = new MatrixTransform(images.A.Orientation);
        FrameB.RenderTransform = new MatrixTransform(images.B.Orientation);
        InfoA.Text = images.A.Info;
        InfoB.Text = images.B.Info;
        ImageNoteA.Text = images.A.Message;
        ImageNoteB.Text = images.B.Message;
        Footnote.Text = T("ImageTip");
        Empty.IsVisible = false;
        ImagePanes.IsVisible = true;
        ZoomButtons.IsVisible = FrameA.IsVisible || FrameB.IsVisible;
        PositionImages();
    }

    private void ReleaseImages()
    {
        ImageA.Source = ImageB.Source = null;
        _images?.Dispose();
        _images = null;
    }

    private void ZoomClick(object? sender, RoutedEventArgs e)
    {
        if (sender == ZoomFit || sender == ZoomActual)
        {
            _fit = sender == ZoomFit;
            _pan = default;
            _scale = 1 / RenderScaling;
            PositionImages();
        }
        else ZoomAt(_scale * (sender == ZoomIn ? ZoomStep : 1 / ZoomStep), default);
    }

    private void ZoomAt(double requested, Vector anchor)
    {
        double next = Math.Clamp(requested, Math.Min(_scale, 0.01 / RenderScaling), 32 / RenderScaling);
        // Keep the pixel under the cursor still as both images change scale.
        _pan = anchor - (anchor - _pan) * (next / _scale);
        _scale = next;
        _fit = false;
        PositionImages();
    }

    private void PositionImages()
    {
        if (_images == null || !ImagePanes.IsVisible || !ZoomButtons.IsVisible) return;
        double w = Math.Min(PaneA.Bounds.Width,PaneB.Bounds.Width), h = PaneA.Bounds.Height;
        if (w <= 32 || h <= 32) return;
        int width = Math.Max(_images.A.Width, _images.B.Width);
        int height = Math.Max(_images.A.Height, _images.B.Height);
        if (_fit) _scale = Math.Min(8 / RenderScaling, Math.Min((w - 32) / width, (h - 32) / height));
        double dx = Math.Max(0, (width * _scale - w) / 2);
        double dy = Math.Max(0, (height * _scale - h) / 2);
        _pan = new Vector(Math.Clamp(_pan.X, -dx, dx), Math.Clamp(_pan.Y, -dy, dy));
        PaneA.Cursor = PaneB.Cursor = dx > 0 || dy > 0 ? PanCursor : Cursor.Default;
        double zoom = _scale * RenderScaling;
        ZoomLabel.Text = zoom < 0.1 ? $"{zoom*100:0.0}%" : $"{zoom*100:0}%";
        ZoomFit.Classes.Set("current", _fit);
        ZoomActual.Classes.Set("current", !_fit && Math.Abs(zoom-1) < 0.0001);
        ZoomOut.IsEnabled = zoom > 0.01;
        ZoomIn.IsEnabled = zoom < 32;
        void Place(Canvas pane, Border frame, Image view, ImageSnapshot snapshot)
        {
            if (snapshot.Bitmap is not { } bitmap) return;
            frame.Width = bitmap.PixelSize.Width * _scale;
            frame.Height = bitmap.PixelSize.Height * _scale;
            double Snap(double n) => Math.Round(n * RenderScaling) / RenderScaling;
            Canvas.SetLeft(frame, Snap((pane.Bounds.Width - frame.Width) / 2 + _pan.X));
            Canvas.SetTop(frame, Snap((pane.Bounds.Height - frame.Height) / 2 + _pan.Y));
            RenderOptions.SetBitmapInterpolationMode(view, zoom >= 2 ? BitmapInterpolationMode.None : BitmapInterpolationMode.HighQuality);
        }
        Place(PaneA,FrameA,ImageA,_images.A);
        Place(PaneB,FrameB,ImageB,_images.B);
    }
}
