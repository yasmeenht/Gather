using MasterpieceMVC.Data;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Requests;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Requests;

public sealed class NotificationService(GatherDbContext db)
{
    public async Task<IReadOnlyList<BellNotificationDto>> ListAsync(int userId, CancellationToken token)
    {
        var rows = await db.Notifications.AsNoTracking().Where(row => row.UserId == userId)
            .OrderBy(row => row.ReadAt != null).ThenByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id)
            .Take(20).Select(row => new { row.Id, row.Title, row.Detail, row.Kind, row.CreatedAt, row.ReadAt,
                row.RoomId, row.RequestId, row.PartnerId, row.ActorId, ActorName = row.Actor == null ? null : row.Actor.FullName }).ToListAsync(token);
        return rows.Select(row => new BellNotificationDto(row.Id, row.Title, row.Detail, row.Kind,
            row.CreatedAt, row.ReadAt, Link(row.Kind, row.RoomId, row.RequestId, row.PartnerId), row.ActorName, (row.ActorId ?? 0) % 6)).ToList();
    }

    public Task<int> CountAsync(int userId, CancellationToken token) =>
        db.Notifications.CountAsync(row => row.UserId == userId && row.ReadAt == null, token);

    public async Task<bool> ReadAsync(int userId, int? id, CancellationToken token)
    {
        var owned = db.Notifications.Where(row => row.UserId == userId && (id == null || row.Id == id));
        if (id.HasValue && !await owned.AnyAsync(token)) return false;
        var now = DateTime.UtcNow;
        await owned.Where(row => row.ReadAt == null).ExecuteUpdateAsync(update => update.SetProperty(row => row.ReadAt, now), token);
        return true;
    }

    private static string? Link(string kind, int? roomId, int? requestId, int? partnerId)
    {
        if (partnerId.HasValue)
            return "/pages/partners/partners.html?workspace=true" + (requestId.HasValue ? $"&request={requestId}" : "");
        if (roomId.HasValue && kind == "your_turn")
            return PageLinks.Recommendations(roomId.Value.ToString());
        if (roomId.HasValue && requestId.HasValue)
            return $"{PageLinks.Messages(roomId.Value.ToString())}?request={requestId}";
        return roomId.HasValue ? PageLinks.Room(roomId.Value.ToString()) : null;
    }
}
