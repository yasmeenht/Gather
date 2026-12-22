using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Dtos.Requests;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Rooms;
using MasterpieceMVC.Services.Accounts;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Requests;

public sealed class ConversationService(GatherDbContext db)
{
    // A room membership can outlive a promotion. Only current participants can use the group side.
    private IQueryable<RoomMember> Participants()
    {
        var admins = AccountRoles.AdministratorIds(db);
        return db.RoomMembers.Where(m => m.Status == "joined" && m.Role != "guest" &&
            m.UserId != null && !admins.Contains(m.UserId.Value));
    }

    public Task<bool> IsJoinedAsync(int roomId, int userId, CancellationToken token) =>
        Participants().AnyAsync(row => row.RoomId == roomId && row.UserId == userId, token);

    public async Task<IReadOnlyList<ConversationThreadDto>?> ThreadsAsync(int? roomId, int userId, CancellationToken token)
    {
        if (roomId.HasValue && !await IsJoinedAsync(roomId.Value, userId, token)) return null;
        var participants = Participants();
        var rows = await db.PartnerRequests.AsNoTracking()
            .Where(row => (roomId == null || row.RoomId == roomId) &&
                participants.Any(member => member.RoomId == row.RoomId && member.UserId == userId))
            .OrderByDescending(row => row.UpdatedAt).ThenByDescending(row => row.Id)
            .Select(row => new
            {
                row.Id, row.RoomId, Partner = row.Partner.Name, Room = row.Room.Name, row.Room.GatherType,
                row.Status, row.RequestedDate, row.RequestedTime, row.GroupSize, row.TotalBudget, row.Note,
                Occasion = row.Room.Occasion == null ? null : row.Room.Occasion.Name,
                Place = row.GuidePlace == null ? row.Partner.Name : row.GuidePlace.Place.Name,
                OfferReady = row.Intent == "brief" && row.OfferTotal != null
            }).ToListAsync(token);

        return rows.Select(row => new ConversationThreadDto(row.Id, row.Partner, row.Room, row.RoomId,
            row.Status switch { "in_progress" => "In progress", "confirmed" => "Confirmed", "declined" => "Declined", _ => "New" },
            row.RequestedDate, row.RequestedTime?.ToString("HH:mm"), row.GroupSize, row.GatherType == "other" ? row.TotalBudget : null, row.Note,
            row.Occasion ?? (row.GatherType switch { "activity" => "Group activity", "tourism" => "Group trip", _ => "Group meal" }),
            row.Place, row.OfferReady)).ToList();
    }

    public async Task<ConversationDto?> OpenAsync(int requestId, int userId, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var access = await AccessAsync(requestId, userId, token);
        if (access is null) return null;

        var now = DateTime.UtcNow;
        await db.RequestMessages.Where(row => row.RequestId == requestId && row.Side != access.Side && row.ReadAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ReadAt, now), token);
        await db.Notifications.Where(row => row.RequestId == requestId && row.UserId == userId &&
                row.Kind == "reply" && row.ReadAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ReadAt, now), token);

        var messages = await db.RequestMessages.AsNoTracking().Where(row => row.RequestId == requestId)
            .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id)
            .Select(row => new ConversationMessageDto(row.Id, row.Side, row.Body, row.CreatedAt, row.ReadAt, row.OfferVersion))
            .ToListAsync(token);
        await transaction.CommitAsync(token);
        var versions = messages.Where(row => row.OfferVersion.HasValue).Select(row => row.OfferVersion!.Value).Distinct().ToArray();
        if (versions.Length == 0) return new ConversationDto(access.Side, messages);
        var lines = await db.OfferItems.AsNoTracking().Where(row => row.RequestId == requestId && versions.Contains(row.Version))
            .OrderBy(row => row.Id)
            .Select(row => new { row.Version, Line = new EventOfferLineDto(row.Id, row.Kind, row.SourceId, row.Label,
                row.UnitPrice, row.Unit, row.Quantity, row.Note, row.LineTotal) }).ToListAsync(token);
        var byVersion = lines.ToLookup(row => row.Version, row => row.Line);
        return new ConversationDto(access.Side, messages.Select(row => row.OfferVersion is int version
            ? row with { OfferLines = byVersion[version].ToList() } : row).ToList());
    }

    public async Task<RoomResult> SendAsync(int requestId, int userId, string body, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var access = await AccessAsync(requestId, userId, token);
        if (access is null) return RoomResult.NotFound;
        var text = body.Trim();
        if (text.Length is < 1 or > 1000) return RoomResult.Invalid("Enter a message between 1 and 1000 characters.");

        db.RequestMessages.Add(new RequestMessage { RequestId = requestId, SenderId = userId, Side = access.Side, Body = text });
        var recipients = access.Side == "group" ? [access.OwnerId] :
            await Participants().Where(row => row.RoomId == access.RoomId)
                .Select(row => row.UserId!.Value).Distinct().ToListAsync(token);
        db.Notifications.AddRange(recipients.Where(recipient => recipient != userId).Select(recipient => new Notification
        {
            UserId = recipient, ActorId = userId, Kind = "reply", RequestId = requestId, RoomId = access.RoomId,
            PartnerId = access.Side == "group" ? access.PartnerId : null, Title = "New reply", Detail = access.RoomName
        }));

        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return RoomResult.Ok;
    }

    // Opening and sending share a request lock, so a reply cannot arrive between reading and marking its notice.
    private Task<ThreadAccess?> AccessAsync(int requestId, int userId, CancellationToken token)
    {
        var participants = Participants();
        return db.PartnerRequests.FromSql($"SELECT * FROM partner_requests WITH (UPDLOCK) WHERE id = {requestId}")
            .Where(row => row.Partner.OwnerId == userId ||
                participants.Any(member => member.RoomId == row.RoomId && member.UserId == userId))
            .Select(row => new ThreadAccess(row.Partner.OwnerId == userId ? "partner" : "group",
                row.Partner.OwnerId, row.PartnerId, row.RoomId, row.Room.Name)).SingleOrDefaultAsync(token);
    }

    private sealed record ThreadAccess(string Side, int OwnerId, int PartnerId, int RoomId, string RoomName);
}
