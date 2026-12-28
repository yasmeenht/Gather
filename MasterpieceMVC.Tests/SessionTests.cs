using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>Cancelling, moving, reopening and deleting activity sessions that groups may already use.</summary>
public class SessionTests
{
    [Fact]
    public async Task CancellingABookedSessionFreesSeatsEndsRequestsAndTellsTheGroupOnce()
    {
        using var s = new PlanningScenario();
        var (partner, session, next) = await SessionsAsync(s);
        var request = await RequestAsync(s, partner, session, RequestStatus.Confirmed);
        s.Db.SessionBookings.AddRange(new SessionBooking { SessionId = session.Id, RequestId = request.Id, Seats = 3 },
            new SessionBooking { SessionId = session.Id, GuestName = "Omar", Seats = 1 });
        session.SeatsBooked = 4;
        await LockPlanAsync(s, partner, session);
        var service = new SessionService(s.Db);

        var dialog = await service.CancelDialogAsync(partner, session.Id, default);
        Assert.Equal((1, 1), (dialog!.Groups, dialog.WalkIns));
        Assert.Equal(next.Id, Assert.Single(dialog.Others).Id);
        Assert.Equal(RoomOutcome.Invalid, (await service.CancelAsync(partner, session.Id, " ", null, default)).Outcome);
        Assert.Equal(RoomResult.Ok, await service.CancelAsync(partner, session.Id, "The court is flooded.", next.Id, default));
        await s.Db.SaveChangesAsync();

        Assert.Equal("cancelled", request.Status);
        Assert.Equal(("cancelled", (short)0, next.Id), (session.Status, session.SeatsBooked, session.ReplacementSessionId!.Value));
        Assert.All(await s.Db.SessionBookings.ToListAsync(), row => Assert.NotNull(row.ReleasedAt));
        var notices = await s.Db.Notifications.ToListAsync();
        Assert.Equal([Manager, Member, Third], notices.Select(row => row.UserId).Order());
        Assert.All(notices, row => Assert.Equal("Activity session cancelled", row.Title));
        Assert.Contains("The court is flooded.", (await s.Db.RequestMessages.SingleAsync()).Body);

        // The plan is still the group's plan, with a warning above it.
        Assert.True((await s.Db.Recommendations.SingleAsync()).IsFinal);
        var warning = await new ReplanService(s.Db).CancelledPlanAsync(s.Room.Id, Manager, default);
        Assert.Equal("The court is flooded.", warning!.Reason);
        Assert.Contains("Pottery", warning.Replacement);

        Assert.Equal(RoomOutcome.Conflict, (await service.ReopenAsync(partner, session.Id, default)).Outcome);
        Assert.Equal(RoomOutcome.Conflict, (await service.DeleteAsync(partner, session.Id, default)).Outcome);
    }

    [Fact]
    public async Task AGroupThatPlannedTheSessionWithoutARequestIsToldToo()
    {
        using var s = new PlanningScenario();
        var (partner, session, _) = await SessionsAsync(s);
        await LockPlanAsync(s, partner, session);
        Assert.Equal(RoomResult.Ok, await new SessionService(s.Db).CancelAsync(partner, session.Id, "No instructor.", null, default));
        await s.Db.SaveChangesAsync();
        Assert.Equal(3, await s.Db.Notifications.CountAsync(row => row.RoomId == s.Room.Id && row.RequestId == null));
    }

    [Fact]
    public async Task BookedSessionsKeepTheirTimeAndMovedOnesEndPendingRequests()
    {
        using var s = new PlanningScenario();
        var (partner, session, _) = await SessionsAsync(s);
        var request = await RequestAsync(s, partner, session, RequestStatus.New);
        var service = new SessionService(s.Db);
        HubSessionInput At(TimeOnly time, short capacity) => new(session.ActivityId, session.SessionDate, time, capacity);

        session.SeatsBooked = 2;
        await s.Db.SaveChangesAsync();
        Assert.Equal(RoomOutcome.Conflict, (await service.SaveAsync(partner, session.Id, At(new(20, 0), 8), default)).Outcome);
        Assert.Equal(RoomResult.Ok, await service.SaveAsync(partner, session.Id, At(session.StartTime, 9), default));
        Assert.Equal("new", request.Status);

        session.SeatsBooked = 0;
        await s.Db.SaveChangesAsync();
        Assert.Equal(RoomResult.Ok, await service.SaveAsync(partner, session.Id, At(new(20, 0), 9), default));
        await s.Db.SaveChangesAsync();
        Assert.Equal("declined", request.Status);
        Assert.Contains("moved from", (await s.Db.RequestEvents.SingleAsync()).Reason);
        Assert.Equal(3, await s.Db.Notifications.CountAsync(row => row.Title == "Activity session moved"));
    }

