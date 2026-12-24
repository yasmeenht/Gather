using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Rooms;

namespace MasterpieceMVC.Services.Matching;

/// <summary>C09: compromise options when the group is stuck. Read-only: it never changes anyone's answers.</summary>
public sealed class CompromiseService(RoomQueryService rooms, CandidateService candidates, CompromiseWriter writer)
{
    public enum Access { Ok, NotFound, Forbidden }

    public async Task<(Access Access, CompromiseDto? Result)> ForManagerAsync(int roomId, int userId, CancellationToken token = default)
    {
        var room = await rooms.FindForMemberAsync(roomId, userId);
        if (room is null || room.MyStatus != "joined") return (Access.NotFound, null);
        if (!room.IsManager) return (Access.Forbidden, null);

        var funnel = await candidates.FunnelAsync(roomId, token);
        if (funnel is null || funnel.Set.Group.Facts.Members.Count == 0) return (Access.Ok, new CompromiseDto([], "none"));
        return (Access.Ok, await writer.WriteAsync(ConflictFinder.Find(funnel), token));
    }
}
