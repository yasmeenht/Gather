using System.Text.Json;
using MasterpieceMVC.Data;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Matching;

/// <summary>One option's fairness: the average and the lowest member fit, in % of four checks.</summary>
public sealed record FairnessOptionDto(int Rank, string Title, int Average, int Lowest);

/// <summary>GET /api/ai/rooms/{id}/fairness (manager only). Never names anyone. The sentence is a template ("template").</summary>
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
        if (slots.Count == 0) return true;
        if (option.Start is not TimeOnly start) return slots.Any(s => s.Date == day && s.FromHour < s.ToHour);
        var from = start.Hour * 60 + start.Minute;
        return slots.Any(s => s.Date == day && from >= s.FromHour * 60 && from + option.DurationMinutes <= s.ToHour * 60);
    }
}

/// <summary>Q4 service: the saved top options matched to today's candidates, measured, worded neutrally.</summary>
/// <remarks>Batch 10: the sentence is always the template chosen from the numbers. The model only knew how many
/// options there were and one flag, so its sentence could contradict the table (for example "suits everyone").</remarks>
public sealed class FairnessService(GatherDbContext db, RoomQueryService rooms, CandidateService candidates)
{
    public async Task<(CompromiseService.Access Access, FairnessDto? Result)> ForManagerAsync(int roomId, int userId, CancellationToken token = default)
    {
        var room = await rooms.FindForMemberAsync(roomId, userId);
        if (room is null || room.MyStatus != "joined") return (CompromiseService.Access.NotFound, null);
        if (!room.IsManager) return (CompromiseService.Access.Forbidden, null);

        var saved = await db.Recommendations.AsNoTracking().Where(r => r.RoomId == roomId && r.RequestId == null)
            .OrderBy(r => r.Rank).Select(r => new { r.Rank, r.Title, r.PartnerId, r.PlaceId, r.SessionId }).ToListAsync(token);
        var funnel = saved.Count == 0 ? null : await candidates.FunnelAsync(roomId, token);
        if (funnel is null) return (CompromiseService.Access.Ok, new FairnessDto([], false, "", "none"));

        var matched = saved.Select(r => (r.Rank, r.Title, Candidate: funnel.Priced.FirstOrDefault(c =>
                c.PartnerId == r.PartnerId && c.PlaceId == r.PlaceId && c.SessionId == r.SessionId)))
            .Where(x => x.Candidate is not null).ToList();
        var (measured, always) = FairnessCalculator.Measure(funnel.Set.Group.Facts, matched.Select(x => x.Candidate!.Facts).ToList());
        var options = matched.Zip(measured, (m, f) => new FairnessOptionDto(m.Rank, m.Title, f.Average, f.Lowest)).ToList();
        if (options.Count == 0) return (CompromiseService.Access.Ok, new FairnessDto([], false, "", "none"));

        var template = always
            ? "One person’s wishes fit none of these options well. It may help to check in with the group before voting."
            : options.All(o => o.Lowest >= FairnessCalculator.CompromiseLine)
                ? "Every option suits each person on at least half of their wishes."
                : "Some options suit a few people less, but no one is left out every time.";
        return (CompromiseService.Access.Ok, new FairnessDto(options, always, template, "template"));
    }
}
