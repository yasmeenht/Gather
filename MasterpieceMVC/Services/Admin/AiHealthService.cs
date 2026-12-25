using Microsoft.Extensions.Caching.Memory;
using MasterpieceMVC.Data;
using MasterpieceMVC.Services.Ai;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MasterpieceMVC.Services.Admin;

/// <summary>How the AI is set up right now. Never the key or the model ids.</summary>
public sealed record AiSetupDto(bool Enabled, bool OfflineDemo, bool KeyConfigured, int Models, int AttemptSeconds, int TotalSeconds);

/// <summary>
/// Submitted wishes of the last 7 days, as totals only. Kept = read by the AI and confirmed by the member.
/// Added = picked by the member. No text, no member and no room is in here.
/// </summary>
public sealed record WishUseDto(int Submitted, int WithText, int Kept, int Added);

public sealed record AiHealthDto(WishUseDto Wishes, AiSetupDto? Setup, IReadOnlyList<AiAttemptCount> InstanceAttempts);

/// <summary>The admin's "AI health". The AI reads wishes and writes short texts; it never scores or orders an option.</summary>
public sealed class AiHealthService(GatherDbContext db, IOptions<AiOptions>? options = null, IMemoryCache? cache = null)
{
    public async Task<AiHealthDto> SummaryAsync(DateTime nowUtc, CancellationToken token = default)
    {
        var since = nowUtc.AddDays(-7);
        var submitted = db.Preferences.AsNoTracking().Where(p => p.SubmittedAt >= since && p.SubmittedAt <= nowUtc);
        var wishes = submitted.SelectMany(p => p.PreferenceWishes);
        var use = new WishUseDto(await submitted.CountAsync(token), await submitted.CountAsync(p => p.Wishes != null, token),
            await wishes.CountAsync(w => w.FromText, token), await wishes.CountAsync(w => !w.FromText, token));

        var config = options?.Value;
        var setup = config is null ? null : new AiSetupDto(config.Enabled, config.UseFake,
            !string.IsNullOrWhiteSpace(config.Groq.ApiKey), config.Groq.AttemptModels().Length, config.AttemptSeconds, config.TotalSeconds);
        return new AiHealthDto(use, setup, AiDiagnostics.Snapshot(cache));
    }
}
