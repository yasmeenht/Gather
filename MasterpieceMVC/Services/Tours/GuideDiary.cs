using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Tours;

/// <summary>Time a guide has already given away: a confirmed private tour, or a fixed date that is open.</summary>
public sealed record GuideTour(DateTime From, DateTime Until, int? DepartureId);

public sealed record OpenDeparture(int Id, int TourId, DateOnly Date, TimeOnly Start, int Free);

/// <summary>
/// When a guide can lead one more tour. One guide leads one tour at a time, and only so many on a day.
/// A request that waits for an answer blocks nothing.
/// </summary>
public sealed record GuideDiary(int NoticeHours, int ToursPerDay, IReadOnlyCollection<DateOnly> ClosedDays,
    IReadOnlyList<CandidateService.OpeningHours> Hours, IReadOnlyList<GuideTour> Tours, IReadOnlyList<OpenDeparture> Departures)
{
    /// <summary>Why a private tour does not fit here; null when it does. asked: the notice only counts while the group is still asking.</summary>
    public string? Problem(DateOnly date, TimeOnly start, int minutes, bool asked = true)
    {
        var from = date.ToDateTime(start);
        var until = from.AddMinutes(minutes);
        var now = PartnerVisibility.AmmanNow();
        if (from <= now) return "This time has already passed.";
        if (asked && from < now.AddHours(NoticeHours)) return $"This guide needs {NoticeText(NoticeHours)} notice.";
        if (ClosedDays.Contains(date)) return "The guide takes no bookings on this day.";
        if (!CandidateService.IsOpen(Hours, date, start, minutes)) return "The guide does not work at this time.";
        if (Tours.Any(tour => tour.From < until && from < tour.Until)) return "The guide already leads a tour at this time.";
        return Tours.Count(tour => DateOnly.FromDateTime(tour.From) == date) >= ToursPerDay ? "The guide’s day is already full." : null;
    }

    public static string NoticeText(int hours) => hours switch { 1 => "1 hour", 24 => "1 day", > 24 when hours % 24 == 0 => $"{hours / 24} days", _ => $"{hours} hours" };

    public static async Task<Dictionary<int, GuideDiary>> LoadAsync(GatherDbContext db, IReadOnlyCollection<int> guideIds, DateOnly first, DateOnly last, CancellationToken token)
    {
        var guides = await db.Partners.AsNoTracking().Where(row => guideIds.Contains(row.Id) && row.PartnerType == "guide").Select(row => new
        {
            row.Id, row.TourNoticeHours, row.ToursPerDay,
            Closed = row.ClosedDays.Where(day => day.ClosedOn >= first && day.ClosedOn <= last).Select(day => day.ClosedOn).ToList(),
            Hours = row.PartnerHours.Select(day => new CandidateService.OpeningHours(day.Weekday, day.IsClosed, day.OpensAt, day.ClosesAt)).ToList()
        }).AsSplitQuery().ToListAsync(token);

        // Tours stay inside one day, so the day before is enough for one that ends after midnight.
        var before = first.AddDays(-1);
        var departures = await db.TourDepartures.AsNoTracking().Where(row => guideIds.Contains(row.Tour.PartnerId) && row.Status == "open" && row.StartsOn >= before && row.StartsOn <= last)
            .Select(row => new { row.Id, row.TourId, Guide = row.Tour.PartnerId, row.StartsOn, row.StartTime, row.Tour.DurationMinutes, row.Seats, row.OtherSeats }).ToListAsync(token);
        var ids = departures.Select(row => row.Id).ToList();
        var taken = await TakenAsync(db, ids, token);
        var bookings = await db.PartnerRequests.AsNoTracking().Where(row => guideIds.Contains(row.PartnerId) && row.Status == RequestStatus.Confirmed && row.DepartureId == null &&
                row.RequestedTime != null && row.RequestedDate >= before && row.RequestedDate <= last)
            .Select(row => new
            {
                row.PartnerId, row.RequestedDate, Time = row.RequestedTime!.Value,
                Minutes = row.VisitMinutes ?? (row.Tour != null ? row.Tour.DurationMinutes : null),
                Hours = row.GuidePlace != null ? row.GuidePlace.DurationHours : null
            }).ToListAsync(token);

        // A booking without a length comes from before tours existed. It then keeps the guide busy for the rest of a working day.
        var tours = bookings.Select(row => (Guide: row.PartnerId, Tour: Busy(row.RequestedDate, row.Time, row.Minutes ?? (int)((row.Hours ?? 8) * 60), null)))
            .Concat(departures.Select(row => (row.Guide, Tour: Busy(row.StartsOn, row.StartTime, row.DurationMinutes, row.Id)))).ToLookup(row => row.Guide, row => row.Tour);
        var open = departures.ToLookup(row => row.Guide, row => new OpenDeparture(row.Id, row.TourId, row.StartsOn, row.StartTime, row.Seats - row.OtherSeats - taken.GetValueOrDefault(row.Id)));
        return guides.ToDictionary(row => row.Id, row => new GuideDiary(row.TourNoticeHours, row.ToursPerDay, row.Closed, row.Hours, [.. tours[row.Id]], [.. open[row.Id]]));
    }

    public static async Task<GuideDiary?> LoadAsync(GatherDbContext db, int guideId, DateOnly date, CancellationToken token) =>
        (await LoadAsync(db, [guideId], date, date, token)).GetValueOrDefault(guideId);

    /// <summary>People from Gather on each fixed date: only confirmed groups hold seats.</summary>
    public static async Task<Dictionary<int, int>> TakenAsync(GatherDbContext db, IReadOnlyCollection<int> departureIds, CancellationToken token) =>
        await db.PartnerRequests.Where(row => row.DepartureId != null && departureIds.Contains(row.DepartureId.Value) && row.Status == RequestStatus.Confirmed)
            .GroupBy(row => row.DepartureId!.Value).Select(rows => new { rows.Key, People = rows.Sum(row => (int)row.GroupSize) }).ToDictionaryAsync(row => row.Key, row => row.People, token);

    private static GuideTour Busy(DateOnly date, TimeOnly start, int minutes, int? departure)
    {
        var from = date.ToDateTime(start);
        return new(from, from.AddMinutes(minutes), departure);
    }
}
