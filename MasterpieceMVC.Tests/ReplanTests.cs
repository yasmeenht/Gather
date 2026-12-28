using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Rooms;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;
using static MasterpieceMVC.Tests.PlanningScenario;
using static MasterpieceMVC.Tests.SessionTests;

namespace MasterpieceMVC.Tests;

/// <summary>Planning again after the partner said no: a new Gather, and the old plan exactly as it was.</summary>
public class ReplanTests
{
    private static ReplanViewModel Input(int days = 0) => new() { Name = "Second try", StartDate = Day, EndDate = Day.AddDays(days), YoungestAge = 9 };

    private static async Task<ReplanService> CancelledAsync(PlanningScenario s)
    {
        await s.SubmitAsync(Manager, Member, Third);
        await s.Db.Rooms.ExecuteUpdateAsync(set => set.SetProperty(row => row.GatherType, "activity"));
        var (partner, session, _) = await SessionsAsync(s);
        await LockPlanAsync(s, partner, session);
        await new SessionService(s.Db).CancelAsync(partner, session.Id, "Closed.", null, default);
        await s.Db.SaveChangesAsync();
        await s.Db.Notifications.ExecuteDeleteAsync();
        s.Db.ChangeTracker.Clear();
        return new ReplanService(s.Db);
    }

    [Fact]
    public async Task TheNewGatherHasTheSamePeopleWithTheirOwnAnswersAsDrafts()
    {
        using var s = new PlanningScenario();
        var replan = await CancelledAsync(s);
        Assert.Equal(3, (await replan.FormAsync(s.Room.Id, Manager, default))!.People);

        var (result, id) = await replan.StartAsync(s.Room.Id, Manager, Input(), default);
        Assert.Equal(RoomResult.Ok, result);
        s.Db.ChangeTracker.Clear();
        var room = await s.Db.Rooms.Include(row => row.RoomMembers).ThenInclude(row => row.Preference!.PreferenceSlots).SingleAsync(row => row.Id == id);
        Assert.Equal((s.Room.Id, "prefs", "activity", (byte)9), (room.ReplacesRoomId!.Value, room.Stage, room.GatherType, room.YoungestAge!.Value));
        Assert.NotEqual("TESTCODE", room.JoinCode);
        Assert.Equal([(Manager, "manager"), (Member, "member"), (Third, "member")], room.RoomMembers.OrderBy(row => row.UserId).Select(row => (row.UserId!.Value, row.Role)));
        Assert.All(room.RoomMembers, row =>
        {
            Assert.Equal("joined", row.Status);
            Assert.Null(row.Preference!.SubmittedAt);
            Assert.Equal(25, row.Preference.Budget);
            Assert.Equal(Day, Assert.Single(row.Preference.PreferenceSlots).AvailableOn);
        });
        Assert.Equal([Member, Third], (await s.Db.Notifications.Where(row => row.RoomId == id).ToListAsync()).Select(row => row.UserId).Order());

        // Nothing in the old Gather moved.
        var old = await s.Db.Rooms.AsNoTracking().SingleAsync(row => row.Id == s.Room.Id);
        Assert.Equal("final", old.Stage);
        Assert.True((await s.Db.Recommendations.SingleAsync()).IsFinal);
        Assert.Equal(3, await s.Db.Preferences.CountAsync(row => row.Member.RoomId == s.Room.Id && row.SubmittedAt != null));

        var warning = await replan.CancelledPlanAsync(s.Room.Id, Member, default);
        Assert.Equal((id, "Second try", false), (warning!.NextId, warning.NextName, warning.CanReplan));
        Assert.Equal(s.Room.Id, (await replan.ReplacedAsync(id!.Value, Member, default))!.Id);
    }

    [Fact]
    public async Task ASecondClickOpensTheSameGather()
    {
        using var s = new PlanningScenario();
        var replan = await CancelledAsync(s);
        var first = await replan.StartAsync(s.Room.Id, Manager, Input(), default);
        var second = await replan.StartAsync(s.Room.Id, Manager, Input(), default);
        Assert.Equal(first.RoomId, second.RoomId);
        Assert.Equal(2, await s.Db.Rooms.CountAsync());
    }

    [Fact]
    public async Task FreeTimesMoveToTheSameWeekdayOrAreLeftOut()
    {
        using var s = new PlanningScenario();
        var replan = await CancelledAsync(s);
        var input = Input();
        (input.StartDate, input.EndDate) = (Day.AddDays(5), Day.AddDays(9));
        var (_, id) = await replan.StartAsync(s.Room.Id, Manager, input, default);
        // Five to nine days later there is one day with the same weekday: a week after the old one.
        var moved = await s.Db.PreferenceSlots.AsNoTracking().Where(row => row.Preference.Member.RoomId == id).ToListAsync();
        Assert.Equal(3, moved.Count);
        Assert.All(moved, row => Assert.Equal(Day.AddDays(7), row.AvailableOn));
        Assert.Equal(3, await s.Db.Preferences.CountAsync(row => row.Member.RoomId == id));
    }

    [Fact]
    public async Task OnlyTheManagerOfACancelledPlanCanStart()
    {
        using var s = new PlanningScenario();
        var replan = await CancelledAsync(s);
        Assert.Equal(RoomOutcome.Forbidden, (await replan.StartAsync(s.Room.Id, Member, Input(), default)).Result.Outcome);
        Assert.Equal(RoomOutcome.NotFound, (await replan.StartAsync(s.Room.Id, 99, Input(), default)).Result.Outcome);
        Assert.Null(await replan.FormAsync(s.Room.Id, Member, default));
        Assert.Equal(RoomOutcome.Invalid, (await replan.StartAsync(s.Room.Id, Manager, Input(-1), default)).Result.Outcome);

        await s.Db.ActivitySessions.ExecuteUpdateAsync(set => set.SetProperty(row => row.Status, "open"));
        Assert.Equal(RoomOutcome.Conflict, (await replan.StartAsync(s.Room.Id, Manager, Input(), default)).Result.Outcome);
        Assert.Equal(1, await s.Db.Rooms.CountAsync());
    }

    [Theory]
    [InlineData(RequestStatus.Cancelled, true)]
    [InlineData(RequestStatus.Declined, true)]
    [InlineData(RequestStatus.Withdrawn, false)]
    [InlineData(RequestStatus.New, false)]
    public async Task APlaceThatSaysNoCountsToo(string status, bool warned)
    {
        using var s = new PlanningScenario();
        var (partner, session, _) = await SessionsAsync(s);
        await LockPlanAsync(s, partner, session);
        var request = await RequestAsync(s, partner, session, RequestStatus.Confirmed);
        request.MoveTo(status, Member, "partner", DateTime.UtcNow, "Private party that day.");
        await s.Db.SaveChangesAsync();
        var warning = await new ReplanService(s.Db).CancelledPlanAsync(s.Room.Id, Manager, default);
        Assert.Equal(warned, warning is not null);
        if (warned) Assert.Equal(("Private party that day.", true, false), (warning!.Reason, warning.CanReplan, warning.SessionGone));
    }
}
