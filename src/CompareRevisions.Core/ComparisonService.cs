using System.Diagnostics;
using System.Text.RegularExpressions;

namespace CompareRevisions.Core;

public sealed class ComparisonService(SvnClient client, RevisionCache cache)
{
    public async Task<ComparisonReport> CompareAsync(Repository repository, long a, long b,
        CompareOptions options, IProgress<WorkProgress>? progress = null, CancellationToken token = default)
    {
        var matcher = new IgnoreMatcher(options.Ignore);
        var comparer = new ContentComparer(options);
        var pair = await client.ResolvePairAsync(repository, a, b, token).ConfigureAwait(false);
        var changes = await client.ChangesAsync(pair, token).ConfigureAwait(false);
        changes.Sort((x, y) => StringComparer.Ordinal.Compare(x.Path, y.Path));
        var rows = new ComparisonRow[changes.Count];
        progress?.Report(new(0, changes.Count, ""));
        var throttle = Stopwatch.StartNew();
        int count = 0;
        await Parallel.ForEachAsync(Enumerable.Range(0, changes.Count),
            new ParallelOptions { MaxDegreeOfParallelism = 3, CancellationToken = token },
            async (i, ct) =>
            {
                var change = changes[i];
                try
                {
                    var ignored = matcher.Match(change);
                    rows[i] = ignored != null ? new(change, ResultKind.Ignored, ignored)
                        : change.Change switch
                        {
                            ChangeKind.Added => new(change, ResultKind.Added, Msg("OnlyRevision",b)),
                            ChangeKind.Deleted => new(change, ResultKind.Deleted, Msg("OnlyRevision",a)),
                            ChangeKind.Properties => new(change, ResultKind.Properties, Msg("PropOnly")),
                            _ => await CompareContentAsync(pair, change, comparer, ct).ConfigureAwait(false)
                        };
                    // Text normalization may leave only an SVN property change.
                    if (change.Change == ChangeKind.Modified && rows[i].Kind == ResultKind.Properties
                        && matcher.MatchChange(ChangeKind.Properties) is { } propertyFilter)
                        rows[i] = new(change, ResultKind.Ignored, propertyFilter);
                }
                catch (Exception ex) when (ex is SvnException or IOException or UnauthorizedAccessException
                                            or RegexMatchTimeoutException)
                {
                    ct.ThrowIfCancellationRequested();
                    rows[i] = new(change, ResultKind.Error, ex is RegexMatchTimeoutException
                        ? Msg("RegexTimeout") : ex.Message);
                }
                lock (throttle)
                {
                    count++;
                    if (throttle.ElapsedMilliseconds >= 90 || count == changes.Count)
                    {
                        progress?.Report(new(count, changes.Count, change.Path));
                        throttle.Restart();
                    }
                }
            }).ConfigureAwait(false);
        return new(repository, pair, options, rows);
    }

    private async Task<ComparisonRow> CompareContentAsync(RevisionPair pair, PathChange change,
        ContentComparer comparer, CancellationToken token)
    {
        using var oldFile = await cache.AcquireAsync(pair.A, change.Path, token).ConfigureAwait(false);
        using var newFile = await cache.AcquireAsync(pair.B, change.Path, token).ConfigureAwait(false);
        return comparer.Compare(change, oldFile.Path, newFile.Path, token);
    }
}