    [Fact]
    public async Task EverySessionNeedsAReasonAndOnlyOwnSessionsCanBeSuggested()
    {
        using var s = new PlanningScenario();
        var (partner, session, next) = await SessionsAsync(s);
        var service = new SessionService(s.Db);
        Assert.Equal(RoomOutcome.Invalid, (await service.CancelAsync(partner, session.Id, "Storm", 9999, default)).Outcome);
        Assert.Equal(RoomOutcome.Invalid, (await service.CancelAsync(partner, session.Id, "  ", null, default)).Outcome);
        Assert.Equal(RoomResult.NotFound, await service.CancelAsync(new Partner { Id = 9999, PartnerType = "activity" }, session.Id, "Storm", null, default));
        Assert.Equal(RoomResult.Ok, await service.CancelAsync(partner, session.Id, "Storm", null, default));
        await s.Db.SaveChangesAsync();
        Assert.Empty(s.Db.Notifications);
        Assert.Equal(RoomResult.Ok, await service.ReopenAsync(partner, session.Id, default));
        Assert.Equal(RoomResult.Ok, await service.DeleteAsync(partner, next.Id, default));
    }

    [Theory]
    // Open 18:00 to 02:00 every day.
    [InlineData("18:00", "02:00", "21:00", 120, true)]
    [InlineData("18:00", "02:00", "23:30", 120, true)]
    [InlineData("18:00", "02:00", "23:30", 180, false)]
    [InlineData("18:00", "02:00", "00:30", 60, true)]
    [InlineData("18:00", "02:00", "01:30", 60, false)]
    [InlineData("18:00", "02:00", "12:00", 60, false)]
    [InlineData("10:00", "22:00", "21:00", 120, false)]
    [InlineData("10:00", "22:00", "20:00", 120, true)]
    [InlineData("10:00", "00:00", "22:00", 120, true)]
    [InlineData("10:00", "00:00", "23:00", 120, false)]
    [InlineData("00:00", "00:00", "05:00", 120, true)]
    [InlineData("10:00", null, "22:00", 300, true)]
    public void AVisitMustFinishBeforeClosingAlsoAfterMidnight(string opens, string? closes, string start, int minutes, bool open)
    {
        var hours = Enumerable.Range(0, 7).Select(day => new CandidateService.OpeningHours((byte)day, false, TimeOnly.Parse(opens),
            closes is null ? null : TimeOnly.Parse(closes))).ToList();
        Assert.Equal(open, CandidateService.IsOpen(hours, Day, TimeOnly.Parse(start), minutes));
    }

    [Fact]
    public void AClosedDayMayStillHaveTheLateHoursOfTheEveningBefore()
    {
        var today = (byte)Day.DayOfWeek;
        var before = (byte)Day.AddDays(-1).DayOfWeek;
        CandidateService.OpeningHours[] hours = [new(today, true, null, null), new(before, false, new(18, 0), new(2, 0))];
        Assert.True(CandidateService.IsOpen(hours, Day, new(0, 30), 60));
        Assert.False(CandidateService.IsOpen(hours, Day, new(19, 0), 60));
    }

    internal static async Task<(Partner, ActivitySession, ActivitySession)> SessionsAsync(PlanningScenario s)
    {
        var partner = new Partner
        {
            OwnerId = Member, PartnerType = "activity", IsPublished = true, Name = "Clay house",
            Application = new PartnerApplication { UserId = Member, Status = "approved", PartnerType = "activity" }
        };
        var activity = new Activity { Listing = new Listing { Partner = partner, Kind = "activity" }, Name = "Pottery", MinGroup = 1, MaxGroup = 8 };
        var sessions = new[] { 0, 1 }.Select(days => new ActivitySession { Activity = activity, SessionDate = Day.AddDays(days), StartTime = new(17, 0), Capacity = 8 }).ToArray();
        s.Db.ActivitySessions.AddRange(sessions);
        await s.Db.SaveChangesAsync();
        return (partner, sessions[0], sessions[1]);
    }

    internal static async Task<PartnerRequest> RequestAsync(PlanningScenario s, Partner partner, ActivitySession session, string status)
    {
        var request = new PartnerRequest
        {
            RoomId = s.Room.Id, PartnerId = partner.Id, RequestedBy = Manager, SessionId = session.Id, Status = status,
            RequestedDate = session.SessionDate, RequestedTime = session.StartTime, GroupSize = 3, TotalBudget = 60m
        };
        s.Db.PartnerRequests.Add(request);
        await s.Db.SaveChangesAsync();
        return request;
    }

    internal static async Task LockPlanAsync(PlanningScenario s, Partner partner, ActivitySession session)
    {
        await s.Db.Rooms.ExecuteUpdateAsync(set => set.SetProperty(row => row.Stage, "final"));
        s.Db.Recommendations.Add(new Recommendation { RoomId = s.Room.Id, PartnerId = partner.Id, SessionId = session.Id, Rank = 1, IsFinal = true });
        await s.Db.SaveChangesAsync();
    }
}
