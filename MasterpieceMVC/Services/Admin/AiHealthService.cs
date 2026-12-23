using Microsoft.Extensions.Caching.Memory;
using MasterpieceMVC.Data;
using MasterpieceMVC.Services.Ai;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MasterpieceMVC.Services.Admin;

public sealed record AiHealthRankingDto(int RoomId, string Source, string? Note, DateTime CreatedAt);
public sealed record AiHealthReasonDto(string Reason, int Count);
/// <summary>How the AI is set up right now. Never the key or the model ids.</summary>
public sealed record AiSetupDto(bool Enabled, bool OfflineDemo, bool KeyConfigured, int Models, int AttemptSeconds, int TotalSeconds);

/// <summary>X15 admin "AI health": how rankings were made in the last 7 days. Rankings 0 means no data yet.</summary>
public sealed record AiHealthDto(int Rankings, int AiPercent, int RulePercent, int DemoPercent,
    IReadOnlyList<AiHealthReasonDto> TopFallbackReasons, IReadOnlyList<AiHealthRankingDto> Latest,
    int BackupRankings = 0, int RuleReasonRankings = 0, AiSetupDto? Setup = null,
    IReadOnlyList<AiAttemptCount>? InstanceAttempts = null);

/// <summary>
/// One room generates its options once, so each room's rank-1 row stands for one ranking.
/// RankedBy: "groq" (AI), "rules" (fallback or AI off), "fake" (offline demo). Read-only.
/// </summary>
public sealed class AiHealthService(GatherDbContext db, IOptions<AiOptions>? options = null, IMemoryCache? cache = null)
{
    public async Task<AiHealthDto> SummaryAsync(DateTime nowUtc, CancellationToken token = default)
    {
        var since = nowUtc.AddDays(-7);
        var rankings = await db.Recommendations.AsNoTracking()
            .Where(r => r.Rank == 1 && r.RequestId == null && r.CreatedAt >= since && r.CreatedAt <= nowUtc)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new AiHealthRankingDto(r.RoomId, r.RankedBy, r.RankNote, r.CreatedAt))
            .ToListAsync(token);

        int Percent(string source) => rankings.Count == 0 ? 0 : (int)Math.Round(100.0 * rankings.Count(r => r.Source == source) / rankings.Count);

        // A note looks like "main: timeout · backup: validation failed". Each part's reason is the text after "model:".
        var reasons = rankings.Where(r => r.Source == "rules" && !string.IsNullOrWhiteSpace(r.Note))
            .SelectMany(r => r.Note!.Split(" · ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Select(part => part.Contains(':') ? part[(part.IndexOf(':') + 1)..].Trim() : part)
            .GroupBy(reason => reason)
            .Select(g => new AiHealthReasonDto(g.Key, g.Count()))
            .OrderByDescending(r => r.Count).ThenBy(r => r.Reason)
            .Take(5)
            .ToList();

        // AI rankings carry notes too: "backup model" (the main model failed) and "rule reasons shown for n option(s)".
        bool AiNote(AiHealthRankingDto r, string text) => r.Source == "groq" && r.Note?.Contains(text) == true;
        var config = options?.Value;
        var setup = config is null ? null : new AiSetupDto(config.Enabled, config.UseFake,
            !string.IsNullOrWhiteSpace(config.Groq.ApiKey), config.Groq.AttemptModels().Length, config.AttemptSeconds, config.TotalSeconds);

        return new AiHealthDto(rankings.Count, Percent("groq"), Percent("rules"), Percent("fake"), reasons,
            rankings.Take(10).Select(r => r with { CreatedAt = DateTime.SpecifyKind(r.CreatedAt, DateTimeKind.Utc) }).ToList(),
            rankings.Count(r => AiNote(r, "backup model")), rankings.Count(r => AiNote(r, "rule reasons shown")), setup, AiDiagnostics.Snapshot(cache));
    }
}
