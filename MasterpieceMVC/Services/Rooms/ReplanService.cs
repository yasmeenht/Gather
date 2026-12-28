using MasterpieceMVC.Data;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Rooms;
using MasterpieceMVC.Models.ViewModels.Shared;
using MasterpieceMVC.Services.Partners;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>
/// What happens after the partner of a locked plan says no. The plan never changes: the group sees a warning above it,
/// and the manager can start a new Gather with the same people, whose earlier answers are copied as drafts.
/// </summary>
public sealed class ReplanService(GatherDbContext db)
{
    private const string Again = " · new plan";

    /// <summary>The warning on a locked plan that can no longer happen. Null when the plan still stands.</summary>
    public async Task<CancelledPlanViewModel?> CancelledPlanAsync(int roomId, int userId, CancellationToken token)
    {
        var plan = await db.Recommendations.AsNoTracking()
            .Where(row => row.RoomId == roomId && row.IsFinal && row.Room.Stage == "final" && row.PartnerId != null && row.Room.GatherType != "other")
            .Select(row => new
            {
                Partner = row.Partner!.Name, row.PartnerId, Manager = row.Room.RoomMembers.Any(m => m.UserId == userId && m.Role == "manager" && m.Status == "joined"),
                Active = row.Room.Moderation == "active", Tour = row.Tour == null ? null : row.Tour.Name,
                Departure = row.Departure == null || row.Departure.Status != "cancelled" ? null : row.Departure.CancelReason ?? "",
                Session = row.Session == null ? null : new
                {
                    row.Session.Activity.Name, row.Session.Status, row.Session.CancelReason,
                    Next = row.Session.ReplacementSession == null || row.Session.ReplacementSession.Status != "open" ? null
                        : new { row.Session.ReplacementSession.Activity.Name, row.Session.ReplacementSession.SessionDate, row.Session.ReplacementSession.StartTime }
                }
            }).SingleOrDefaultAsync(token);
        if (plan is null) return await CancelledEventAsync(roomId, userId, token);

        CancelledPlanViewModel model;
        if (plan.Session?.Status == "cancelled")
        {
            var next = plan.Session.Next;
            var replacement = next is null || next.SessionDate.ToDateTime(next.StartTime) <= PartnerVisibility.AmmanNow() ? null
                : $"{next.Name} · {PageText.ShortDay(next.SessionDate)} · {PartnerText.Clock(next.StartTime)}";
            var what = plan.Session.Name == plan.Partner ? "your session" : plan.Session.Name;
            model = new(roomId, "This session was cancelled", $"{plan.Partner} cancelled {what}.", plan.Session.CancelReason, replacement, SessionGone: true);
        }
        else if (plan.Departure is not null)
            model = new(roomId, "This tour date was cancelled", $"{plan.Partner} cancelled {plan.Tour} on this date.", plan.Departure == "" ? null : plan.Departure, null, SessionGone: true);
        else
        {
            // Only the last answer counts: a group may ask the same place again.
            var last = await db.PartnerRequests.AsNoTracking().Where(row => row.RoomId == roomId && row.PartnerId == plan.PartnerId)
                .OrderByDescending(row => row.Id)
                .Select(row => new
                {
                    row.Status,
                    Reason = row.Events.Where(line => line.ToStatus == row.Status && line.Side == "partner").OrderByDescending(line => line.Id).Select(line => line.Reason).FirstOrDefault()
                }).FirstOrDefaultAsync(token);
            if (last?.Status == RequestStatus.Cancelled)
                model = new(roomId, plan.Tour is null ? "This booking was cancelled" : "This tour was cancelled", $"{plan.Partner} cancelled your booking.", last.Reason, null);
            else if (last?.Status == RequestStatus.Declined)
                model = new(roomId, plan.Tour is null ? "This place said no" : "The guide said no", $"{plan.Partner} could not take your booking.", last.Reason, null);
            else return null;
        }

        return await WithNextAsync(model, userId, plan.Manager && plan.Active, token);
    }

    private async Task<CancelledPlanViewModel?> CancelledEventAsync(int roomId, int userId, CancellationToken token)
    {
        var plan = await db.PartnerRequests.AsNoTracking()
            .Where(row => row.RoomId == roomId && row.Room.GatherType == "other" && row.Room.Stage == "final" && row.Intent == "reservation" &&
                (row.Status == RequestStatus.Cancelled || row.Status == RequestStatus.Withdrawn))
            .Select(row => new
            {
                row.Status, Partner = row.Partner.Name, Active = row.Room.Moderation == "active", Manager = row.Room.RoomMembers.Any(m => m.UserId == userId && m.Role == "manager" && m.Status == "joined"),
                Reason = row.Events.Where(line => line.ToStatus == row.Status).OrderByDescending(line => line.Id).Select(line => line.Reason).FirstOrDefault()
            }).FirstOrDefaultAsync(token);
        if (plan is null) return null;
        var byOrganiser = plan.Status == RequestStatus.Cancelled;
        // Guests hear that the event is off. The reason was written for the other side of the studio.
        return await WithNextAsync(new(roomId, "This event was cancelled", byOrganiser ? plan.Manager ? $"{plan.Partner} cancelled the event." : "The organiser cancelled the event." : plan.Manager ? "You cancelled this event." : "The host cancelled the event.",
            plan.Manager && byOrganiser ? plan.Reason : null, null, IsEvent: true), userId, plan.Manager && plan.Active, token);
    }

