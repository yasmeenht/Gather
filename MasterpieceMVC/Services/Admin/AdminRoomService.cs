using MasterpieceMVC.Services.Accounts;
using System.Globalization;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Admin;

public class AdminRoomService(GatherDbContext db)
{
    public async Task<AdminPage<AdminRoomRow>> ListAsync(string? q, string? status, DateOnly? from,
        int page, int size, CancellationToken ct)
    {
        var rooms = db.Rooms.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            rooms = rooms.Where(room => room.Name.Contains(term) || room.CreatedByUser.FullName.Contains(term));
        }

        var filter = status?.Trim().ToLowerInvariant();
        rooms = filter switch
        {
            "flagged" => rooms.Where(room => room.Reports.Any(report => report.Status == "open")),
            "active" or "suspended" => rooms.Where(room => room.Moderation == filter),
            _ => rooms
        };
        if (from is { } date)
        {
            var start = date.ToDateTime(TimeOnly.MinValue);
            rooms = rooms.Where(room => room.CreatedAt >= start);
        }

        var paging = await AdminPaging.CountAsync(rooms, page, size, ct);
        var rows = await ReadAsync(rooms.OrderByDescending(room => room.CreatedAt).ThenBy(room => room.Id)
            .Skip((paging.Page - 1) * paging.Size).Take(paging.Size), ct);
        return new(paging.Total, paging.Page, paging.Size, rows);
    }

    public async Task<AdminRoomRow?> FindAsync(int id, CancellationToken ct) =>
        (await ReadAsync(db.Rooms.AsNoTracking().Where(room => room.Id == id), ct)).SingleOrDefault();

    // Only facts about the room. Messages, preferences and plans are never read here.
    private static async Task<List<AdminRoomRow>> ReadAsync(IQueryable<Room> rooms, CancellationToken ct)
    {
        var records = await rooms.Select(room => new
        {
            room.Id, room.Name, room.GatherType, room.CreatedAt, room.Moderation,
            Creator = room.CreatedByUser.FullName,
            Members = room.RoomMembers.Count(member => member.Status == "joined")
        }).ToListAsync(ct);
        return records.Select(room => new AdminRoomRow(room.Id, room.Name, room.GatherType,
            room.CreatedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), AdminPaging.Label(room.Moderation),
            room.Creator, Math.Max(1, room.Members))).ToList();
    }

    public async Task<AdminDecision> ModerateAsync(int id, AdminStatusInput input, int actor, CancellationToken ct)
    {
        if (!await AccountRoles.IsActiveAdministratorAsync(db, actor, ct)) return new(403);
        var status = input.Status?.Trim().ToLowerInvariant();
        if (status is not ("active" or "suspended")) return new(400, "Choose a valid room status.");
        var reason = input.Reason?.Trim();
        if (status == "suspended" && (string.IsNullOrEmpty(reason) || reason.Length > 300))
            return new(400, "Enter a reason of 1 to 300 characters.");

        var room = await db.Rooms.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (room is null) return new(404);
        room.Moderation = status;
        room.ModerationReason = status == "active" ? null : reason;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(409, "Someone else changed this room. Reload and try again.");
        }
        return new(204);
    }
}
