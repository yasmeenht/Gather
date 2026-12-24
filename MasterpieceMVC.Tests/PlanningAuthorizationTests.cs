using MasterpieceMVC.Controllers;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.ViewModels.FinalPlan;
using MasterpieceMVC.Models.ViewModels.Voting;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>The pages and posts of a room, called on the real MVC controllers by people without the right.</summary>
public class PlanningAuthorizationTests
{
    private static void Denied(IActionResult? response, int status = 404) =>
        Assert.Equal(status, Assert.IsAssignableFrom<IStatusCodeActionResult>(response).StatusCode);

    [Fact]
    public async Task PendingInviteeCanReadInvitationButCannotReadOrChangePlanningData()
    {
        using var s = new PlanningScenario(pending: true);
        await s.SubmitAsync(Manager, Member);
        int id = s.Room.Id;
        var payload = await s.Rooms.GetForUserAsync(Third, "Member 3", default);
        var invitation = Assert.IsType<PendingRoomDto>(Assert.Single(payload.Rooms));
        Assert.Equal(2, invitation.MemberCount);
        Assert.Single(payload.People);

        var preferences = s.Page<PreferencesController>(Third);
        Denied(await preferences.Index(id));
        Denied(await preferences.Save(id, Answer(), 1, 2, default));
        Denied(await preferences.Save(id, Answer(submit: false), 1, 0, default));
        Denied(await preferences.Combine(id, default));
        var results = s.Page<RecommendationsController>(Third);
        Denied(await results.Index(id, default));
        Denied(await results.Find(id, null, default));
        Denied(await results.ContinueWithoutPending(id, null, default), 403);
        Denied(await results.StartVoting(id, default));
        var voting = s.Page<VotingController>(Third);
        Denied(await voting.Index(id, default));
        Denied(await voting.Cast(id, new(1), default));
        Denied(await voting.Revote(id, default));
        Denied(await voting.Restart(id, default));
        Denied(await voting.Lock(id, 1, default));
        Denied(await voting.Lock(id, new LockPlanViewModel { RecommendationId = 1, Date = Day }, default));
        var final = s.Page<FinalPlanController>(Third);
        Denied(await final.Complete(id, default));
        Denied(await final.Calendar(id, default));
        Denied(await final.Reserve(id, 1, null, default));
        Denied(await final.Reserve(id, new ReserveViewModel { PartnerId = 1 }, default));
        Denied(await final.Withdraw(id, 1, default));
        var rooms = s.Page<RoomsController>(Third);
        Denied(await rooms.Invite(id, default));
        Denied(await rooms.Meeting(id, default(CancellationToken)));

        // The rules behind the pages answer the same.
        Assert.Null(await s.Preferences.GetAsync(id, Third));
        Assert.Null(await s.Recommendations.GetAsync(id, Third));
        Assert.Null(await s.Voting.GetAsync(id, Third));
        Assert.Null(await s.Rooms.GetContactsAsync(id, Third, default));
        Assert.Equal(RoomOutcome.NotFound, (await s.Voting.ResetAsync(id, Third, default)).Outcome);
        Assert.Null(await new MasterpieceMVC.Services.Requests.RequestService(s.Db).ForRoomAsync(id, Third, default));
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
        var rooms = s.Page<RoomsController>(Member);
        Assert.Null(await s.Rooms.GetContactsAsync(id, Member, default));
        // The invite page needs the manager's contacts first, so other members get 404 before any rule is reached.
        Denied(await rooms.Invite(id, "invite@example.test", null, default));
        Denied(await rooms.Invite(id, null, 9, default));
        Assert.Equal(RoomOutcome.Forbidden, (await s.Membership.InviteEmailAsync(id, Member, "Member", "invite@example.test", Links.Invitation(id), null, default)).Outcome);
        Assert.Equal(RoomOutcome.Forbidden, (await s.Membership.InviteUserAsync(id, Member, "Member", 9, null, default)).Outcome);
        Denied(await rooms.CancelInvite(id, target), 403);
        Denied(await rooms.Remind(id, target, [], default), 403);
        Denied(await rooms.ContinueWithoutPending(id, default), 403);
        // No page offers these two yet, so the service itself is checked.
        Assert.Equal(RoomOutcome.Forbidden, (await s.Membership.RevokeMemberAsync(id, Member, target, joinedMember: true)).Outcome);
        Assert.Equal(RoomOutcome.Forbidden, (await s.Membership.RotateCodeAsync(id, Member)).Outcome);
        Assert.Equal(s.Room.JoinCode, await s.Db.Rooms.Select(r => r.JoinCode).SingleAsync());
        Assert.Equal(3, await s.Db.RoomMembers.CountAsync());
        Assert.Equal("invited", (await s.Db.RoomMembers.AsNoTracking().SingleAsync(m => m.Id == target)).Status);
        Assert.IsType<RedirectToActionResult>(await s.Page<RoomsController>(Manager).CancelInvite(id, target));
        Assert.Equal("revoked", (await s.Db.RoomMembers.AsNoTracking().SingleAsync(m => m.Id == target)).Status);
    }
}
