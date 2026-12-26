using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Events;

/// <summary>
/// Tells open pages that something changed. It carries no content: the page then asks the server again, with the usual access check.
/// When a message is lost, the page still finds the change with its own regular check.
/// </summary>
public sealed class StudioSignal(IHubContext<StudioHub>? hub = null, ILogger<StudioSignal>? logger = null)
{
    public async Task ChangedAsync(int requestId, int roomId)
    {
        if (hub is null) return;
        try
        {
            await hub.Clients.Groups(StudioHub.Studio(requestId), StudioHub.Event(roomId)).SendAsync("changed");
        }
        catch (Exception error)
        {
            // The change itself is saved already.
            logger?.LogWarning(error, "The live update of request {RequestId} was not sent.", requestId);
        }
    }
}

[Authorize]
public sealed class StudioHub(GatherDbContext db) : Hub
{
    internal static string Studio(int requestId) => "studio-" + requestId;
    internal static string Event(int roomId) => "event-" + roomId;

    /// <summary>One studio, for its customer and its organiser only.</summary>
    public async Task WatchStudio(int requestId)
    {
        if (await MayWatchAsync(requestId, null)) await Groups.AddToGroupAsync(Context.ConnectionId, Studio(requestId));
    }

    /// <summary>All studios of one event, for the customer's overview.</summary>
    public async Task WatchEvent(int roomId)
    {
        if (await MayWatchAsync(null, roomId)) await Groups.AddToGroupAsync(Context.ConnectionId, Event(roomId));
    }

    private async Task<bool> MayWatchAsync(int? requestId, int? roomId)
    {
        if (!int.TryParse(Context.UserIdentifier, out var userId) || await AccountRoles.IsAdministratorAsync(db, userId)) return false;
        if (roomId is { } room) return await StudioService.IsCustomerAsync(db, room, userId, Context.ConnectionAborted);
        var request = await db.PartnerRequests.AsNoTracking().Where(row => row.Id == requestId && row.Partner.PartnerType == "events")
            .Select(row => new { row.RoomId, row.Partner.OwnerId }).SingleOrDefaultAsync(Context.ConnectionAborted);
        return request is not null && (request.OwnerId == userId || await StudioService.IsCustomerAsync(db, request.RoomId, userId, Context.ConnectionAborted));
    }
}
