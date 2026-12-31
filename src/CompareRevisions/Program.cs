using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Fonts;

namespace CompareRevisions;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args) => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .WithInterFont()
        .With(new FontManagerOptions
        {
            FontFallbacks = (OperatingSystem.IsWindows()
                ? new[] { "Microsoft YaHei UI", "Yu Gothic UI", "Malgun Gothic", "Segoe UI Symbol" }
                : OperatingSystem.IsMacOS() ? ["PingFang SC", "Hiragino Sans", "Apple SD Gothic Neo"]
                : ["Noto Sans CJK SC", "Noto Sans CJK JP", "Noto Sans CJK KR", "DejaVu Sans"])
                .Select(name=>new FontFallback { FontFamily=name }).ToArray()
        })
        .LogToTrace();
}
