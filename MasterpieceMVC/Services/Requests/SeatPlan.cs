using MasterpieceMVC.Data;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Requests;

public sealed record SeatWindow(byte Days, TimeOnly From, TimeOnly To, short Seats);

/// <summary>A confirmed group and the time it stays.</summary>
public sealed record SeatedGroup(DateTime From, DateTime Until, int People);

/// <summary>
/// The seats a restaurant gives to Gather, and the confirmed groups on them. Gather does not know the restaurant's other guests,
/// so the restaurant says how many seats it keeps for Gather. A request that waits for an answer holds no seats.
/// </summary>
public sealed record SeatPlan(int? Seats, int VisitMinutes, IReadOnlyList<SeatWindow> Windows, IReadOnlyList<SeatedGroup> Groups)
{
    /// <summary>Seats for Gather at this moment. Null when the restaurant never said how many.</summary>
    public int? SeatsAt(DateTime moment) =>
        Windows.FirstOrDefault(row => Weekdays.Covers(row.Days, row.From, row.To, moment))?.Seats ?? Seats;

    public int PeopleAt(DateTime moment) => Groups.Where(row => row.From <= moment && moment < row.Until).Sum(row => row.People);

    /// <summary>The fewest free seats during a whole visit. Null means there is no limit to check.</summary>
    public int? FreeDuring(DateOnly date, TimeOnly start, int? minutes = null)
    {
        var from = date.ToDateTime(start);
        var until = from.AddMinutes(minutes ?? VisitMinutes);
        // The number of free seats only changes when a group arrives or leaves, or when a time window starts or ends.
        var changes = Groups.SelectMany(row => new[] { row.From, row.Until })
            .Concat(Windows.SelectMany(row => new[] { row.From, row.To }).Distinct()
                .SelectMany(time => new[] { date.ToDateTime(time), date.AddDays(1).ToDateTime(time) }))
            .Where(moment => moment > from && moment < until).Prepend(from);
        return changes.Select(moment => SeatsAt(moment) - PeopleAt(moment)).Min();
    }

    /// <summary>The seat plans of these restaurants for a range of days, with the groups confirmed on them.</summary>
    public static async Task<Dictionary<int, SeatPlan>> LoadAsync(GatherDbContext db, IReadOnlyCollection<int> partnerIds,
        DateOnly from, DateOnly until, CancellationToken token)
    {
        var partners = await db.Partners.AsNoTracking().Where(row => partnerIds.Contains(row.Id) && row.PartnerType == "restaurant")
            .Select(row => new { row.Id, row.GatherSeats, row.TotalSeats, row.VisitMinutes }).ToListAsync(token);
        var windows = (await db.PartnerSeatWindows.AsNoTracking().Include(row => row.Partner).Where(row => partnerIds.Contains(row.PartnerId))
            .OrderBy(row => row.Id).ToListAsync(token)).ToLookup(row => row.PartnerId, row => new SeatWindow(row.Days, row.FromTime, row.ToTime, Math.Min(row.Seats, row.Partner.TotalSeats ?? row.Seats)));
        // A visit may cross midnight, so the days around the range count too.
        var (first, last) = (from.AddDays(-1), until.AddDays(1));
        var groups = (await db.PartnerRequests.AsNoTracking().Where(row => partnerIds.Contains(row.PartnerId) &&
                row.Status == RequestStatus.Confirmed && row.RequestedTime != null && row.RequestedDate >= first && row.RequestedDate <= last)
            .Select(row => new { row.PartnerId, row.RequestedDate, row.RequestedTime, row.GroupSize, Minutes = row.VisitMinutes ?? row.Partner.VisitMinutes })
            .ToListAsync(token)).ToLookup(row => row.PartnerId, row => Seated(row.RequestedDate, row.RequestedTime!.Value, row.Minutes, row.GroupSize));

        return partners.ToDictionary(row => row.Id, row => new SeatPlan(
            row.GatherSeats is { } given && row.TotalSeats is { } total ? Math.Min(given, total) : row.GatherSeats ?? row.TotalSeats,
            row.VisitMinutes, [.. windows[row.Id]], [.. groups[row.Id]]));
    }

    public static async Task<SeatPlan> LoadAsync(GatherDbContext db, int partnerId, DateOnly date, CancellationToken token) =>
        (await LoadAsync(db, [partnerId], date, date, token)).GetValueOrDefault(partnerId) ?? new SeatPlan(null, PartnerSeats.UsualVisit, [], []);

    private static SeatedGroup Seated(DateOnly date, TimeOnly time, int minutes, int people)
    {
        var start = date.ToDateTime(time);
        return new(start, start.AddMinutes(minutes), people);
    }
}

/// <summary>The rules for what a restaurant may enter about its seats.</summary>
public static class PartnerSeats
{
    public const short UsualVisit = 120;
    public const int MostWindows = 20;
    public static readonly short[] VisitLengths = [60, 90, 120, 150, 180, 240];

    /// <summary>Why a new window cannot be added; null when it can.</summary>
    public static string? WindowProblem(SeatWindow added, IReadOnlyCollection<SeatWindow> existing, int? totalSeats)
    {
        if (added.From == added.To) return "The hours need a start and a different end.";
        if (added.Seats < 0) return "Enter 0 or more seats.";
        if (added.Seats > totalSeats) return $"You have {totalSeats} seats in total.";
        if (existing.Count >= MostWindows) return $"Use at most {MostWindows} special times.";
        return existing.Any(row => Overlap(row, added)) ? "These hours overlap with another special time. Change or remove that one first." : null;
    }

    private static bool Overlap(SeatWindow one, SeatWindow two)
    {
        const int week = 7 * 24 * 60;
        return Spans(one).Any(a => Spans(two).Any(b => new[] { -week, 0, week }.Any(shift => a.From < b.Until + shift && b.From + shift < a.Until)));

        static IEnumerable<(int From, int Until)> Spans(SeatWindow row)
        {
            int from = row.From.Hour * 60 + row.From.Minute, until = row.To.Hour * 60 + row.To.Minute;
            if (until <= from) until += 24 * 60;
            return Enumerable.Range(0, 7).Where(day => Weekdays.Has(row.Days, (DayOfWeek)day)).Select(day => (day * 24 * 60 + from, day * 24 * 60 + until));
        }
    }
}
