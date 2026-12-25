using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Requests;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Partners;

/// <summary>A partner cancels or moves something groups count on: their live requests end, and every member hears about it once.</summary>
public static class GroupNews
{
    public static async Task TellAsync(GatherDbContext db, Partner partner, List<PartnerRequest> requests, IReadOnlyCollection<int> planned,
        string title, string words, string when, CancellationToken token)
    {
        var now = DateTime.UtcNow;
        foreach (var request in requests)
        {
            request.MoveTo(request.Status == RequestStatus.Confirmed ? RequestStatus.Cancelled : RequestStatus.Declined, partner.OwnerId, "partner", now, words);
            db.RequestMessages.Add(new RequestMessage { RequestId = request.Id, SenderId = partner.OwnerId, Side = "partner", Body = words });
        }

        var rooms = requests.Select(row => row.RoomId).Union(planned).ToList();
        var members = await db.RoomMembers.Where(row => rooms.Contains(row.RoomId) && row.Status == "joined" && row.UserId != null)
            .Select(row => new { row.RoomId, UserId = row.UserId!.Value }).Distinct().ToListAsync(token);
        foreach (var member in members)
            db.Notifications.Add(new Notification
            {
                UserId = member.UserId, ActorId = partner.OwnerId, Kind = "request_status", RoomId = member.RoomId,
                RequestId = requests.FirstOrDefault(row => row.RoomId == member.RoomId)?.Id, Title = title, Detail = $"{partner.Name} · {when}"
            });
    }
}
