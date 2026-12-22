using Microsoft.Extensions.Caching.Memory;

namespace MasterpieceMVC.Services.Ai;

public enum AiFeature { Ranking, Wish, PlanSentence, PlanBrief, Recap, Compromise, Listing, Search, Triage, Other }
internal enum AiOutcome { Accepted, EmptyLabels, RateLimited, HttpError, Timeout, Network, Invalid, Configuration }

public record AiAttemptCount(string Feature, bool Backup, string Outcome, long Count);

// Per application instance. Only enum values and totals are retained. No inputs, user IDs or provider text.
internal static class AiDiagnostics
{
    private static readonly object Gate = new();
    private static readonly object CacheKey = new();

    public static void Record(IMemoryCache? cache, AiFeature feature, bool backup, AiOutcome outcome)
    {
        if (cache == null) return;
        lock (Gate)
        {
            var counts = cache.GetOrCreate(CacheKey, _ => new Dictionary<(AiFeature Feature, bool Backup, AiOutcome Outcome), long>())!;
            var key = (feature, backup, outcome);
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }
    }

    public static IReadOnlyList<AiAttemptCount> Snapshot(IMemoryCache? cache)
    {
        lock (Gate)
        {
            var counts = cache?.Get<Dictionary<(AiFeature Feature, bool Backup, AiOutcome Outcome), long>>(CacheKey);
            return counts == null ? [] : counts.Select(p => new AiAttemptCount(
                p.Key.Feature.ToString(), p.Key.Backup, p.Key.Outcome.ToString(), p.Value)).ToList();
        }
    }

    public static AiOutcome Rejected(int? status) => status switch
    {
        429 => AiOutcome.RateLimited,
        >= 300 => AiOutcome.HttpError,
        null => AiOutcome.Configuration,
        _ => AiOutcome.Invalid
    };
}
