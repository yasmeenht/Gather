using MasterpieceMVC.Data;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Partners;

/// <summary>The calendar: bookings, sessions, days without new bookings, and the switch that pauses all requests.</summary>
public sealed class PartnerCalendarService(GatherDbContext db)
{
    private const int LongestBlock = 92, FurthestDays = 730;

    public async Task<CalendarViewModel> MonthAsync(Partner partner, string? month, DateOnly? selected, CancellationToken token)
    {
        var now = PartnerVisibility.AmmanNow();
        var today = DateOnly.FromDateTime(now);
        var first = selected is { } chosen ? new DateOnly(chosen.Year, chosen.Month, 1)
            : DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", out var parsed) && parsed.Year is > 2000 and < 2100 ? parsed : new DateOnly(today.Year, today.Month, 1);
        // Whole weeks, Sunday first, like the opening hours.
        var start = first.AddDays(-(int)first.DayOfWeek);
        var end = first.AddMonths(1).AddDays(-1);
        end = end.AddDays(6 - (int)end.DayOfWeek);
        var day = selected ?? (first.Year == today.Year && first.Month == today.Month ? today : first);

        var requests = (await db.PartnerRequests.AsNoTracking().Where(row => row.PartnerId == partner.Id && RequestStatus.Live.Contains(row.Status) &&
                row.RequestedDate >= start && row.RequestedDate <= end)
            .Select(row => new { row.Id, row.Status, Date = row.RequestedDate, Time = row.RequestedTime, Room = row.Room.Name, row.GroupSize,
                Minutes = row.VisitMinutes ?? (row.Tour != null ? row.Tour.DurationMinutes : row.Session != null ? row.Session.Activity.DurationMinutes : row.GuidePlace != null && row.GuidePlace.DurationHours != null ? (int)(row.GuidePlace.DurationHours * 60) : (int?)null),
                Detail = row.Session != null ? row.Session.Activity.Name : row.Tour != null ? row.Tour.Name : row.GuidePlace != null ? row.GuidePlace.Place.Name : null })
            .ToListAsync(token)).Where(row => !RequestExpiry.IsOver(row.Status, row.Date, row.Time, now)).ToList();
        var sessions = partner.PartnerType != "activity" ? [] : await db.ActivitySessions.AsNoTracking()
            .Where(row => row.Activity.Listing.PartnerId == partner.Id && row.Status == "open" && row.SessionDate >= start && row.SessionDate <= end)
            .Select(row => new { row.SessionDate, row.StartTime, row.Activity.Name, row.Capacity, row.SeatsBooked, Minutes = (int)row.Activity.DurationMinutes }).ToListAsync(token);
        if (partner.PartnerType == "guide")
        {
            var dates = await db.TourDepartures.AsNoTracking().Where(row => row.Tour.PartnerId == partner.Id && row.Status == "open" && row.StartsOn >= start && row.StartsOn <= end)
                .Select(row => new { row.Id, row.StartsOn, row.StartTime, row.Tour.Name, row.Seats, row.OtherSeats, Minutes = (int)row.Tour.DurationMinutes }).ToListAsync(token);
            var taken = await Tours.GuideDiary.TakenAsync(db, [.. dates.Select(row => row.Id)], token);
            sessions.AddRange(dates.Select(row => new { SessionDate = row.StartsOn, row.StartTime, row.Name, Capacity = row.Seats, SeatsBooked = (short)(row.OtherSeats + taken.GetValueOrDefault(row.Id)), row.Minutes }));
        }
        var closed = await db.PartnerClosedDays.AsNoTracking().Where(row => row.PartnerId == partner.Id && row.ClosedOn >= start && row.ClosedOn <= end)
            .ToDictionaryAsync(row => row.ClosedOn, row => row.Note, token);

        var days = new List<CalendarDay>();
        for (var date = start; date <= end; date = date.AddDays(1))
        {
            var booked = requests.Where(row => row.Date == date && row.Status == RequestStatus.Confirmed).ToList();
            days.Add(new(date, date.Month == first.Month, closed.ContainsKey(date), closed.GetValueOrDefault(date), booked.Count,
                booked.Sum(row => row.GroupSize), requests.Count(row => row.Date == date && row.Status != RequestStatus.Confirmed), sessions.Count(row => row.SessionDate == date)));
        }
        var entries = sessions.Where(row => row.SessionDate == day)
            .Select(row => new CalendarEntry("session", row.StartTime, row.Name, $"{row.SeatsBooked} of {row.Capacity} seats booked", null, Until(row.StartTime, row.Minutes)))
            .Concat(requests.Where(row => row.Date == day).Select(row => new CalendarEntry(row.Status == RequestStatus.Confirmed ? "booking" : "waiting",
                row.Time, row.Room, $"{row.GroupSize} people" + (row.Detail is null ? "" : " · " + row.Detail), row.Id, Until(row.Time, row.Minutes))))
            .OrderBy(row => row.Time).ThenBy(row => row.Kind).ToList();
        string? seats = null;
        if (partner.PartnerType == "restaurant" && day >= today)
        {
            var plan = await SeatPlan.LoadAsync(db, partner.Id, day, token);
            var busiest = plan.Groups.Select(row => row.From).Where(moment => DateOnly.FromDateTime(moment) == day)
                .Select(moment => (Moment: moment, People: plan.PeopleAt(moment))).OrderByDescending(row => row.People).ThenBy(row => row.Moment).FirstOrDefault();
            if (busiest.People > 0) seats = $"Busiest at {busiest.Moment:HH:mm}: {busiest.People}" + (plan.SeatsAt(busiest.Moment) is { } given ? $" of {given}" : "") + " seats taken.";
        }
        return new CalendarViewModel
        {
            Seats = seats,
            Month = first, Selected = day, Today = today, Days = days, Entries = entries, TakesRequests = partner.AcceptGroups,
            ReadOnly = partner.Status != "active", HasSessions = partner.PartnerType is "activity" or "guide", Tours = partner.PartnerType == "guide"
        };
    }

