using MasterpieceMVC.Services.Events;
using MasterpieceMVC.Controllers;
using MasterpieceMVC.Services.Requests;
using System.Security.Claims;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Admin;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using static MasterpieceMVC.Tests.PlanningScenario;
using static MasterpieceMVC.Tests.AdministratorSettingsTests;

namespace MasterpieceMVC.Tests;

public class RoleSeparationTests
{
    [Fact]
    public async Task PromotionRevokesGroupMessagesWithoutMarkingThemReadOrBlockingThePartner()
    {
        using var s = new PlanningScenario();
        var request = new PartnerRequest
        {
            RoomId = s.Room.Id, RequestedBy = Manager, RequestedDate = Day, GroupSize = 3, TotalBudget = 40,
            Partner = new Partner { OwnerId = Member, PartnerType = "restaurant", Name = "Cafe" }
        };
        s.Db.PartnerRequests.Add(request);
        await s.Db.SaveChangesAsync();
        var conversations = new ConversationService(s.Db);
        Assert.True(await conversations.IsJoinedAsync(s.Room.Id, Third, default));
        await MakeAdminAsync(s, Third);
        Assert.Equal(RoomResult.Ok, await conversations.SendAsync(request.Id, Member, "Available", default));
        Assert.False(await conversations.IsJoinedAsync(s.Room.Id, Third, default));
        Assert.Null(await conversations.ThreadsAsync(s.Room.Id, Third, default));
        Assert.Empty((await conversations.ThreadsAsync(null, Third, default))!);
        Assert.Null(await conversations.OpenAsync(request.Id, Third, default));
        Assert.Equal(RoomResult.NotFound, await conversations.SendAsync(request.Id, Third, "Reply", default));
        Assert.Null((await s.Db.RequestMessages.AsNoTracking().SingleAsync()).ReadAt);
        Assert.False(await s.Db.Notifications.AnyAsync(n => n.UserId == Third));
        Assert.NotNull(await conversations.OpenAsync(request.Id, Manager, default));
        Assert.NotNull((await s.Db.RequestMessages.AsNoTracking().SingleAsync()).ReadAt);
    }

    [Fact]
    public async Task AdministratorCannotCreateJoinOrAcceptEvenWithValidInvite()
    {
        using var s = new PlanningScenario(pending: true);
        await MakeAdminAsync(s, Third);
        Assert.Equal(RoomOutcome.Forbidden, (await s.Membership.CreateAsync(new Room(), Third)).Outcome);
        Assert.Equal(RoomOutcome.Forbidden, (await s.Membership.AcceptAsync(s.Room.Id, Third)).Outcome);
        Assert.Equal(RoomOutcome.Forbidden, (await s.Membership.JoinAsync(s.Room.JoinCode, Third)).Outcome);
        Assert.Null(await s.Rooms.GetInvitationPreviewAsync(s.Room.JoinCode, Third, default));
        Assert.Empty((await s.Rooms.GetForUserAsync(Third, "Admin")).Rooms);
        Assert.Equal("invited", await s.Db.RoomMembers.Where(m => m.UserId == Third).Select(m => m.Status).SingleAsync());
        Assert.Equal(1, await s.Db.Rooms.CountAsync());
    }

    [Fact]
    public async Task BusinessAccountCannotPlanOrJoinAGather()
    {
        using var s = new PlanningScenario();
        s.Db.Partners.Add(new Partner { OwnerId = Member, PartnerType = "restaurant" });
        await s.Db.SaveChangesAsync();
        var room = new Room { JoinCode = "JOIN1234", Name = "Dinner", GatherType = "restaurant", StartDate = Day, EndDate = Day };
        Assert.Equal(RoomOutcome.Forbidden, (await s.Membership.CreateAsync(room, Member)).Outcome);
        Assert.Equal(RoomOutcome.Forbidden, (await s.Membership.JoinAsync(s.Room.JoinCode, Member)).Outcome);
        Assert.Empty((await s.Rooms.GetForUserAsync(Member, "Business")).Rooms);
        Assert.Equal(1, await s.Db.Rooms.CountAsync());
    }

