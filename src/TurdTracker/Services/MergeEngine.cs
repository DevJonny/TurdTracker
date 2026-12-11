using TurdTracker.Models;

namespace TurdTracker.Services;

public class MergeResult
{
    public List<DiaryEntry> MergedEntries { get; set; } = [];
    public bool LocalChanged { get; set; }
    public bool RemoteChanged { get; set; }
}

public class MergeResult<T>
{
    public List<T> MergedItems { get; set; } = [];
    public bool LocalChanged { get; set; }
    public bool RemoteChanged { get; set; }
}

public static class MergeEngine
{
    private static readonly TimeSpan TombstoneMaxAge = TimeSpan.FromDays(90);

    public static MergeResult Merge(List<DiaryEntry> local, List<DiaryEntry> remote)
    {
        var result = MergeItems(local, remote, e => e.Id, e => e.LastModified, e => e.IsDeleted);
        return new MergeResult
        {
            MergedEntries = result.MergedItems,
            LocalChanged = result.LocalChanged,
            RemoteChanged = result.RemoteChanged
        };
    }

    public static MergeResult<FibreFoodItem> MergeFoodItems(List<FibreFoodItem> local, List<FibreFoodItem> remote)
    {
        return MergeItems(local, remote, i => i.Id, i => i.LastModified, i => i.IsDeleted);
    }

    public static MergeResult<FibreLogEntry> MergeLogEntries(List<FibreLogEntry> local, List<FibreLogEntry> remote)
    {
        return MergeItems(local, remote, e => e.Id, e => e.LastModified, e => e.IsDeleted);
    }

    public static MergeResult<T> MergeItems<T>(
        List<T> local,
        List<T> remote,
        Func<T, Guid> getId,
        Func<T, DateTime> getLastModified,
        Func<T, bool> isDeleted)
    {
        var localById = local.ToDictionary(getId);
        var remoteById = remote.ToDictionary(getId);

        var allIds = new HashSet<Guid>(localById.Keys);
        allIds.UnionWith(remoteById.Keys);

        var merged = new List<T>();
        var localChanged = false;
        var remoteChanged = false;

        foreach (var id in allIds)
        {
            var inLocal = localById.TryGetValue(id, out var localItem);
            var inRemote = remoteById.TryGetValue(id, out var remoteItem);

            T winner;

            if (inLocal && inRemote)
            {
                var localModified = getLastModified(localItem!);
                var remoteModified = getLastModified(remoteItem!);

                // Both have this item — latest LastModified wins
                if (localModified >= remoteModified)
                {
                    winner = localItem!;
                    if (localModified > remoteModified)
                    {
                        remoteChanged = true;
                    }
                }
                else
                {
                    winner = remoteItem!;
                    localChanged = true;
                }
            }
            else if (inLocal)
            {
                // Only in local — remote needs it
                winner = localItem!;
                remoteChanged = true;
            }
            else
            {
                // Only in remote — local needs it
                winner = remoteItem!;
                localChanged = true;
            }

            merged.Add(winner);
        }

        // Purge tombstones older than 90 days
        var now = DateTime.UtcNow;
        var purgedCount = merged.RemoveAll(e => isDeleted(e) && (now - getLastModified(e)) > TombstoneMaxAge);

        if (purgedCount > 0)
        {
            localChanged = true;
            remoteChanged = true;
        }

        return new MergeResult<T>
        {
            MergedItems = merged,
            LocalChanged = localChanged,
            RemoteChanged = remoteChanged
        };
    }
}
