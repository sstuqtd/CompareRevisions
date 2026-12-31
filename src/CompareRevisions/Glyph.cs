using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Media;

namespace CompareRevisions;

public enum Symbol
{
    Folder, Refresh, Search, Download, Settings, Compare, Swap, ArrowDown, ChevronDown, ChevronLeft, ChevronRight,
    File, Clock, Empty, Filter, Branch, Copy, Close, ArrowUp, History, Info, Check, More, Plus, Lock, External, Trash,
    Edit, Resize, Speaker
}

public sealed class Glyph : TemplatedControl
{
    private static readonly Dictionary<Symbol, Geometry> Cache = [];
    public static readonly StyledProperty<Symbol> KindProperty = AvaloniaProperty.Register<Glyph, Symbol>(nameof(Kind));
    public Symbol Kind { get => GetValue(KindProperty); set => SetValue(KindProperty, value); }
    static Glyph() => AffectsRender<Glyph>(KindProperty, ForegroundProperty);
    public Glyph()
    {
        Width = 17;
        Height = 17;
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        IsHitTestVisible = false;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (!Cache.TryGetValue(Kind, out var geometry))
        {
            string path = Kind switch
            {
                Symbol.Folder => "M2 7V5 Q2 3 4 3H9L12 6H20 Q22 6 22 8V18 Q22 20 20 20H4 Q2 20 2 18Z M2 9H22",
                Symbol.Refresh => "M20 10A8.3 8.3 0 0 0 5 7L3 10 M3 4V10H9 M4 14A8.3 8.3 0 0 0 19 17L21 14 M21 20V14H15",
                Symbol.Search => "M17 10.5A6.7 6.7 0 1 1 3.6 10.5A6.7 6.7 0 1 1 17 10.5 M15.6 15.5L21 21",
                Symbol.Download => "M12 3V15M6.5 10L12 15.5L17.5 10M3 15V19Q3 21 5 21H19Q21 21 21 19V15",
                Symbol.Settings => "M3 6H7M11 6H21M3 12H14M18 12H21M3 18H6M10 18H21 M11 6A2 2 0 1 1 7 6A2 2 0 1 1 11 6 M18 12A2 2 0 1 1 14 12A2 2 0 1 1 18 12 M10 18A2 2 0 1 1 6 18A2 2 0 1 1 10 18",
                Symbol.Compare => "M10 4H5Q3 4 3 6V18Q3 20 5 20H10 M14 4H19Q21 4 21 6V18Q21 20 19 20H14 M12 2V22 M6 12H9 M15 12H18",
                Symbol.Swap => "M3 8H21L16 3 M21 16H3L8 21",
                Symbol.ArrowDown => "M12 4V20M5 13L12 20L19 13",
                Symbol.ArrowUp => "M12 20V4M5 11L12 4L19 11",
                Symbol.ChevronDown => "M6 9L12 15L18 9",
                Symbol.ChevronLeft => "M15 6L9 12L15 18",
                Symbol.ChevronRight => "M9 6L15 12L9 18",
                Symbol.File => "M14 2H6Q4 2 4 4V20Q4 22 6 22H18Q20 22 20 20V8Z M14 2V8H20 M8 12H16 M8 16H14",
                Symbol.Clock => "M21 12A9 9 0 1 1 3 12A9 9 0 1 1 21 12 M12 7V12L15.5 14",
                Symbol.Filter => "M3 5H21L14 13V19L10 21V13Z",
                Symbol.Branch => "M6 3V15M9 18A3 3 0 1 1 3 18A3 3 0 1 1 9 18 M21 6A3 3 0 1 1 15 6A3 3 0 1 1 21 6M18 9Q18 16 9 17",
                Symbol.Copy => "M9 9H21V21H9Z M5 15H3V3H15V5",
                Symbol.Edit => "M4 16L16.5 3.5Q18 2 19.5 3.5L21 5Q22 6 20.5 7.5L8 20L3 21Z M14.5 5.5L18.5 9.5",
                Symbol.Resize => "M5 20L20 5 M12 20L20 12 M19 20L20 19",
                Symbol.Speaker => "M3 9H7L13 4V20L7 15H3Z M16 9Q19 12 16 15 M19 6Q25 12 19 18",
                Symbol.Close => "M6 6L18 18 M6 18L18 6",
                Symbol.History => "M3 5V10H8M3 10A9 9 0 1 1 4 17M12 7V12L16 14.5",
                Symbol.Info => "M21 12A9 9 0 1 1 3 12A9 9 0 1 1 21 12 M12 11V16 M12 7.5V8",
                Symbol.Check => "M4 12L9 17L20 6",
                Symbol.Plus => "M4 12H20 M12 4V20",
                Symbol.Lock => "M5 10H19V21H5Z M8 10V7A4 4 0 0 1 16 7V10M12 14V17",
                Symbol.External => "M10 5H4V20H19V14M12 12L21 3M14 3H21V10",
                Symbol.Trash => "M3 6H21M9 6V3H15V6M5 6L6 21H18L19 6 M10 10V17 M14 10V17",
                Symbol.More => "M5 12H5.1 M12 12H12.1 M19 12H19.1",
                _ => "M3 5H21V19H3Z M3 13H8L10 15H14L16 13H21"
            };
            Cache[Kind] = geometry = StreamGeometry.Parse(path);
        }
        using (context.PushTransform(Matrix.CreateScale(Bounds.Width / 24, Bounds.Height / 24)))
        {
            context.DrawGeometry(null, new Pen(Foreground, Kind == Symbol.More ? 3 : 1.8, lineCap: PenLineCap.Round,
                lineJoin: PenLineJoin.Round), geometry);
        }
    }
}