    [Fact]
    public async Task LegacyManagerMembershipDoesNotGrantAnAdministratorPlanningRights()
    {
        using var s = new PlanningScenario();
        await MakeAdminAsync(s, Manager);
        int id = s.Room.Id;
        Assert.Null(await s.Rooms.FindForMemberAsync(id, Manager));
        Assert.Null(await s.Preferences.GetAsync(id, Manager));
        Assert.Equal(RoomOutcome.NotFound, (await s.Preferences.SaveAsync(id, Manager, Answer())).Outcome);
        Assert.Equal(RoomOutcome.NotFound, (await s.Recommendations.GenerateAsync(id, Manager, new(Generate: true))).Fail!.Outcome);
        Assert.Equal(RoomOutcome.NotFound, (await s.Voting.OpenAsync(id, Manager, "Admin")).Outcome);
        Assert.Equal(RoomOutcome.NotFound, (await s.Voting.RevoteAsync(id, Manager)).Outcome);
        Assert.Equal(RoomOutcome.NotFound, (await s.Voting.ResetAsync(id, Manager)).Outcome);
        Assert.False(await s.Db.Preferences.AnyAsync());
        var reservations = new RequestService(s.Db);
        Assert.Null(await reservations.ForRoomAsync(id, Manager, default));
        Assert.Equal(RoomOutcome.NotFound, (await reservations.CreateAsync(id, Manager, null!, default)).Outcome);
        await s.Db.Rooms.ExecuteUpdateAsync(u => u.SetProperty(r => r.GatherType, "other"));
        Assert.Null(await new EventBriefService(s.Db, new(s.Db), new()).OverviewAsync(id, Manager, default));
        Assert.Equal(RoomOutcome.Forbidden, (await s.Membership.RsvpAsync(id, Manager, "going", default)).Outcome);
    }

    [Fact]
    public async Task RoleChangesBlockBallotsEvenForExistingMembersWithStaleCookies()
    {
        using var s = new PlanningScenario();
        int id = s.Room.Id;
        await s.SubmitAsync(Manager, Member, Third);
        var saved = (await s.Recommendations.GenerateAsync(id, Manager, new(Generate: true))).Payload!;
        s.Db.ChangeTracker.Clear();
        Assert.Equal(RoomOutcome.Ok, (await s.Voting.OpenAsync(id, Manager, "Manager")).Outcome);
        var oldSession = s.Page<VotingController>(Member);
        await MakeAdminAsync(s, Member);
        Assert.Null(await s.Voting.GetAsync(id, Member));
        var attempt = await oldSession.Cast(id, new(saved.Items.First().Id), default);
        Assert.IsType<NotFoundResult>(attempt);
        Assert.False(await s.Db.Votes.AnyAsync());
        Assert.Equal(RoomOutcome.Ok, (await s.Voting.CastAsync(id, Third, saved.Items.First().Id)).Outcome);
    }

    [Fact]
    public async Task AdminServicesRejectOrdinaryUsersBeforeChangingAnyData()
    {
        using var s = new PlanningScenario();
        var db = s.Db;
        var status = new AdminStatusInput("active", null);
        Assert.Equal(403, (await new AdminUserService(db, null!).ChangeStatusAsync(Third, Member, status, default)).StatusCode);
        Assert.Equal(403, (await new AdminRoomService(db).ModerateAsync(s.Room.Id, status, Member, default)).StatusCode);
        var places = new AdminPlaceService(db);
        Assert.Equal(403, (await places.SaveAsync(null, Member, null!, default)).StatusCode);
        Assert.Equal(403, (await places.StatusAsync(1, "hidden", Member, default)).StatusCode);
        Assert.Equal(403, (await new ReportService(db).ResolveAsync(1, "remove", Member, default)).StatusCode);
        var subscriptions = new SubscriptionService(db);
        Assert.Equal(RoomOutcome.Forbidden, (await subscriptions.SavePricesAsync(new(10, 100), Member, default)).Outcome);
        Assert.Equal(RoomOutcome.Forbidden, (await subscriptions.ActivateAsync(1, Member, default)).Outcome);
        Assert.Equal(RoomOutcome.Forbidden, (await subscriptions.RejectAsync(1, Member, "reason", default)).Outcome);
        var applications = new PartnerApplicationService(db, null!, null!);
        Assert.Equal(RoomOutcome.Forbidden, (await applications.DecideAsync(1, Member, true, null, default)).Outcome);
        await MakeAdminAsync(s, Third);
        Assert.Equal(204, (await places.StatusAsync(1, "hidden", Third, default)).StatusCode);
    }

    [Theory]
    [InlineData(Member, false, false, true)]
    [InlineData(Member, true, false, false)]
    [InlineData(Third, false, false, false)]
    [InlineData(Third, true, true, false)]
    public async Task FiltersCheckTheCookieAndCurrentRole(int actor, bool claim, bool adminAllowed, bool roomAllowed)
    {
        using var s = new PlanningScenario();
        await MakeAdminAsync(s, Third);
        var http = RequestOf(actor);
        if (claim) ((ClaimsIdentity)http.User.Identity!).AddClaim(new Claim(ClaimTypes.Role, AppRoles.Admin));
        var action = new ActionContext(http, new RouteData(), new ActionDescriptor());
        var admin = new AuthorizationFilterContext(action, []);
        var room = new AuthorizationFilterContext(action, []);
        await new CurrentAdminFilter(s.Db).OnAuthorizationAsync(admin);
        await new ParticipantFilter(s.Db).OnAuthorizationAsync(room);
        Assert.Equal(adminAllowed, admin.Result == null);
        Assert.Equal(roomAllowed, room.Result == null);
    }
}
