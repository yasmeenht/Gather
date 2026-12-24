using MasterpieceMVC.Services.Admin;
using MasterpieceMVC.Services.Ai;

namespace MasterpieceMVC.Models.ViewModels.Admin;

public sealed record StatisticsPage(AdminDashboardData Counts, AiHealthDto Ai)
{
    public AiAnswers Answers { get; } = new(Ai.InstanceAttempts ?? []);
}

/// <summary>One feature: how many requests needed the AI, how many got an answer, how many answers found nothing.</summary>
public sealed record AiFeatureRow(string Name, long Requests, long Answered, long Empty);
public sealed record AiFailureRow(string Name, long Count);

/// <summary>
/// Every AI call since the app started. Each request tries the main model once, so main tries = requests.
/// The backup is tried only after that fails.
/// </summary>
public sealed class AiAnswers(IReadOnlyList<AiAttemptCount> attempts)
{
    private static readonly Dictionary<string, string> FeatureNames = new()
    {
        ["Ranking"] = "Top 3 priorities", ["Wish"] = "Wish reading", ["PlanSentence"] = "Plan in a sentence",
        ["PlanBrief"] = "Share message", ["Recap"] = "Memory recap", ["Compromise"] = "Compromise assistant",
        ["Listing"] = "Listing draft", ["Search"] = "Describe-it search", ["Triage"] = "Report triage"
    };
    private static readonly Dictionary<string, string> FailureNames = new()
    {
        ["RateLimited"] = "Provider limit reached (429)", ["HttpError"] = "Provider error", ["Timeout"] = "Took too long",
        ["Network"] = "Network problem", ["Invalid"] = "Answer failed the checks", ["Configuration"] = "Setup problem"
    };

    public long Requests => Total(attempts.Where(row => !row.Backup));
    public long Answered => Total(attempts.Where(IsAnswer));
    public long MainAnswered => Total(attempts.Where(row => !row.Backup && IsAnswer(row)));
    public long BackupTries => Total(attempts.Where(row => row.Backup));
    public long BackupAnswered => Total(attempts.Where(row => row.Backup && IsAnswer(row)));

    /// <summary>"85%"</summary>
    public string Coverage => Math.Round(100.0 * Answered / Requests, MidpointRounding.AwayFromZero) + "%";

    public IReadOnlyList<AiFeatureRow> Features => attempts.GroupBy(row => row.Feature)
        .Select(rows => new AiFeatureRow(FeatureNames.GetValueOrDefault(rows.Key, rows.Key), Total(rows.Where(row => !row.Backup)),
            Total(rows.Where(IsAnswer)), Total(rows.Where(row => row.Outcome == "EmptyLabels"))))
        .OrderByDescending(row => row.Requests).ToList();

    public IReadOnlyList<AiFailureRow> Failures => attempts.Where(row => !IsAnswer(row)).GroupBy(row => row.Outcome)
        .Select(rows => new AiFailureRow(FailureNames.GetValueOrDefault(rows.Key, rows.Key), Total(rows)))
        .OrderByDescending(row => row.Count).ToList();

    private static bool IsAnswer(AiAttemptCount row) => row.Outcome is "Accepted" or "EmptyLabels";
    private static long Total(IEnumerable<AiAttemptCount> rows) => rows.Sum(row => row.Count);
}
