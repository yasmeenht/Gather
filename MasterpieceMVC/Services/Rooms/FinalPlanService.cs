using System.Globalization;
using MasterpieceMVC.Data;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>Persists the winning plan and moves the room to final.</summary>
public class FinalPlanService(GatherDbContext db, RoomQueryService rooms, VotingService voting)
{
    private static readonly TimeZoneInfo Amman = TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman");

    public static (DateOnly? Date, TimeOnly? Time, string? Error) ResolveSchedule(
        LockPlanRequest request, ActivitySession? session, IReadOnlyList<IReadOnlyList<FreeSlot>> memberSlots)
    {
        if (session is null) return (request.Date, request.Time, null);

        if (request.Date is DateOnly chosen && chosen != session.SessionDate)
        {
            var day = session.SessionDate.ToString("ddd d MMM", CultureInfo.InvariantCulture);
            var time = session.StartTime.ToString("HH:mm", CultureInfo.InvariantCulture);
            return (null, null, $"This activity runs on {day} at {time}. Choose that date or another option.");
        }

        if (!RuleScorer.IsOnSharedFreeDay(session.SessionDate, memberSlots))
            return (null, null, "Not everyone is free on this activity's date. The saved plan cannot be locked.");

        if (session.Activity is { } activity &&
            !SharedAvailability.Covers(memberSlots, session.SessionDate, session.StartTime, activity.DurationMinutes))
            return (null, null, "The full session must fit everyone's available hours.");

        return (session.SessionDate, session.StartTime, null);
    }

    public async Task<RoomResult> LockAsync(
        int roomId, int userId, LockPlanRequest request, CancellationToken cancellationToken = default)
    {
        var access = await rooms.FindForMemberAsync(roomId, userId);
        if (access is null || access.MyStatus != "joined") return RoomResult.NotFound;
        if (!access.IsManager) return RoomResult.Forbidden("Only the room manager can lock the plan.");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            // Share the voting lock so a reset cannot replace the round while its winner is being saved.
            var round = await voting.LockLatestRoundAsync(roomId, cancellationToken);
            var room = await RoomLock.TakeAsync(db, roomId, cancellationToken);
            if (room is null) return RoomResult.NotFound;
            var currentAccess = await rooms.FindForMemberAsync(roomId, userId);
            if (currentAccess is null || currentAccess.MyStatus != "joined") return RoomResult.NotFound;
            if (!currentAccess.IsManager) return RoomResult.Forbidden("Only the room manager can lock the plan.");
            if (room.Moderation != "active") return RoomResult.Invalid("This room is suspended.");
            if (room.GatherType == "other") return RoomResult.Invalid("Accept an event offer to lock this plan.");
            if (room.Stage is "final" or "done") return RoomResult.Ok;
            if (!RoomStageGuard.CanMove(room.Stage, "final")) return RoomResult.Invalid("Finish voting first.");

            var winnerId = round is null
                ? null
                : await voting.FindWinnerAsync(roomId, request.RecommendationId, cancellationToken);
            if (winnerId is null)
                return RoomResult.Invalid("Everyone must vote, and any tie must be settled first.");

            var plan = await db.Recommendations.Include(r => r.Departure).Include(r => r.Session).ThenInclude(s => s!.Activity)
                .FirstOrDefaultAsync(r => r.Id == winnerId && r.RoomId == roomId, cancellationToken);
            if (plan is null) return RoomResult.Conflict("The winning recommendation changed. Reload and try again.");

            if (room.GatherType == "activity" && plan.Session is null)
                return RoomResult.Invalid("This activity session is no longer available. The saved plan cannot be locked.");

            IReadOnlyList<IReadOnlyList<FreeSlot>> memberSlots = [];
            if (plan.Session is not null)
            {
                if (!RecommendationService.MatchesSavedSession(plan.RuleScores, plan.Session.SessionDate,
                    plan.Session.StartTime, plan.Session.Activity.DurationMinutes))
                    return RoomResult.Conflict("The saved session schedule has changed. The plan cannot be locked.");

                // Start with members so missing or unsubmitted preferences yield an empty slot list.
                var availability = await db.RoomMembers.AsNoTracking()
                    .Where(m => m.RoomId == roomId && m.Status == "joined")
                    .Select(m => new
                    {
                        Slots = m.Preference!.PreferenceSlots
                            .Where(s => s.Preference.SubmittedAt != null && s.AvailableOn == plan.Session.SessionDate)
                            .Select(s => new FreeSlot(s.AvailableOn, s.FromHour, s.ToHour)).ToList()
                    })
                    .ToListAsync(cancellationToken);
                memberSlots = availability.Select(m => m.Slots).ToList();
            }

            var (date, time, error) = ResolveSchedule(request, plan.Session, memberSlots);
            if (error is not null) return RoomResult.Invalid(error);
            // A fixed date of a tour is not the group's to choose.
            if (plan.Departure is { } departure) (date, time) = (departure.StartsOn, departure.StartTime);
            if (date is null || time is null) return RoomResult.Invalid("Pick a date and a time.");
            if (date < room.StartDate || date > room.EndDate)
                return RoomResult.Invalid("Pick a day inside the room's dates.");

            if (await new CandidateService(db).LockProblemAsync(roomId, plan.PartnerId, plan.PlaceId,
                plan.SessionId, date.Value, time.Value, plan.RuleScores, cancellationToken, plan.TourId, plan.DepartureId) is { } problem)
                return RoomResult.Invalid(problem);

            plan.IsFinal = true;
            plan.PlannedDate = date;
            plan.PlannedTime = time;
            plan.LockedBy = userId;
            plan.LockedAt = DateTime.UtcNow;
            room.Stage = "final";

            var recipients = await db.RoomMembers
                .Where(m => m.RoomId == roomId && m.Status == "joined" && m.UserId != null && m.UserId != userId)
                .Select(m => m.UserId!.Value)
                .Distinct()
                .ToListAsync(cancellationToken);
            db.Notifications.AddRange(recipients.Select(recipient => new Notification
            {
                UserId = recipient,
                ActorId = userId,
                Kind = "plan_locked",
                RoomId = roomId,
                Title = "The final plan is locked",
                Detail = room.Name
            }));

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return RoomResult.Ok;
        }
        catch (DbUpdateException exception) when (exception is DbUpdateConcurrencyException ||
            exception.InnerException?.Message.Contains("UX_recommendations_one_final", StringComparison.OrdinalIgnoreCase) == true)
        {
            await transaction.RollbackAsync(cancellationToken);
        }

