using System.Globalization;

namespace CompareRevisions.Core;

public enum ComparisonMode { Binary, Crc32, Rules }
public enum ChangeKind { Added, Deleted, Modified, Properties }
public enum ResultKind { Added, Deleted, Modified, Properties, Equal, Ignored, Error }

public sealed record IgnoreOptions(
    string Files = "", string Directories = "", string Extensions = "", bool CaseSensitive = false,
    bool IgnoreAdded = false, bool IgnoreDeleted = false, bool IgnoreModified = false, bool IgnoreProperties = false)
{
    public int Count => Patterns(Files).Count() + Patterns(Directories).Count() + Patterns(Extensions).Count()
        + (IgnoreAdded ? 1 : 0) + (IgnoreDeleted ? 1 : 0) + (IgnoreModified ? 1 : 0) + (IgnoreProperties ? 1 : 0);

    public static IEnumerable<string> Patterns(string? source) =>
        (source ?? "").Split(['\r','\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                      .Distinct(StringComparer.Ordinal);
}

public sealed record RuleOptions(
    bool IgnoreLineEndings = true,
    bool TrimTrailingSpace = true,
    bool IgnoreWhitespace = false,
    bool IgnoreEmptyLines = false,
    bool IgnoreCase = false,
    bool IgnoreEncoding = false,
    string ExcludeExpressions = "",
    int LegacyCodePage = 0);

public sealed record CompareOptions(ComparisonMode Mode, IgnoreOptions Ignore, RuleOptions Rules)
{
    public static CompareOptions Default => new(ComparisonMode.Binary, new(), new());
    public string ModeName => Mode switch
    {
        ComparisonMode.Crc32 => T("CrcName"),
        ComparisonMode.Rules => T("Rules"),
        _ => T("Binary")
    };
}

public sealed record Repository(string Url, long Head, bool IsDirectory, string Root)
{
    public string DisplayUrl => Uri.UnescapeDataString(Url);
    public string Target => Url + "@" + Head;
    public string Name => Uri.UnescapeDataString(Url.TrimEnd('/').Split('/')[^1]);
}

public sealed record LogEntry(long Revision, string Author, DateTimeOffset? Date, string Message);
public sealed record LogPage(List<LogEntry> Entries, long? NextRevision);

public sealed record RevisionSide(string Url, long Revision, bool IsDirectory, bool Exists = true)
{
    public string Target => Url + "@" + Revision;
    public string GetTarget(string relativePath)
    {
        if (!Exists) throw new InvalidOperationException(T("MissingPath"));
        if (!IsDirectory || relativePath == ".") return Target;
        RelativePaths.Check(relativePath);
        return Url.TrimEnd('/') + "/" + string.Join("/", relativePath.Split('/').Select(Uri.EscapeDataString)) + "@" + Revision;
    }
}

public sealed record RevisionPair(RevisionSide A, RevisionSide B)
{
    public string Title => $"r{A.Revision} → r{B.Revision}";
}

public sealed record PathChange(string Path, bool IsDirectory, ChangeKind Change, bool PropertyChanged = false)
{
    public string Name => Path[(Path.LastIndexOf('/') + 1)..];
    public string Folder => Path.LastIndexOf('/') is var i && i >= 0 ? Path[..i] : "";
    public bool HasA => Change != ChangeKind.Added;
    public bool HasB => Change != ChangeKind.Deleted;
}

public sealed record ComparisonRow(PathChange Entry, ResultKind Kind, LocalMessage Explanation,
    long? LengthA = null, long? LengthB = null, uint? CrcA = null, uint? CrcB = null,
    long? FirstDifference = null)
{
    public bool IsDifference => Kind is ResultKind.Added or ResultKind.Deleted or ResultKind.Modified or ResultKind.Properties;
    public string Detail => Explanation.ToString();
    public bool IsExportable => IsDifference && Kind != ResultKind.Deleted && Entry.HasB;
    public string Path => Entry.Path;
    public string Label => Kind switch
    {
        ResultKind.Added => T("Added"),
        ResultKind.Deleted => T("Deleted"),
        ResultKind.Modified => T("Modified"),
        ResultKind.Properties => T("Properties"),
        ResultKind.Equal => T("Equal"),
        ResultKind.Ignored => T("Ignored"),
        _ => T("Error")
    };
    public string SizeA => FormatSize(LengthA);
    public string SizeB => FormatSize(LengthB);
    public static string FormatSize(long? bytes) => bytes switch
    {
        null => "—",
        < 1024 => bytes.Value.ToString(CultureInfo.InvariantCulture) + " B",
        < 1024 * 1024 => $"{bytes / 1024d:0.#} KB",
        < 1024L * 1024 * 1024 => $"{bytes / 1048576d:0.#} MB",
        _ => $"{bytes / 1073741824d:0.##} GB"
    };
}

public sealed record ComparisonReport(Repository Repository, RevisionPair Pair, CompareOptions Options,
    IReadOnlyList<ComparisonRow> Rows)
{
    public int ErrorCount => Rows.Count(row => row.Kind == ResultKind.Error);
    public int DifferenceCount => Rows.Count(row => row.IsDifference);
    public int ExportableCount => Rows.Count(row => row.IsExportable);

    // Extend explicitly selected new folders to added descendants.
    // Filtered exports use their own visible list and never opt into this expansion.
    public ComparisonRow[] ExpandSelected(IEnumerable<ComparisonRow> selection)
    {
        var entries = selection.Where(x => x.IsExportable).ToHashSet();
        var folders = entries.Where(r => r.Entry.IsDirectory && r.Kind == ResultKind.Added)
            .Select(r => (r.Kind, r.Path)).ToHashSet();
        if (folders.Count == 0) return entries.ToArray();
        return Rows.Where(r =>
        {
            if (entries.Contains(r)) return true;
            if (!r.IsExportable || r.Kind != ResultKind.Added) return false;
            for (int i = r.Path.IndexOf('/'); i >= 0; i = r.Path.IndexOf('/',i+1))
                if (folders.Contains((r.Kind, r.Path[..i]))) return true;
            return false;
        }).ToArray();
    }
}

public sealed record WorkProgress(int Completed, int Total, string Path);

public static class RelativePaths
{
    public static void Check(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Contains('\\') || path.Contains('\0') ||
            path.Split('/').Any(p => p is "." or ".." or ""))
            throw new InvalidDataException(T("InvalidPath",path));
    }
}
