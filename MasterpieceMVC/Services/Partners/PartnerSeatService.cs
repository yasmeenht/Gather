using MasterpieceMVC.Data;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Partners;

/// <summary>Where a restaurant says how many seats Gather may use, and sees how full they are.</summary>
public sealed class PartnerSeatService(GatherDbContext db)
{
    private const int DaysShown = 7;

    public async Task<SeatsViewModel?> PageAsync(Partner partner, CancellationToken token)
    {
        if (partner.PartnerType != "restaurant") return null;
        var today = PartnerVisibility.AmmanToday();
        var last = today.AddDays(DaysShown - 1);
        var plan = (await SeatPlan.LoadAsync(db, [partner.Id], today, last, token))[partner.Id];
        var opening = await db.PartnerHours.AsNoTracking().Where(row => row.PartnerId == partner.Id)
            .Select(row => new CandidateService.OpeningHours(row.Weekday, row.IsClosed, row.OpensAt, row.ClosesAt)).ToListAsync(token);
        var blocked = await db.PartnerClosedDays.Where(row => row.PartnerId == partner.Id && row.ClosedOn >= today && row.ClosedOn <= last)
            .Select(row => row.ClosedOn).ToListAsync(token);

        var hours = Enumerable.Range(0, 24).Where(hour => Enumerable.Range(0, DaysShown).Any(day => Open(today.AddDays(day), hour))).ToList();
        return new SeatsViewModel
        {
            TotalSeats = partner.TotalSeats, GatherSeats = plan.Seats, VisitMinutes = partner.VisitMinutes, ReadOnly = partner.Status != "active",
            Windows = (await db.PartnerSeatWindows.AsNoTracking().Where(row => row.PartnerId == partner.Id).ToListAsync(token))
                .OrderBy(row => row.FromTime).ThenBy(row => row.Id).Select(row => (row.Id, new SeatWindow(row.Days, row.FromTime, row.ToTime, row.Seats))).ToList(),
            Hours = hours,
            Week = Enumerable.Range(0, DaysShown).Select(today.AddDays).Select(date => new SeatDay(date, blocked.Contains(date),
                hours.Select(hour => Open(date, hour) ? Busiest(date, hour) : null).ToList())).ToList()
        };

        bool Open(DateOnly date, int hour) => CandidateService.IsOpen(opening, date, new TimeOnly(hour, 0), 1) || CandidateService.IsOpen(opening, date, new TimeOnly(hour, 59), 1);

        // Groups arrive on any minute, so the hour is looked at every quarter.
        SeatHour Busiest(DateOnly date, int hour) => Enumerable.Range(0, 4).Select(quarter => date.ToDateTime(new TimeOnly(hour, quarter * 15)))
            .Select(moment => new SeatHour(plan.PeopleAt(moment), plan.SeatsAt(moment))).MinBy(row => row.Seats - row.People)!;
    }

    public static RoomResult Save(Partner partner, HubSeatsInput input)
    {
        if (partner.PartnerType != "restaurant") return RoomResult.NotFound;
        if (input.GatherSeats > partner.TotalSeats) return RoomResult.Invalid($"You have {partner.TotalSeats} seats in total. Change that number in your profile first.");
        partner.GatherSeats = input.GatherSeats;
        partner.VisitMinutes = input.VisitMinutes;
        return RoomResult.Ok;
    }

    public async Task<RoomResult> AddWindowAsync(Partner partner, HubSeatWindowInput input, CancellationToken token)
    {
        if (partner.PartnerType != "restaurant") return RoomResult.NotFound;
        if (Weekdays.Pack(input.Days) is not { } days) return RoomResult.Invalid("Choose at least one day.");
        if (input.From is not { } from || input.To is not { } to) return RoomResult.Invalid("Enter the hours.");
        var existing = await db.PartnerSeatWindows.Where(row => row.PartnerId == partner.Id)
            .Select(row => new SeatWindow(row.Days, row.FromTime, row.ToTime, row.Seats)).ToListAsync(token);
        if (PartnerSeats.WindowProblem(new(days, from, to, input.Seats), existing, partner.TotalSeats) is { } problem) return RoomResult.Invalid(problem);
        db.PartnerSeatWindows.Add(new PartnerSeatWindow { PartnerId = partner.Id, Days = days, FromTime = from, ToTime = to, Seats = input.Seats });
        return RoomResult.Ok;
    }

    public async Task<RoomResult> RemoveWindowAsync(Partner partner, int id, CancellationToken token)
    {
        if (await db.PartnerSeatWindows.SingleOrDefaultAsync(row => row.Id == id && row.PartnerId == partner.Id, token) is not { } row) return RoomResult.NotFound;
        db.PartnerSeatWindows.Remove(row);
        return RoomResult.Ok;
    }
}
