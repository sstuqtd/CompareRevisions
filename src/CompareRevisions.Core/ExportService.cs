using System.Diagnostics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CompareRevisions.Core;

public enum ExportMode { NewerSide, Both, OlderSide, ManifestOnly }
public sealed record ExportResult(string Folder, int Items, int Files, long Bytes);
public sealed class ExportService(RevisionCache cache)
{
    private static readonly JsonSerializerOptions JsonSettings = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<ExportResult> ExportAsync(ComparisonReport report, IReadOnlyCollection<ComparisonRow> selection,
        string parent, ExportMode mode, IProgress<WorkProgress>? progress = null, CancellationToken token = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parent);
        if (!Directory.Exists(parent)) throw new DirectoryNotFoundException(T("MissingDir"));
        var selected = selection.ToHashSet();
        // Deletions are useful in the comparison view only. Exclude them before
        // creating a staging directory or generating either manifest, even for A.
        var rows = report.Rows.Where(r => r.IsExportable && selected.Contains(r)).ToList();
        if (rows.Count == 0) throw new ArgumentException(T("NoExport"));
        token.ThrowIfCancellationRequested();
        string baseDir = Path.GetFullPath(parent);
        string temp = Path.Combine(baseDir, ".CompareRevisions-" + Guid.NewGuid().ToString("N") + ".partial");
        string bundle = $"Compare_r{report.Pair.A.Revision}_r{report.Pair.B.Revision}_{DateTime.Now:yyyyMMdd_HHmmss}";
        Directory.CreateDirectory(temp);
        bool published = false;
        int files = 0, done = 0;
        long bytes = 0;
        var timer = Stopwatch.StartNew();
        var csv = new StringBuilder(T("CsvHeader")).Append("\r\n");
        var entries = new List<object>(rows.Count);
        bool exportA = mode is ExportMode.Both or ExportMode.OlderSide;
        bool exportB = mode is ExportMode.Both or ExportMode.NewerSide;
        string prefixA = "A_r" + report.Pair.A.Revision, prefixB = "B_r" + report.Pair.B.Revision;
        var directoryPaths = new Dictionary<string, string>(
            OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);

        async Task<string> CopySide(RevisionSide side, string prefix, PathChange entry)
        {
            string relative = entry.Path == "." && entry.IsDirectory ? prefix : $"{prefix}/{entry.Path}";
            string target = CheckedPath(temp, relative);
            string dir = entry.IsDirectory ? relative : relative[..relative.LastIndexOf('/')];
            // Refuse to silently merge case-only directory names on case-insensitive filesystems.
            while (dir.Length != 0)
            {
                string key = OperatingSystem.IsMacOS() ? dir.Normalize() : dir;
                if (directoryPaths.TryGetValue(key, out string? other))
                {
                    if (other != dir) throw new IOException(T("PathConflict",other,dir));
                    break;
                }
                directoryPaths.Add(key, dir);
                int index = dir.LastIndexOf('/');
                dir = index < 0 ? "" : dir[..index];
            }
            Directory.CreateDirectory(entry.IsDirectory ? target : Path.GetDirectoryName(target)!);
            if (!entry.IsDirectory)
            {
                using var source = await cache.AcquireAsync(side, entry.Path, token).ConfigureAwait(false);
                await using var input = new FileStream(source.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, true);
                await using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true);
                await input.CopyToAsync(output, token).ConfigureAwait(false);
                bytes += input.Length;
                files++;
            }
            return relative;
        }

        try
        {
            progress?.Report(new(0, rows.Count, ""));
            foreach (var row in rows)
            {
                token.ThrowIfCancellationRequested();
                string? pathA = null, pathB = null;
                try
                {
                    if (exportA && row.Entry.HasA)
                        pathA = await CopySide(report.Pair.A, prefixA, row.Entry).ConfigureAwait(false);
                    if (exportB && row.Entry.HasB)
                        pathB = await CopySide(report.Pair.B, prefixB, row.Entry).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is IOException or SvnException or UnauthorizedAccessException)
                {
                    throw new IOException(T("ExportFailed",row.Path)+"\n"+ex.Message, ex);
                }

                csv.AppendJoin(',', new string?[]
                {
                    row.Label, row.Entry.IsDirectory ? T("Directory") : T("File"), row.Path, row.Detail,
                    "r" + report.Pair.A.Revision, "r" + report.Pair.B.Revision,
                    row.LengthA?.ToString(), row.LengthB?.ToString(), row.CrcA?.ToString("X8"),
                    row.CrcB?.ToString("X8"), pathA, pathB
                }.Select(Quote)).Append("\r\n");
                entries.Add(new
                {
                    row.Path, row.Entry.IsDirectory, row.Kind, row.Entry.PropertyChanged, row.Detail,
                    row.LengthA, row.LengthB, Crc32A = row.CrcA?.ToString("X8"), Crc32B = row.CrcB?.ToString("X8"),
                    ExportA = pathA, ExportB = pathB
                });
                done++;
                if (timer.ElapsedMilliseconds >= 90 || done == rows.Count)
                {
                    progress?.Report(new(done, rows.Count, row.Path));
                    timer.Restart();
                }
            }

            await File.WriteAllTextAsync(Path.Combine(temp, "changes.csv"), csv.ToString(),
                new UTF8Encoding(true), token).ConfigureAwait(false);
            var manifest = new
            {
                CreatedAt = DateTimeOffset.Now, report.Pair, report.Options, Mode = mode, TotalExportable = report.ExportableCount,
                SkippedErrors = report.ErrorCount, Items = entries.Count, Files = files, Bytes = bytes, Entries = entries
            };
            await using (var json = new FileStream(Path.Combine(temp, "manifest.json"), FileMode.CreateNew, FileAccess.Write))
                await JsonSerializer.SerializeAsync(json, manifest, JsonSettings, token).ConfigureAwait(false);

            token.ThrowIfCancellationRequested();
            string destination = Path.Combine(baseDir, bundle);
            for (int i = 2; Path.Exists(destination); i++) destination = Path.Combine(baseDir, bundle + "_" + i);
            Directory.Move(temp, destination);
            published = true;
            return new(destination, done, files, bytes);
        }
        finally
        {
            // Only this operation's newly allocated staging folder is eligible for cleanup.
            if (!published && Directory.Exists(temp))
            {
                try { Directory.Delete(temp, true); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    throw new IOException(T("CleanupError",temp), ex);
                }
            }
        }
    }

    internal static string CheckedPath(string root, string relative)
    {
        RelativePaths.Check(relative);
        foreach (string part in relative.Split('/'))
        {
            if (part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                (OperatingSystem.IsWindows() && (part.EndsWith('.') || part.EndsWith(' ') || IsDevice(part))))
                throw new InvalidDataException(T("InvalidExportPath",relative));
        }
        string target = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
        if (!target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidDataException(T("OutsideRoot"));
        return target;
    }

    private static bool IsDevice(string segment)
    {
        string name = segment.Split('.')[0].Trim().ToUpperInvariant();
        return name is "CON" or "NUL" or "AUX" or "PRN" or "CONIN$" or "CONOUT$" ||
            (name.Length == 4 && (name.StartsWith("COM") || name.StartsWith("LPT")) && char.IsAsciiDigit(name[3]));
    }

    private static string Quote(string? value)
    {
        string text = value ?? "";
        // Prevent spreadsheet applications from interpreting repository file names as formulas.
        if (text.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@' ||
            text.FirstOrDefault() is '\t' or '\r' or '\n') text = "'" + text;
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
}
