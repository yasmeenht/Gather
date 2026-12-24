using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

public class RoomInvitationRulesTests
{
    [Fact]
    public async Task DateEditsPreserveSubmittedSlotsAndTheLockedPlan()
    {
        using var s = new PlanningScenario();
        int id = s.Room.Id;
        await s.SubmitAsync(Member);
        Task<RoomResult> Edit(DateOnly start, DateOnly end) =>
            s.Membership.EditAsync(id, Manager, new("Updated", null, start, end));
        Assert.Equal(RoomOutcome.Conflict, (await Edit(Day.AddDays(1), Day.AddDays(2))).Outcome);
        Assert.Equal(RoomResult.Ok, await Edit(Day, Day.AddDays(2)));
        s.Db.Recommendations.Add(new Recommendation
        {
            RoomId = id, PlaceId = 1, Rank = 1, IsFinal = true, PlannedDate = Day.AddDays(2),
            PlannedTime = new TimeOnly(12, 0), LockedAt = DateTime.UtcNow, LockedBy = Manager
        });
        await s.Db.SaveChangesAsync();
        s.Db.ChangeTracker.Clear();
        Assert.Equal(RoomOutcome.Conflict, (await Edit(Day, Day)).Outcome);
        Assert.Equal(Day.AddDays(2), (await s.Db.Rooms.AsNoTracking().SingleAsync()).EndDate);
    }

    [Fact]
    public async Task ASubmittedEventBriefKeepsItsDateButAllowsRenaming()
    {
        using var s = new PlanningScenario();
        int id = s.Room.Id;
        await s.Db.Rooms.ExecuteUpdateAsync(u => u.SetProperty(r => r.GatherType, "other"));
        s.Db.PartnerRequests.Add(new PartnerRequest
        {
            RoomId = id, Intent = "brief", RequestedDate = Day, RequestedBy = Manager,
            PartnerId = 1, GroupSize = 10, TotalBudget = 100
        });
        await s.Db.SaveChangesAsync();
        var tomorrow = Day.AddDays(1);
        Assert.Equal(RoomOutcome.Conflict, (await s.Membership.EditAsync(id, Manager, new("Trip", null, tomorrow, tomorrow))).Outcome);
        Assert.Equal(RoomResult.Ok, await s.Membership.EditAsync(id, Manager, new("Trip", null, Day, Day)));
    }

    [Fact]
    public async Task PendingInvitationBlocksBothRankingAndOpeningAnExistingLegacyShortlist()
    {
        using var s = new PlanningScenario(pending: true);
        int id = s.Room.Id;
        await s.SubmitAsync(Manager, Member);
        Assert.Equal(RoomOutcome.Invalid, (await s.Recommendations.GenerateAsync(id, Manager, new(Generate: true))).Fail!.Outcome);
        await s.Db.Rooms.ExecuteUpdateAsync(row => row.SetProperty(r => r.Stage, "recs"));
        s.Db.Recommendations.Add(new Recommendation { RoomId = id, PlaceId = 1, Rank = 1, Title = "Legacy option" });
        await s.Db.SaveChangesAsync();
        s.Db.ChangeTracker.Clear();
        Assert.Equal(RoomOutcome.Invalid, (await s.Voting.OpenAsync(id, Manager, "Manager")).Outcome);
        Assert.False(await s.Db.VoteRounds.AnyAsync());
    }

    [Fact]
    public async Task LateInviteeInAnEmptyLegacyRoomCanSubmitExactlyOnce()
    {
        using var s = new PlanningScenario(pending: true);
        int id = s.Room.Id;
        s.Db.SiteSettings.Add(new SiteSetting { SettingsId = 1 });
        await s.Db.SaveChangesAsync();
        await s.SubmitAsync(Manager, Member);
        await s.Db.Rooms.ExecuteUpdateAsync(row => row.SetProperty(r => r.Stage, "recs"));
        Assert.Equal(RoomOutcome.Ok, (await s.Membership.AcceptAsync(id, Third)).Outcome);
        s.Db.ChangeTracker.Clear();
        Assert.Equal("waiting", (await s.Recommendations.GetAsync(id, Manager))!.State);
        await s.SubmitAsync(Third);
        Assert.Equal(RoomOutcome.Conflict, (await s.Preferences.SaveAsync(id, Third, Answer(false))).Outcome);
        Assert.Equal("saved", (await s.Recommendations.GenerateAsync(id, Manager, new(Generate: true))).Payload!.State);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DuplicateUnreadReminderReturnsConflictAndDoesNotCreateAnotherNotification(bool invited)
    {
        using var s = new PlanningScenario(pending: invited);
        var member = await s.Db.RoomMembers.Where(m => m.UserId == Third).Select(m => m.Id).SingleAsync();
        Assert.Equal(RoomOutcome.Ok, (await s.Membership.RemindAsync(s.Room.Id, member, Manager, default)).Outcome);
        var duplicate = await s.Membership.RemindAsync(s.Room.Id, member, Manager, default);
        Assert.Equal(RoomOutcome.Conflict, duplicate.Outcome);
        var notification = await s.Db.Notifications.SingleAsync();
        Assert.Equal(Third, notification.UserId);
        Assert.Equal("nudge", notification.Kind);
        notification.ReadAt = DateTime.UtcNow;
        await s.Db.SaveChangesAsync();
        Assert.Equal(RoomOutcome.Ok, (await s.Membership.RemindAsync(s.Room.Id, member, Manager, default)).Outcome);
    }

    [Fact]
    public async Task StaleLegacyResultsBlockVotingWithoutEnablingRegeneration()
    {
        using var s = new PlanningScenario();
        int id = s.Room.Id;
        await s.SubmitAsync(Manager, Member, Third);
        var result = await s.Recommendations.GenerateAsync(id, Manager, new(Generate: true));
        var original = result.Payload!.Items.Select(item => item.Id).ToArray();
        var later = DateTime.UtcNow.AddDays(1);
        await s.Db.Preferences.ExecuteUpdateAsync(u => u.SetProperty(p => p.SubmittedAt, later));
        s.Db.ChangeTracker.Clear();
        Assert.Equal(RoomOutcome.Conflict, (await s.Voting.OpenAsync(id, Manager, "Manager")).Outcome);
        Assert.Equal(RoomOutcome.Invalid, (await s.Recommendations.GenerateAsync(id, Manager, new(Regenerate: true))).Fail!.Outcome);
        Assert.Equal(original, (await s.Recommendations.GetAsync(id, Manager))!.Items.Select(i => i.Id));
        Assert.False(await s.Db.VoteRounds.AnyAsync());
    }
}
