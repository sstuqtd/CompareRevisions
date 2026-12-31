using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace CompareRevisions.Core;

public sealed class SvnException(string message) : Exception(message);

/// <summary>All repository access stays in this read-only CLI adapter.</summary>
public sealed class SvnClient
{
    private readonly string _svn;

    public SvnClient(string? executable = null)
    {
        _svn = executable ?? FindExecutable();
    }

    public static string FindExecutable()
    {
        var configured = Environment.GetEnvironmentVariable("COMPARE_REVISIONS_SVN");
        if (!string.IsNullOrWhiteSpace(configured)) return configured;

        var name = OperatingSystem.IsWindows() ? "svn.exe" : "svn";
        var common = OperatingSystem.IsWindows()
            ? new[] {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "TortoiseSVN", "bin"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "TortoiseSVN", "bin")
            }
            : ["/opt/homebrew/bin", "/usr/local/bin", "/opt/local/bin", "/usr/bin"];
        var path = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator);
        foreach (string dir in path.Concat(common))
        {
            string folder = dir.Trim('"');
            if (!Path.IsPathFullyQualified(folder)) continue;
            string fullPath = Path.Combine(folder, name);
            if (File.Exists(fullPath)) return fullPath;
        }
        return name;
    }

    // Do not run through a shell. XML output is UTF-8 even on legacy Windows consoles.
    private async Task RunAsync(string command, IEnumerable<string> args, Stream output,
        CancellationToken token, string? workingDirectory = null)
    {
        token.ThrowIfCancellationRequested();
        var start = new ProcessStartInfo
        {
            FileName = _svn, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            WorkingDirectory = workingDirectory ?? AppContext.BaseDirectory
        };
        start.ArgumentList.Add(command);
        start.ArgumentList.Add("--non-interactive");
        start.ArgumentList.Add("--no-auth-cache");
        foreach (string arg in args) start.ArgumentList.Add(arg);
        if (!OperatingSystem.IsWindows() && string.IsNullOrEmpty(start.Environment["LANG"]))
            start.Environment["LANG"] = OperatingSystem.IsMacOS() ? "en_US.UTF-8" : "C.UTF-8";

        using var process = new Process { StartInfo = start };
        try { process.Start(); }
        catch (Win32Exception e)
        {
            throw new SvnException(T("NoSvn")+"\n"+e.Message);
        }
        process.StandardInput.Close();
        static void Stop(Process p)
        {
            try { if (!p.HasExited) p.Kill(true); }
            catch (Exception e) when (e is InvalidOperationException or Win32Exception or NotSupportedException) { }
        }
        using var registration = token.Register(() => Stop(process));
        var errors = process.StandardError.ReadToEndAsync(token);
        try
        {
            await process.StandardOutput.BaseStream.CopyToAsync(output, token).ConfigureAwait(false);
            await process.WaitForExitAsync(token).ConfigureAwait(false);
            string message = (await errors.ConfigureAwait(false)).Trim();
            token.ThrowIfCancellationRequested();
            if (process.ExitCode != 0)
            {
                string hint = message.Contains("E170001") || message.Contains("E215004")
                    ? T("AuthRequired")+"\n" : "";
                throw new SvnException(hint + (message.Length > 0 ? message : T("SvnExit",command,process.ExitCode)));
            }
        }
        catch
        {
            Stop(process);
            token.ThrowIfCancellationRequested();
            throw;
        }
    }

    private async Task<XDocument> XmlAsync(string command, string[] args, CancellationToken token, string? directory = null)
    {
        using var buffer = new MemoryStream();
        await RunAsync(command, ["--xml", ..args], buffer, token, directory).ConfigureAwait(false);
        buffer.Position = 0;
        using var xml = XmlReader.Create(buffer, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, Async = true
        });
        return await XDocument.LoadAsync(xml, LoadOptions.None, token).ConfigureAwait(false);
    }

    public static string AsciiUrl(string target)
    {
        if (!Uri.TryCreate(target.Replace("#", "%23"), UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https" or "file" or "svn" or "svn+ssh") ||
            !target.Contains("://", StringComparison.Ordinal))
            throw new ArgumentException(T("InvalidSource"));
        if (uri.UserInfo.Contains(':') || !string.IsNullOrEmpty(uri.Query))
            throw new ArgumentException(T("InvalidUrl"));
        if (uri.Host.StartsWith('-')) throw new ArgumentException(T("BadHost"));
        return uri.AbsoluteUri;
    }

    private static Repository ParseInfo(XDocument doc)
    {
        var entry = doc.Root?.Element("entry") ?? throw new SvnException(T("NoInfo"));
        string url = entry.Element("url")?.Value ?? throw new SvnException(T("MissingUrl"));
        return new(url, (long)entry.Attribute("revision")!, (string?)entry.Attribute("kind") == "dir",
            entry.Element("repository")?.Element("root")?.Value ?? url);
    }

    public async Task<Repository> OpenAsync(string input, CancellationToken token = default)
    {
        string target = input.Trim().Trim('"');
        if (target.Length == 0) throw new ArgumentException(T("NeedSource"));
        string url;
        if (Directory.Exists(target) || File.Exists(target))
        {
            // Using "." avoids lossy ANSI conversion of command-line arguments in some Win32 SVN builds.
            bool isFile = File.Exists(target);
            string folder = isFile ? Path.GetDirectoryName(Path.GetFullPath(target))! : Path.GetFullPath(target);
            url = ParseInfo(await XmlAsync("info", ["--", "."], token, folder).ConfigureAwait(false)).Url;
            if (isFile) url = url.TrimEnd('/') + "/" + Uri.EscapeDataString(Path.GetFileName(target));
        }
        else url = AsciiUrl(target);
        var result = ParseInfo(await XmlAsync("info", ["--", url + "@HEAD"], token).ConfigureAwait(false));
        _ = AsciiUrl(result.Url);
        return result;
    }

    public async Task<LogPage> LogAsync(Repository repo, long? start = null, int count = 100, CancellationToken token = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, 10000);
        var doc = await XmlAsync("log", ["-r", $"{start ?? repo.Head}:0", "--limit", (count + 1).ToString(),
            "--", repo.Target], token).ConfigureAwait(false);
        var entries = doc.Descendants("logentry").Select(e => new LogEntry(
            (long)e.Attribute("revision")!, e.Element("author")?.Value ?? "—",
            DateTimeOffset.TryParse(e.Element("date")?.Value, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var date) ? date.ToLocalTime() : null,
            e.Element("msg")?.Value ?? "")).Where(x => x.Revision > 0).ToList();
        long? next = entries.Count > count ? entries[count].Revision : null;
        if (next != null) entries.RemoveAt(count);
        return new(entries, next);
    }

    private async Task<RevisionSide> ResolveAsync(Repository repo, long revision, CancellationToken token)
    {
        if (revision < 0 || revision > repo.Head)
            throw new ArgumentException(T("RevRange",repo.Head));
        if (revision == repo.Head || repo.Url == repo.Root)
            return new(repo.Url, revision, repo.IsDirectory);
        try
        {
            var info = ParseInfo(await XmlAsync("info", ["-r", revision.ToString(), "--", repo.Target], token)
                .ConfigureAwait(false));
            return new(info.Url, revision, info.IsDirectory);
        }
        catch (SvnException ex) when (ex.Message.Contains("E195012", StringComparison.Ordinal))
        {
            // The selected node did not exist yet. A path may also have been independently recreated.
            try
            {
                var info = ParseInfo(await XmlAsync("info", ["--", repo.Url + "@" + revision], token)
                    .ConfigureAwait(false));
                return new(info.Url, revision, info.IsDirectory);
            }
            catch (SvnException missing) when (missing.Message.Contains("W170000") ||
                                               missing.Message.Contains("E160013"))
            {
                return new(repo.Url, revision, repo.IsDirectory, false);
            }
        }
    }

    public async Task<RevisionPair> ResolvePairAsync(Repository repo, long a, long b, CancellationToken token)
    {
        if (a == b) throw new ArgumentException(T("SameRev"));
        var left = await ResolveAsync(repo, a, token).ConfigureAwait(false);
        var right = await ResolveAsync(repo, b, token).ConfigureAwait(false);
        if (!left.Exists && !right.Exists) throw new SvnException(T("NeitherExists"));
        return new(left, right);
    }

    public async Task<List<PathChange>> ChangesAsync(RevisionPair pair, CancellationToken token)
    {
        var (a, b) = pair;
        if (!a.Exists || !b.Exists)
        {
            var side = a.Exists ? a : b;
            var change = a.Exists ? ChangeKind.Deleted : ChangeKind.Added;
            if (!side.IsDirectory) return [new(Uri.UnescapeDataString(side.Url.Split('/')[^1]), false, change)];
            var listing = await XmlAsync("list", ["-R", "--", side.Target], token).ConfigureAwait(false);
            return listing.Descendants("entry").Select(e =>
                new PathChange(e.Element("name")!.Value, (string?)e.Attribute("kind") == "dir", change)).ToList();
        }
        if (a.IsDirectory != b.IsDirectory)
            throw new SvnException(T("TypeChanged"));
        var summary = await XmlAsync("diff", ["--summarize", "--old", a.Target, "--new", b.Target], token)
            .ConfigureAwait(false);
        var changes = new List<PathChange>();
        foreach (var element in summary.Descendants("path"))
        {
            token.ThrowIfCancellationRequested();
            bool directory = (string?)element.Attribute("kind") == "dir";
            bool properties = (string?)element.Attribute("props") == "modified";
            string item = (string?)element.Attribute("item") ?? "";
            var kind = item switch
            {
                "added" => ChangeKind.Added,
                "deleted" => ChangeKind.Deleted,
                "modified" when !directory => ChangeKind.Modified,
                "modified" or "none" or "normal" when properties => ChangeKind.Properties,
                _ => (ChangeKind?)null
            };
            if (kind == null) continue;
            string path = RelativeToPair(element.Value, pair);
            if (path != ".") RelativePaths.Check(path);
            changes.Add(new(path, directory, kind.Value, properties));
        }
        return changes;
    }

    private static string RelativeToPair(string full, RevisionPair pair)
    {
        if (!pair.A.IsDirectory) return Uri.UnescapeDataString(pair.B.Url.Split('/')[^1]);
        string decoded = Uri.UnescapeDataString(full).TrimEnd('/');
        foreach (var side in new[] { pair.A, pair.B })
        {
            string root = Uri.UnescapeDataString(side.Url).TrimEnd('/');
            if (decoded.Equals(root, StringComparison.Ordinal)) return ".";
            if (decoded.StartsWith(root + "/", StringComparison.Ordinal)) return decoded[(root.Length + 1)..];
        }
        throw new InvalidDataException(T("UnexpectedPath",full));
    }

    public Task ReadFileAsync(RevisionSide side, string path, Stream output, CancellationToken token) =>
        RunAsync("cat", ["--ignore-keywords", "--", side.GetTarget(path)], output, token);

    public async Task<string> PropertiesAsync(RevisionSide side, string path, CancellationToken token)
    {
        var doc = await XmlAsync("proplist", ["--verbose", "--", side.GetTarget(path)], token).ConfigureAwait(false);
        return string.Join("\n", doc.Descendants("property").OrderBy(e => (string?)e.Attribute("name"), StringComparer.Ordinal)
            .Select(e => $"{(string?)e.Attribute("name")} = {(e.Attribute("encoding") != null ? "[base64] " : "")}{e.Value}"));
    }
}
