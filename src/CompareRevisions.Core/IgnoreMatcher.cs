using System.Text;
using System.Text.RegularExpressions;

namespace CompareRevisions.Core;

public sealed class IgnoreMatcher
{
    private sealed record Pattern(Regex Regex, string Original, bool Path);
    private readonly Pattern[] _files, _directories, _extensions;
    private readonly IgnoreOptions _options;

    public IgnoreMatcher(IgnoreOptions options)
    {
        _options = options;
        var flags = RegexOptions.NonBacktracking | RegexOptions.CultureInvariant;
        if (!options.CaseSensitive) flags |= RegexOptions.IgnoreCase;
        Pattern Compile(string pattern, bool extension = false)
        {
            string glob = pattern.Replace('\\','/').TrimEnd('/');
            bool path = glob.Contains('/');
            glob = glob.StartsWith("./", StringComparison.Ordinal) ? glob[2..] : glob.TrimStart('/');
            if (extension)
            {
                if (path) throw new ArgumentException(T("NoFolderSuffix"));
                if (!glob.StartsWith('*')) glob = "*." + glob.TrimStart('.');
            }
            if (glob.Length == 0 || glob.Length > 1024)
                throw new ArgumentException(T("CheckPattern",pattern));
            var regex = new StringBuilder(@"\A");
            for (int i = 0; i < glob.Length; i++)
            {
                if (glob[i] == '*' && i + 1 < glob.Length && glob[i + 1] == '*')
                {
                    i++;
                    if (i + 1 < glob.Length && glob[i + 1] == '/')
                    {
                        i++;
                        regex.Append("(?:.*/)?");
                    }
                    else regex.Append(".*");
                }
                else if (glob[i] == '*') regex.Append("[^/]*");
                else if (glob[i] == '?') regex.Append("[^/]");
                else regex.Append(Regex.Escape(glob[i].ToString()));
            }
            return new(new(regex.Append(@"\z").ToString(), flags), pattern, path);
        }

        _files = IgnoreOptions.Patterns(options.Files).Select(x => Compile(x)).ToArray();
        _directories = IgnoreOptions.Patterns(options.Directories).Select(x => Compile(x)).ToArray();
        _extensions = IgnoreOptions.Patterns(options.Extensions).Select(x => Compile(x, true)).ToArray();
    }

    internal LocalMessage? MatchChange(ChangeKind change) => change switch
    {
        ChangeKind.Added when _options.IgnoreAdded => Msg("FilterChange", Msg("Added")),
        ChangeKind.Deleted when _options.IgnoreDeleted => Msg("FilterChange", Msg("Deleted")),
        ChangeKind.Modified when _options.IgnoreModified => Msg("FilterChange", Msg("Modified")),
        ChangeKind.Properties when _options.IgnoreProperties => Msg("FilterChange", Msg("PropertyOnly")),
        _ => null
    };

    public LocalMessage? Match(PathChange item)
    {
        if (MatchChange(item.Change) is { } excluded) return excluded;
        if (item.Path == ".") return null;
        if (_directories.Length != 0)
        {
            string path = item.IsDirectory ? item.Path : item.Folder;
            while (path.Length > 0)
            {
                int slash = path.LastIndexOf('/');
                string name = path[(slash + 1)..];
                foreach (var p in _directories)
                    if (p.Regex.IsMatch(p.Path ? path : name)) return Msg("FilterDir",p.Original);
                if (slash == -1) break;
                path = path[..slash];
            }
        }
        if (item.IsDirectory) return null;
        string file = item.Name;
        foreach (var p in _files)
            if (p.Regex.IsMatch(p.Path ? item.Path : file)) return Msg("FilterFile",p.Original);
        foreach (var p in _extensions)
            if (p.Regex.IsMatch(file)) return Msg("FilterExt",p.Original);
        return null;
    }
}
