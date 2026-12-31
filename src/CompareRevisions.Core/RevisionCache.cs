namespace CompareRevisions.Core;

/// <summary>Session-only cache. Open leases pin their content, even when the size budget is exceeded.</summary>
public sealed class RevisionCache : IDisposable
{
    private readonly SvnClient _client;
    private readonly long _limit;
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("CompareRevisions-");
    private readonly Dictionary<string, Item> _entries = new(StringComparer.Ordinal);
    private readonly object _gate = new();
    private long _bytes, _clock;
    private bool _disposed;

    private sealed class Item(string file, long size)
    {
        public readonly string File = file;
        public readonly long Size = size;
        public int Uses;
        public long LastUse;
    }

    public sealed class Lease(string path, Action release) : IDisposable
    {
        private Action? _release = release;
        public string Path { get; } = path;
        public void Dispose() => Interlocked.Exchange(ref _release, null)?.Invoke();
    }

    public RevisionCache(SvnClient client, long limit = 512L * 1024 * 1024)
    {
        _client = client;
        _limit = limit;
    }

    public async Task<Lease> AcquireAsync(RevisionSide side, string path, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        string key = side.GetTarget(path);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_entries.TryGetValue(key, out var cached)) return Pin(cached);
        }
        string file = Path.Combine(_directory.FullName, Guid.NewGuid().ToString("N"));
        bool retained = false;
        try
        {
            await using (var output = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true))
                await _client.ReadFileAsync(side, path, output, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                if (_entries.TryGetValue(key, out var duplicate)) return Pin(duplicate);
                var item = new Item(file, new FileInfo(file).Length);
                _entries.Add(key, item);
                _bytes += item.Size;
                retained = true;
                var pin = Pin(item);
                Evict();
                return pin;
            }
        }
        finally { if (!retained) TryDelete(file); }
    }

    private Lease Pin(Item item)
    {
        item.Uses++;
        item.LastUse = ++_clock;
        return new(item.File, () =>
        {
            lock (_gate)
            {
                item.Uses--;
                Evict();
            }
        });
    }

    private void Evict()
    {
        while (_bytes > _limit || _entries.Count > 3000 || _disposed)
        {
            var victim = _entries.Where(e => e.Value.Uses == 0).OrderBy(e => e.Value.LastUse).FirstOrDefault();
            if (victim.Value == null) break;
            _entries.Remove(victim.Key);
            _bytes -= victim.Value.Size;
            TryDelete(victim.Value.File);
        }
        if (_disposed && _entries.Count == 0)
        {
            try { _directory.Delete(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
    private static void TryDelete(string file)
    {
        try { File.Delete(file); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            Evict();
        }
    }
}
