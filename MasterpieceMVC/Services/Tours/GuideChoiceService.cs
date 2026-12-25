using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Tours;

/// <summary>
/// A trip looks for guided tours. Only when none fits may the manager choose to look at places without a guide.
/// The room keeps who chose it and when, and everyone is told. Until matching starts, the manager can change it back.
/// </summary>
public sealed class GuideChoiceService(GatherDbContext db, CandidateService candidates)
{
    public async Task<RoomResult> ChangeAsync(int roomId, int userId, bool guided, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var room = await RoomLock.TakeAsync(db, roomId, token);
        var members = await db.RoomMembers.AsNoTracking().Where(row => row.RoomId == roomId && row.Status == "joined" && row.UserId != null && row.Role != "guest")
            .Select(row => new { UserId = row.UserId!.Value, row.Role, row.User!.FullName }).ToListAsync(token);
        if (room is null || room.GatherType != "tourism" || members.SingleOrDefault(row => row.UserId == userId) is not { } me) return RoomResult.NotFound;
        if (me.Role != "manager") return RoomResult.Forbidden("Only the room manager can decide this.");
        if (room.Moderation != "active") return RoomResult.Invalid("This room is suspended.");
        if (room.WantsGuide == guided) return RoomResult.Ok;
        if (room.Stage is not ("setup" or "prefs" or "recs") || await db.Recommendations.AnyAsync(row => row.RoomId == roomId, token))
            return RoomResult.Conflict("The options of this trip are already saved, so this can no longer change.");

        if (!guided)
        {
            // Tours come first. The guide requirement is given up only while there is really nothing to choose from.
            if (await candidates.FindAsync(roomId, token) is not { Group.Guided: true } set || await WaitingAsync(roomId, token))
                return RoomResult.Conflict("Gather looks for guided tours first, once everyone has sent their answers.");
            if (set.Candidates.Count > 0) return RoomResult.Conflict("A guided tour fits your group now. Find the top 3 to see it.");
        }
        room.WantsGuide = guided;
        room.SelfGuidedBy = guided ? null : userId;
        room.SelfGuidedAt = guided ? null : DateTime.UtcNow;
        db.Notifications.AddRange(members.Where(row => row.UserId != userId).Select(row => new Notification
        {
            UserId = row.UserId, ActorId = userId, RoomId = roomId, Kind = "nudge",
            Title = guided ? "Your trip looks for a guided tour again" : "Your trip continues without a guide",
            Detail = guided ? room.Name : $"{room.Name} · no guided tour fitted, so {me.FullName.Split(' ')[0]} chose places you visit on your own"
        }));
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return RoomResult.Ok;
    }

    private Task<bool> WaitingAsync(int roomId, CancellationToken token) => db.RoomMembers.AnyAsync(row => row.RoomId == roomId && row.Role != "guest" &&
        (row.Status == "invited" || row.Status == "joined" && (row.Preference == null || row.Preference.SubmittedAt == null)), token);
}
