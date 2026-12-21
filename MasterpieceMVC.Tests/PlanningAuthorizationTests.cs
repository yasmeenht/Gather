using MasterpieceMVC.Models.Dtos.Rooms;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

public class PlanningAuthorizationTests
{
    private static void Denied(IActionResult? response, int status = 404) =>
        Assert.Equal(status, Assert.IsAssignableFrom<ObjectResult>(response).StatusCode);

    [Fact]
    public async Task PendingInviteeCanReadInvitationButCannotReadOrChangePlanningData()
    {
        using var s = new PlanningScenario(pending: true);
        await s.SubmitAsync(Manager, Member);
        var api = s.As(Third);
        int id = s.Room.Id;
        var payload = await api.Get(default);
        var invitation = Assert.IsType<PendingRoomDto>(Assert.Single(payload.Rooms));
        Assert.Equal(2, invitation.MemberCount);
        Assert.Single(payload.People);
        Denied((await api.Preferences(id, default)).Result);
        Denied(await api.SavePreferences(id, Answer(), default));
        Denied((await api.Recommendations(id, default)).Result);
        Denied(await api.GenerateRecommendations(id, new(Generate: true), default));
        Denied((await api.Voting(id, default)).Result);
        Denied(await api.OpenVoting(id, default));
        Denied(await api.CastVote(id, new(1), default));
        Denied(await api.Revote(id, default));
        Denied(await api.ResetVoting(id, default));
        Denied(await api.LockPlan(id, new(1, Day, null), default));
        Denied(await api.CompletePlan(id, default));
        Denied(await api.Reservations(id, default));
        Denied(await api.Reserve(id, new(1, Day, new TimeOnly(12, 0), 3, null, null, null, null), default));
        Denied((await api.Contacts(id, default)).Result);
        Assert.Equal(2, await s.Db.Preferences.CountAsync());
        Assert.False(await s.Db.Recommendations.AnyAsync());
        Assert.False(await s.Db.VoteRounds.AnyAsync());
    }

    [Fact]
    public async Task JoinedMemberCannotManageInvitationsEvenWithKnownMembershipIds()
    {
        using var s = new PlanningScenario(pending: true);
        int id = s.Room.Id;
        int target = await s.Db.RoomMembers.Where(m => m.UserId == Third).Select(m => m.Id).SingleAsync();
        var api = s.As(Member);
        Denied((await api.Contacts(id, default)).Result);
        Denied(await api.InviteEmail(id, new("invite@example.test")), 403);
        Denied(await api.InviteUser(id, new(9)), 403);
        Denied(await api.Revoke(id, target), 403);
        Denied(await api.Remove(id, target), 403);
        Denied(await api.RotateCode(id), 403);
        Denied(await api.Remind(id, target, default), 403);
        Denied(await api.ContinueWithoutPending(id, default), 403);
        Assert.Equal(s.Room.JoinCode, await s.Db.Rooms.Select(r => r.JoinCode).SingleAsync());
        Assert.Equal(3, await s.Db.RoomMembers.CountAsync());
        Assert.Equal("invited", (await s.Db.RoomMembers.AsNoTracking().SingleAsync(m => m.Id == target)).Status);
        Assert.IsType<NoContentResult>(await s.As(Manager).Revoke(id, target));
        Assert.Equal("revoked", (await s.Db.RoomMembers.AsNoTracking().SingleAsync(m => m.Id == target)).Status);
    }
}
