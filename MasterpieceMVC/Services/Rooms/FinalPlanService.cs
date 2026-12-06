using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Dtos.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>Persists the winning plan and moves the room to final.</summary>
public class FinalPlanService(GatherDbContext db, RoomQueryService rooms, VotingService voting)
{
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
            var room = await db.Rooms.FirstOrDefaultAsync(r => r.Id == roomId, cancellationToken);
            if (room is null) return RoomResult.NotFound;
            if (room.Moderation != "active") return RoomResult.Invalid("This room is suspended.");
            if (room.Stage is "final" or "done") return RoomResult.Ok;
            if (!RoomStageGuard.CanMove(room.Stage, "final")) return RoomResult.Invalid("Finish voting first.");

            var winnerId = round is null
                ? null
                : await voting.FindWinnerAsync(roomId, request.RecommendationId, cancellationToken);
            if (winnerId is null)
                return RoomResult.Invalid("Everyone must vote, and any tie must be settled first.");

            var plan = await db.Recommendations.Include(r => r.Session)
                .FirstOrDefaultAsync(r => r.Id == winnerId && r.RoomId == roomId, cancellationToken);
            if (plan is null) return RoomResult.Conflict("The winning recommendation changed. Reload and try again.");

            var date = plan.Session?.SessionDate ?? request.Date;
            var time = plan.Session?.StartTime ?? request.Time;
            if (date is null || time is null) return RoomResult.Invalid("Pick a date and a time.");
            if (date < room.StartDate || date > room.EndDate)
                return RoomResult.Invalid("Pick a day inside the room's dates.");

            plan.IsFinal = true;
            plan.PlannedDate = date;
            plan.PlannedTime = time;
            plan.LockedBy = userId;
            plan.LockedAt = DateTime.UtcNow;
            room.Stage = "final";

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
}
