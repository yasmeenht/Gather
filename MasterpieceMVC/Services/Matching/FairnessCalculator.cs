using System.Text.Json;
using MasterpieceMVC.Data;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Matching;

/// <summary>One option's fairness: the average and the lowest member fit, in % of four checks.</summary>
public sealed record FairnessOptionDto(int Rank, string Title, int Average, int Lowest);

/// <summary>GET /api/ai/rooms/{id}/fairness (manager only). Never names anyone. Source "ai" or "template" for the sentence.</summary>
public sealed record FairnessDto(IReadOnlyList<FairnessOptionDto> Options, bool SomeoneAlwaysCompromises, string Sentence, string Source);

/// <summary>
/// Q4: how well each option fits each member, by four plain checks: free at that time, within their own budget,
/// one of their interests, their setting. Deterministic; the numbers never come from AI.
/// </summary>
public static class FairnessCalculator
{
    /// <summary>"Always compromising": the same member has the lowest fit on every option and under half on each.</summary>
    public const int CompromiseLine = 50;

    public static int MemberFit(int member, GroupFacts group, CandidateFacts option)
    {
        var wants = group.Members[member];
        var slots = member < group.MemberSlots.Count ? group.MemberSlots[member] : [];
        var checks = new[]
        {
            Free(slots, option),
            wants.Budget <= 0 || option.PricePerPerson <= wants.Budget,
            wants.Interests.Count == 0 || option.Tags.Any(tag => wants.Interests.Contains(tag, StringComparer.OrdinalIgnoreCase)),
            wants.Settings.Count == 0 || wants.Settings.Contains("Either", StringComparer.OrdinalIgnoreCase) ||
                wants.Settings.Contains(option.Outdoor ? "Outdoor" : "Indoor", StringComparer.OrdinalIgnoreCase)
        };
        return (int)Math.Round(100.0 * checks.Count(ok => ok) / checks.Length);
    }

    public static (IReadOnlyList<(int Average, int Lowest)> Options, bool SomeoneAlwaysCompromises) Measure(
        GroupFacts group, IReadOnlyList<CandidateFacts> options)
    {
        if (group.Members.Count == 0 || options.Count == 0) return ([], false);
        var fits = options.Select(o => Enumerable.Range(0, group.Members.Count).Select(m => MemberFit(m, group, o)).ToArray()).ToList();
        var summary = fits.Select(f => ((int)Math.Round(f.Average()), f.Min())).ToList();

        // The member with the lowest fit on each option (ties count as "not one person").
        var lowestMembers = fits.Select(f => f.Count(x => x == f.Min()) == 1 ? Array.IndexOf(f, f.Min()) : -1).ToList();
        var always = group.Members.Count > 1 && lowestMembers.All(m => m >= 0 && m == lowestMembers[0]) &&
            fits.All(f => f[lowestMembers[0]] < CompromiseLine);
        return (summary, always);
    }

    private static bool Free(IReadOnlyList<FreeSlot> slots, CandidateFacts option)
    {
        if (option.Date is not DateOnly day) return false;
        return option.Start is TimeOnly start &&
            SharedAvailability.Covers([slots], day, start, option.DurationMinutes);
    }
}

/// <summary>Q4 service: the saved top options matched to today's candidates, measured, worded neutrally.</summary>
public sealed class FairnessService(GatherDbContext db, RoomQueryService rooms, CandidateService candidates, AiTextClient ai)
{
    private const string Instructions = """
        Write one short, neutral sentence for a group's organiser about how fairly some options suit the group.
        Return only a JSON object: {"sentence":"..."}. No digits, no names, no blame, at most 140 characters.
        If "someoneAlwaysCompromises" is true, gently suggest checking in with the group, without saying who.
        """;

    public async Task<(CompromiseService.Access Access, FairnessDto? Result)> ForManagerAsync(int roomId, int userId, CancellationToken token = default)
    {
        var room = await rooms.FindForMemberAsync(roomId, userId);
        if (room is null || room.MyStatus != "joined") return (CompromiseService.Access.NotFound, null);
        if (!room.IsManager) return (CompromiseService.Access.Forbidden, null);

        var saved = await db.Recommendations.AsNoTracking().Where(r => r.RoomId == roomId && r.RequestId == null)
            .OrderBy(r => r.Rank).Select(r => new { r.Rank, r.Title, r.PartnerId, r.PlaceId, r.SessionId, r.RuleScores }).ToListAsync(token);
        var none = new FairnessDto([], false, "", "none");
        if (saved.Count == 0) return (CompromiseService.Access.Ok, none);

        var snapshots = saved.Select(r => RecommendationService.SavedFairness(r.RuleScores)).ToList();
        List<FairnessOptionDto> options = [];
        bool always;
        if (snapshots.All(f => f != null))
        {
            always = snapshots.All(f => f!.Always);
            options = saved.Zip(snapshots, (r, f) => new FairnessOptionDto(r.Rank, r.Title, f!.Average, f.Lowest)).ToList();
        }
        else
        {
            // Legacy rows have no aggregates. Never infer "always" from a partial shortlist.
            var set = await candidates.FindAsync(roomId, token);
            if (set == null) return (CompromiseService.Access.Ok, none);
            var matched = new List<CandidateFacts>();
            foreach (var row in saved)
            {
                var option = set.Candidates.FirstOrDefault(c => c.PartnerId == row.PartnerId &&
                    c.PlaceId == row.PlaceId && c.SessionId == row.SessionId);
                if (option == null) return (CompromiseService.Access.Ok, none);
                matched.Add(option.Facts);
            }
            var result = FairnessCalculator.Measure(set.Group.Facts, matched);
            always = result.SomeoneAlwaysCompromises;
            options = saved.Zip(result.Options, (r, f) => new FairnessOptionDto(r.Rank, r.Title, f.Average, f.Lowest)).ToList();
        }

        var template = always
            ? "One person’s wishes fit none of these options well. It may help to check in with the group before voting."
            : options.All(o => o.Lowest >= FairnessCalculator.CompromiseLine)
                ? "Every option suits each person on at least half of their wishes."
                : "Some options suit a few people less, but no one is left out every time.";
        var prompt = JsonSerializer.Serialize(new { options = options.Count, someoneAlwaysCompromises = always });
        var sentence = await ai.AskAsync(Instructions, prompt, reply => Accept(reply), token);
        return (CompromiseService.Access.Ok, new FairnessDto(options, always, sentence ?? template, sentence is null ? "template" : "ai"));
    }

    public static string? Accept(string reply)
    {
        using var document = JsonDocument.Parse(reply);
        if (document.RootElement.ValueKind != JsonValueKind.Object || !document.RootElement.TryGetProperty("sentence", out var s) ||
            s.ValueKind != JsonValueKind.String) return null;
        var text = s.GetString()!.Trim();
        return AiResponseValidator.IsSafeText(text) && !text.Any(char.IsDigit) ? text : null;
    }
}