        return await db.Rooms.AsNoTracking().AnyAsync(
            r => r.Id == roomId && (r.Stage == "final" || r.Stage == "done"), cancellationToken)
            ? RoomResult.Ok
            : RoomResult.Conflict("Someone else changed this room. Reload and try again.");
    }

    public async Task<RoomResult> CompleteAsync(int roomId, int userId, CancellationToken cancellationToken = default)
    {
        var access = await rooms.FindForMemberAsync(roomId, userId);
        if (access is null || access.MyStatus != "joined") return RoomResult.NotFound;
        if (!access.IsManager) return RoomResult.Forbidden("Only the room manager can complete the plan.");

        var room = await db.Rooms.Include(r => r.Album)
            .FirstOrDefaultAsync(r => r.Id == roomId, cancellationToken);
        if (room is null) return RoomResult.NotFound;
        if (room.Stage == "done") return RoomResult.Ok;
        if (room.Moderation != "active") return RoomResult.Invalid("This room is suspended.");
        if (!RoomStageGuard.CanMove(room.Stage, "done")) return RoomResult.Invalid("Lock the plan first.");

        var plannedDate = room.GatherType == "other"
            ? await db.PartnerRequests.Where(row => row.RoomId == roomId && row.Intent == "reservation" &&
                    row.Status == "confirmed" && row.OfferVersion != null)
                .Select(row => row.OfferDate).SingleOrDefaultAsync(cancellationToken)
            : await db.Recommendations.Where(row => row.RoomId == roomId && row.IsFinal)
                .Select(row => row.PlannedDate).SingleOrDefaultAsync(cancellationToken);
        if (plannedDate is null) return RoomResult.Invalid("Lock the plan first.");

        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, Amman));
        if (today < plannedDate) return RoomResult.Invalid("You can complete it on or after the planned day.");

        room.Stage = "done";
        room.CompletedAt = now;
        if (room.Album is null)
            db.Albums.Add(new Album { RoomId = roomId, Title = room.Name });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return RoomResult.Ok;
        }
        catch (DbUpdateException exception) when (exception is DbUpdateConcurrencyException ||
            exception.InnerException?.Message.Contains("IX_albums_room_id", StringComparison.OrdinalIgnoreCase) == true)
        {
            return await db.Rooms.AsNoTracking().AnyAsync(r => r.Id == roomId && r.Stage == "done", cancellationToken)
                ? RoomResult.Ok
                : RoomResult.Conflict("Someone else changed this room. Reload and try again.");
        }
    }
}