    private static TimeOnly? Until(TimeOnly? start, int? minutes) => minutes is > 0 and < 1440 ? start?.AddMinutes(minutes.Value) : null;

    /// <summary>Stops new bookings on these days. What is already confirmed stays, and the answer says so.</summary>
    public async Task<(RoomResult Result, string Done)> BlockAsync(int partnerId, DateOnly from, DateOnly? until, string? note, CancellationToken token)
    {
        var (today, to) = (PartnerVisibility.AmmanToday(), until ?? from);
        if (from < today) return (RoomResult.Invalid("Choose today or a later day."), "");
        if (to < from) return (RoomResult.Invalid("The last day comes before the first day."), "");
        if (to.DayNumber - from.DayNumber >= LongestBlock) return (RoomResult.Invalid($"Block at most {LongestBlock} days at once."), "");
        if (to.DayNumber - today.DayNumber > FurthestDays) return (RoomResult.Invalid("Choose days within the next two years."), "");
        note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (note?.Length > 120) return (RoomResult.Invalid("Use at most 120 characters for the note."), "");

        var known = await db.PartnerClosedDays.Where(row => row.PartnerId == partnerId && row.ClosedOn >= from && row.ClosedOn <= to).ToDictionaryAsync(row => row.ClosedOn, token);
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            if (known.TryGetValue(date, out var row)) row.Note = note ?? row.Note;
            else db.PartnerClosedDays.Add(new PartnerClosedDay { PartnerId = partnerId, ClosedOn = date, Note = note });
        }
        var kept = await db.PartnerRequests.CountAsync(row => row.PartnerId == partnerId && row.Status == RequestStatus.Confirmed &&
            row.RequestedDate >= from && row.RequestedDate <= to, token);
        var days = to.DayNumber - from.DayNumber + 1;
        return (RoomResult.Ok, (days == 1 ? $"{PageText.ShortDay(from)} is blocked." : $"{days} days are blocked.") +
            (kept == 0 ? "" : $" {kept} confirmed {(kept == 1 ? "booking stays" : "bookings stay")}."));
    }

    public async Task<RoomResult> OpenAsync(int partnerId, DateOnly date, CancellationToken token)
    {
        if (await db.PartnerClosedDays.SingleOrDefaultAsync(row => row.PartnerId == partnerId && row.ClosedOn == date, token) is { } row) db.PartnerClosedDays.Remove(row);
        return RoomResult.Ok;
    }
}
