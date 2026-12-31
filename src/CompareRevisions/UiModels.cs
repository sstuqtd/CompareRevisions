using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia.Media;
using CompareRevisions.Core;

namespace CompareRevisions;

public sealed class LogRow(LogEntry log) : INotifyPropertyChanged
{
    private string _side = "";
    public string Side
    {
        get => _side;
        set
        {
            if (value == _side) return;
            _side = value;
            PropertyChanged?.Invoke(this, new(null));
        }
    }
    public event PropertyChangedEventHandler? PropertyChanged;
    public long Revision => log.Revision;
    public string DisplayRevision => $"r{Revision}";
    public string Author => log.Author;
    public string Message => log.Message;
    public string Summary { get; } = string.Join("  ", log.Message.Split(['\n','\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    public string Date => log.Date?.ToString("yyyy-MM-dd  HH:mm:ss") ?? "—";
    public bool IsMarked => Side.Length > 0;
    public IBrush Marker => Side switch { "A" => Palette.ABlue, "B" => Palette.BTeal, _ => Palette.Gray };
    public bool Matches(string q) => DisplayRevision.Contains(q, StringComparison.OrdinalIgnoreCase) ||
        Author.Contains(q, StringComparison.OrdinalIgnoreCase) || Message.Contains(q, StringComparison.OrdinalIgnoreCase) || Date.Contains(q);
}

public static class Palette
{
    public static readonly IBrush ABlue = Brush.Parse("#2A5FD3");
    public static readonly IBrush BTeal = Brush.Parse("#087E71");
    public static readonly IBrush Green = Brush.Parse("#08775D");
    public static readonly IBrush Red = Brush.Parse("#BC3945");
    public static readonly IBrush Purple = Brush.Parse("#7851B5");
    public static readonly IBrush Gray = Brush.Parse("#63738B");
    public static readonly IBrush Amber = Brush.Parse("#A45214");
    public static readonly IBrush RedLight = Brush.Parse("#FFEBED");
    public static readonly IBrush BlueLight = Brush.Parse("#EAF1FF");
    public static readonly IBrush GreenLight = Brush.Parse("#DEF6ED");
    public static readonly IBrush PurpleLight = Brush.Parse("#F1EBFD");
    public static readonly IBrush GrayLight = Brush.Parse("#EFF3F8");
    public static readonly IBrush AmberLight = Brush.Parse("#FFF0D8");
}

public sealed class FileRow(ComparisonRow row)
{
    public ComparisonRow Value => row;
    public string Path => row.Path == "." ? T("CurrentDir") : row.Path;
    public Symbol Icon => row.Entry.IsDirectory ? Symbol.Folder : Symbol.File;
    public string Detail => row.Detail.Replace('\r',' ').Replace('\n',' ').Trim();
    public IBrush BadgeText => Color(row.Kind);
    public static IBrush Color(ResultKind kind) => kind switch
    {
        ResultKind.Added => Palette.Green,
        ResultKind.Deleted => Palette.Red,
        ResultKind.Modified => Palette.ABlue,
        ResultKind.Properties => Palette.Purple,
        ResultKind.Error => Palette.Amber,
        _ => Palette.Gray
    };
    public IBrush BadgeBackground => row.Kind switch
    {
        ResultKind.Added => Palette.GreenLight,
        ResultKind.Deleted => Palette.RedLight,
        ResultKind.Modified => Palette.BlueLight,
        ResultKind.Properties => Palette.PurpleLight,
        ResultKind.Error => Palette.AmberLight,
        _ => Palette.GrayLight
    };
}

internal sealed class LocalSettings
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true, Converters = { new JsonStringEnumConverter() }
    };
    internal static string LanguageDirectory => Path.Combine(Path.GetDirectoryName(FileName)!,"languages");
    private static string FileName => Path.Combine(
        Environment.GetEnvironmentVariable("COMPARE_REVISIONS_HOME") ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CompareRevisions"),
        "settings.json");
    public List<string> Recent { get; set; } = [];
    public string Language { get; set; } = "auto";
    public Dictionary<string,CompareOptions> Profiles { get; set; } = [];
    public string ExportParent { get; set; } = "";
    public bool KeepRecentOrder { get; set; }
    public double HistoryWidthOffset { get; set; }
    public double HistoryHeight { get; set; }
    public bool SwapAnimation { get; set; } = true;
    public bool SwapSound { get; set; } = true;
    public int SoundVolume { get; set; } = 35;

    public static LocalSettings Load()
    {
        try
        {
            if (File.Exists(FileName))
            {
                var settings = JsonSerializer.Deserialize<LocalSettings>(File.ReadAllText(FileName), Json);
                if (settings is { Recent: not null, Profiles: not null }) return settings;
            }
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { }
        return new();
    }

    public void Remember(string target)
    {
        if (KeepRecentOrder && Recent.Contains(target)) return;
        Recent.RemoveAll(s => s == target);
        Recent.Insert(0, target);
        if (Recent.Count > 12) Recent.RemoveRange(12, Recent.Count-12);
    }

    public string? Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FileName)!);
            string temp = FileName + "." + Guid.NewGuid().ToString("N");
            File.WriteAllText(temp, JsonSerializer.Serialize(this,Json));
            File.Move(temp,FileName,true);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return ex.Message; }
    }
}
