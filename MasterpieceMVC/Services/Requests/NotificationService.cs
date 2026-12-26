using MasterpieceMVC.Data;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Requests;
using MasterpieceMVC.Models.ViewModels.Partners;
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

    /// <summary>The notifications about one business, for the partner portal.</summary>
    public async Task<NoticesViewModel> PartnerPageAsync(int userId, int partnerId, int page, CancellationToken token)
    {
        const int size = 20;
        var mine = db.Notifications.AsNoTracking().Where(row => row.UserId == userId && row.PartnerId == partnerId);
        var pages = Math.Max(1, (await mine.CountAsync(token) + size - 1) / size);
        page = Math.Clamp(page, 1, pages);
        var rows = await mine.OrderByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id).Skip((page - 1) * size).Take(size)
            .Select(row => new { row.Id, row.Title, row.Detail, row.Kind, row.CreatedAt, row.ReadAt, row.RequestId, Actor = row.Actor == null ? null : row.Actor.FullName })
            .ToListAsync(token);
        return new(rows.Select(row => new BellNotificationDto(row.Id, row.Title, row.Detail, row.Kind, row.CreatedAt, row.ReadAt,
            Link(row.Kind, null, row.RequestId, partnerId), row.Actor, 0)).ToList(), await mine.CountAsync(row => row.ReadAt == null, token), page, pages);
    }

    public Task ReadAllOfPartnerAsync(int userId, int partnerId, CancellationToken token) =>
        db.Notifications.Where(row => row.UserId == userId && row.PartnerId == partnerId && row.ReadAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ReadAt, DateTime.UtcNow), token);

    public async Task<string?> LinkAsync(int userId, int id, CancellationToken token) =>
        await db.Notifications.AsNoTracking().Where(row => row.Id == id && row.UserId == userId)
            .Select(row => new { row.Kind, row.RoomId, row.RequestId, row.PartnerId }).SingleOrDefaultAsync(token) is { } row
            ? Link(row.Kind, row.RoomId, row.RequestId, row.PartnerId) : null;

    private static string? Link(string kind, int? roomId, int? requestId, int? partnerId)
    {
        if (kind == "offer" && requestId.HasValue) return PageLinks.Studio(requestId.Value);
        if (partnerId.HasValue)
            return requestId.HasValue ? $"/Workspace/Conversation/{requestId}" : "/Workspace";
        if (roomId.HasValue && kind == "your_turn")
            return PageLinks.Recommendations(roomId.Value.ToString());
        if (roomId.HasValue && requestId.HasValue)
            return $"{PageLinks.Messages(roomId.Value.ToString())}?request={requestId}";
        return roomId.HasValue ? PageLinks.Room(roomId.Value.ToString()) : null;
    }
}
