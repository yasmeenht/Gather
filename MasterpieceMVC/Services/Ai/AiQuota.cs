using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;

namespace MasterpieceMVC.Services.Ai;

/// <summary>
/// A per-user hourly limit for AI features that take free text (plan sentence, wish preview, listing draft), and
/// for the manager's compromise and fairness panels, which rebuild the candidate funnel on every request.
/// Kept in memory: a restart clears it, which is fine for a single-server app. Over the limit, features use
/// their no-AI fallback instead of calling the model.
/// </summary>
public sealed class AiQuota(IMemoryCache cache)
{
    public const int PlanSentencePerHour = 10, WishPreviewPerHour = 30, ListingDraftPerHour = 10;
    public const int CompromisePerHour = 20, FairnessPerHour = 30;
    private static readonly ConcurrentDictionary<string, object> Locks = new();

    /// <summary>True and counts one use when the user is under the limit for this feature in the last hour.</summary>
    public bool TryTake(int userId, string feature, int perHour, DateTimeOffset? now = null)
    {
        var key = $"Gather.AiQuota.{feature}.{userId}";
        var at = now ?? DateTimeOffset.UtcNow;
        lock (Locks.GetOrAdd(key, _ => new object()))
        {
            var uses = cache.Get<List<DateTimeOffset>>(key) ?? [];
            uses.RemoveAll(time => time <= at.AddHours(-1));
            if (uses.Count >= perHour) return false;
            uses.Add(at);
            cache.Set(key, uses, TimeSpan.FromHours(1));
            return true;
        }
    }
}