    private async Task<CancelledPlanViewModel> WithNextAsync(CancelledPlanViewModel model, int userId, bool mayReplan, CancellationToken token)
    {
        var newer = await db.Rooms.AsNoTracking().Where(row => row.ReplacesRoomId == model.RoomId)
            .Select(row => new { row.Id, row.Name, Mine = row.RoomMembers.Any(m => m.UserId == userId && m.Status == "joined") }).SingleOrDefaultAsync(token);
        return model with
        {
            NextId = newer is { Mine: true } ? newer.Id : null, NextName = newer is { Mine: true } ? newer.Name : null,
            CanReplan = mayReplan && newer is null
        };
    }

    /// <summary>The older Gather that this one replaces, when the reader is in it.</summary>
    public Task<ReplacedRoom?> ReplacedAsync(int roomId, int userId, CancellationToken token) =>
        db.Rooms.AsNoTracking().Where(row => row.Id == roomId && row.ReplacesRoomId != null &&
                row.ReplacesRoom!.RoomMembers.Any(m => m.UserId == userId && m.Status == "joined"))
            .Select(row => new ReplacedRoom(row.ReplacesRoom!.Id, row.ReplacesRoom.Name)).SingleOrDefaultAsync(token);

    /// <summary>The form with the old dates, moved forward when they have passed. Null when this plan cannot be planned again.</summary>
    public async Task<ReplanViewModel?> FormAsync(int roomId, int userId, CancellationToken token)
    {
        if (await CancelledPlanAsync(roomId, userId, token) is not { CanReplan: true } cancelled) return null;
        var today = PartnerVisibility.AmmanToday();
        var room = await db.Rooms.AsNoTracking().Where(row => row.Id == roomId).Select(row => new
        {
            row.Name, row.StartDate, row.EndDate, row.GatherType, row.YoungestAge,
            People = row.RoomMembers.Count(m => m.Status == "joined" && m.UserId != null)
        }).SingleAsync(token);
        var start = room.StartDate < today ? today : room.StartDate;
        return new ReplanViewModel
        {
            RoomId = roomId, Name = await FreeNameAsync(userId, room.Name), StartDate = start, EndDate = room.EndDate < start.AddDays(3) ? start.AddDays(7) : room.EndDate,
            YoungestAge = room.YoungestAge, GatherType = room.GatherType, People = room.People, Cancelled = cancelled
        };
    }

    /// <summary>"Dinner" becomes "Dinner · new plan", and the plan after that "Dinner · new plan 2".</summary>
    private async Task<string> FreeNameAsync(int hostId, string name)
    {
        var at = name.LastIndexOf(Again, StringComparison.Ordinal);
        if (at > 0) name = name[..at];
        for (var number = 1; ; number++)
        {
            var ending = number == 1 ? Again : $"{Again} {number}";
            var next = name[..Math.Min(name.Length, 100 - ending.Length)].TrimEnd() + ending;
            if (await RoomService.SameNameAsync(db, hostId, next) is null) return next;
        }
    }

