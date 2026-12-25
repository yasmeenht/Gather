using MasterpieceMVC.Data;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Matching;

/// <summary>Manager guidance without publishing private fit scores or identifying an outlier.</summary>
public sealed record FairnessDto(string Sentence, string Source);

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
        return Summary(fits);
    }

    /// <summary>One array per option with the value (0 to 100) of each member.</summary>
    public static (IReadOnlyList<(int Average, int Lowest)> Options, bool SomeoneAlwaysCompromises) Summary(IReadOnlyList<int[]> fits)
    {
        if (fits.Count == 0 || fits[0].Length == 0) return ([], false);
        var summary = fits.Select(f => ((int)Math.Round(f.Average()), f.Min())).ToList();

        // The member with the lowest fit on each option (ties count as "not one person").
        var lowestMembers = fits.Select(f => f.Count(x => x == f.Min()) == 1 ? Array.IndexOf(f, f.Min()) : -1).ToList();
        var always = fits[0].Length > 1 && lowestMembers.All(m => m >= 0 && m == lowestMembers[0]) &&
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

/// <summary>Keep the saved numerical analysis internal. Public guidance depends only on the visible shortlist size.</summary>
public sealed class FairnessService(GatherDbContext db, RoomQueryService rooms)
{
    public async Task<(CompromiseService.Access Access, FairnessDto? Result)> ForManagerAsync(int roomId, int userId, CancellationToken token = default)
    {
        var room = await rooms.FindForMemberAsync(roomId, userId, cancellationToken: token);
        if (room is null || room.MyStatus != "joined" || room.IsGuest) return (CompromiseService.Access.NotFound, null);
        if (!room.IsManager) return (CompromiseService.Access.Forbidden, null);

        var count = await db.Recommendations.CountAsync(r => r.RoomId == roomId && r.RequestId == null, token);
        var result = count switch
        {
            0 => new FairnessDto("", "none"),
            1 => new FairnessDto("One option was saved. Check that everyone is comfortable with it before voting.", "template"),
            _ => new FairnessDto("Compare the options together and give everyone a chance to raise a concern before voting.", "template")
        };
        return (CompromiseService.Access.Ok, result);
    }
}