    /// <summary>Starts the new Gather. Clicking twice opens the same one.</summary>
    public async Task<(RoomResult Result, int? RoomId)> StartAsync(int roomId, int userId, ReplanViewModel input, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var old = await RoomLock.TakeAsync(db, roomId, token);
        var members = await db.RoomMembers.AsNoTracking().Where(row => row.RoomId == roomId && row.Status == "joined" && row.UserId != null).ToListAsync(token);
        var me = members.SingleOrDefault(row => row.UserId == userId);
        if (old is null || me is null) return (RoomResult.NotFound, null);
        if (me.Role != "manager") return (RoomResult.Forbidden("Only the room manager can start planning again."), null);
        if (await db.Rooms.Where(row => row.ReplacesRoomId == roomId).Select(row => (int?)row.Id).SingleOrDefaultAsync(token) is { } existing)
            return (RoomResult.Ok, existing);
        if (await CancelledPlanAsync(roomId, userId, token) is not { CanReplan: true })
            return (RoomResult.Conflict("This plan still stands, so there is nothing to plan again."), null);
        var isEvent = old.GatherType == "other";
        if (isEvent) input.EndDate = input.StartDate;
        if (input.StartDate is not { } start || input.EndDate is not { } end || end < start || start < PartnerVisibility.AmmanToday())
            return (RoomResult.Invalid(isEvent ? "Choose a date from today." : "Choose dates from today, with the end on or after the start."), null);
        // Guests of a cancelled event are invited again when the new one stands.
        if (isEvent) members = [me];

        var name = (input.Name ?? "").Trim();
        if (name.Length is 0 or > 100) return (RoomResult.Invalid("Give your Gather a name of at most 100 characters."), null);
        if (await RoomService.SameNameAsync(db, userId, name) is not null) return (RoomResult.Invalid(RoomService.NameTaken(name)), null);

        var room = new Room
        {
            JoinCode = JoinCode.New(), CreatedBy = userId, Name = name, GatherType = old.GatherType, Note = old.Note, CoverColor = old.CoverColor,
            CityId = old.CityId, Region = old.Region, Area = old.Area, StartDate = start, EndDate = end, Stage = isEvent ? "setup" : "prefs",   // a group is complete, and its answers are waiting
            OccasionId = old.OccasionId, EventBudget = old.EventBudget, GuestCount = old.GuestCount, EventTime = old.EventTime, PlanningStage = old.PlanningStage, Support = old.Support,
            WantsGuide = old.GatherType == "tourism", YoungestAge = old.GatherType == "activity" ? input.YoungestAge : null, ReplacesRoomId = old.Id
        };
        var now = DateTime.UtcNow;
        var answers = await db.Preferences.AsNoTracking().Include(row => row.PreferenceSlots).Include(row => row.PreferenceChoices).Include(row => row.PreferenceWishes)
            .Where(row => row.Member.RoomId == roomId && row.Member.Status == "joined").AsSplitQuery().ToDictionaryAsync(row => row.MemberId, token);
        foreach (var member in members)
        {
            var copy = new RoomMember
            {
                UserId = member.UserId, Role = member.UserId == userId ? "manager" : "member", Status = "joined", InvitedBy = member.UserId == userId ? null : userId,
                CreatedAt = now, JoinedAt = now
            };
            if (answers.TryGetValue(member.Id, out var answer)) copy.Preference = Draft(answer, start, end, now);
            room.RoomMembers.Add(copy);
            if (member.UserId != userId)
                db.Notifications.Add(new Notification
                {
                    UserId = member.UserId!.Value, ActorId = userId, Kind = "nudge", Room = room, Title = "Your group is planning again",
                    Detail = $"{(name.Length > 60 ? name[..60] + "…" : name)} · check your answers and send them"
                });
        }
        db.Rooms.Add(room);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return (RoomResult.Ok, room.Id);
    }

    private static List<(DateOnly Day, PreferenceSlot Slot)> MoveDays(List<PreferenceSlot> slots, DateOnly start, DateOnly end)
    {
        var kept = slots.Where(slot => slot.AvailableOn >= start && slot.AvailableOn <= end).Select(slot => (Day: slot.AvailableOn, Slot: slot)).ToList();
        foreach (var slot in slots.Where(slot => slot.AvailableOn < start || slot.AvailableOn > end).OrderBy(slot => slot.AvailableOn))
        {
            var day = start.AddDays(((int)slot.AvailableOn.DayOfWeek - (int)start.DayOfWeek + 7) % 7);
            while (day <= end && kept.Any(other => other.Day == day)) day = day.AddDays(7);
            if (day <= end) kept.Add((day, slot));
        }
        return kept.OrderBy(slot => slot.Day).ToList();
    }

    /// <summary>The same answers, not submitted, so each member looks at them again. A free day outside the new dates moves to the same weekday inside them.</summary>
    private static Preference Draft(Preference from, DateOnly start, DateOnly end, DateTime now) => new()
    {
        Budget = from.Budget, Area = from.Area, Region = from.Region, OriginLatitude = from.OriginLatitude, OriginLongitude = from.OriginLongitude,
        MaxDistance = from.MaxDistance, DistanceUnit = from.DistanceUnit, Details = from.Details, Limits = from.Limits,
        NeedsStepFree = from.NeedsStepFree, Wishes = from.Wishes, WishChecked = from.WishChecked, WishFocus = from.WishFocus, SubmittedAt = null, UpdatedAt = now,
        PreferenceSlots = MoveDays([.. from.PreferenceSlots], start, end)
            .Select(slot => new PreferenceSlot { AvailableOn = slot.Day, FromHour = slot.Slot.FromHour, ToHour = slot.Slot.ToHour }).ToList(),
        PreferenceChoices = from.PreferenceChoices.Select(choice => new PreferenceChoice { OptionId = choice.OptionId }).ToList(),
        PreferenceWishes = from.PreferenceWishes.Select(wish => new PreferenceWish { TagId = wish.TagId, Wanted = wish.Wanted, FromText = wish.FromText }).ToList()
    };
}
