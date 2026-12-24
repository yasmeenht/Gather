using MasterpieceMVC.Controllers;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

public class PlanningLifecycleTests
{
    private static readonly GenerateRecommendationsRequest Generate = new(Generate: true);

    [Fact]
    public async Task DraftsAreEditableButSubmissionCannotBeReplacedOrCleared()
    {
        using var s = new PlanningScenario();
        var page = s.Page<PreferencesController>(Member);
        int id = s.Room.Id;
        await page.Save(id, Answer(false, 10), 1, 2, default);
        Assert.False(page.TempData.ContainsKey("Toast") && !page.TempData.ContainsKey("PreferencesSent"));
        await page.Save(id, Answer(false, 15), 1, 2, default);
        Assert.False(page.TempData.ContainsKey("Toast") && !page.TempData.ContainsKey("PreferencesSent"));
        await page.Save(id, Answer(), 6, 6, default);
        Assert.Equal(true, page.TempData["PreferencesSent"]);
        foreach (bool submit in new[] { false, true })
        {
            // The page only shows why it was refused; the saved answers stay as they were.
            Assert.Equal(RoomOutcome.Conflict, (await s.Preferences.SaveAsync(id, Member, Answer(submit, 99))).Outcome);
            Assert.IsType<RedirectToActionResult>(await page.Save(id, Answer(submit, 99), 1, 2, default));
        }
        var saved = await s.Db.Preferences.AsNoTracking().SingleAsync();
        Assert.Equal(25, saved.Budget);
        Assert.NotNull(saved.SubmittedAt);
    }

    [Fact]
    public async Task ContinueRevokesOnlyPendingInvitationsAndPreventsLateJoining()
    {
        using var s = new PlanningScenario(pending: true);
        int id = s.Room.Id;
        s.Db.RoomMembers.Add(new RoomMember { RoomId = id, Email = "unregistered@example.test", Status = "invited" });
        await s.Db.SaveChangesAsync();
        await s.SubmitAsync(Manager, Member);
        Assert.Equal(RoomOutcome.Invalid, (await s.Recommendations.GenerateAsync(id, Manager, Generate)).Fail!.Outcome);
        Assert.IsType<RedirectToActionResult>(await s.Page<RoomsController>(Manager).ContinueWithoutPending(id, default));
        Assert.Equal(2, await s.Db.RoomMembers.CountAsync(m => m.Status == "revoked"));
        Assert.Equal(2, await s.Db.RoomMembers.CountAsync(m => m.Status == "joined"));
        Assert.NotEqual(RoomOutcome.Ok, (await s.Membership.AcceptAsync(id, Third)).Outcome);
        Assert.NotEqual(RoomOutcome.Ok, (await s.Membership.JoinAsync(s.Room.JoinCode, Third)).Outcome);
        Assert.Equal(3, (await s.Recommendations.GenerateAsync(id, Manager, Generate)).Payload!.Items.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public async Task OnlyExplicitManagerActionGeneratesAndSuccessfulRowsNeverChange(int places)
    {
        using var s = new PlanningScenario(places: places);
        int id = s.Room.Id;
        await s.SubmitAsync(Manager, Member);
        Assert.Equal(RoomOutcome.Invalid, (await s.Recommendations.GenerateAsync(id, Manager, Generate)).Fail!.Outcome);
        await s.SubmitAsync(Third);
        Assert.Equal(RoomOutcome.Forbidden, (await s.Recommendations.GenerateAsync(id, Member, Generate)).Fail!.Outcome);
        Assert.Equal(RoomOutcome.Invalid, (await s.Recommendations.GenerateAsync(id, Manager, new())).Fail!.Outcome);
        Assert.Empty((await s.Recommendations.GetAsync(id, Member))!.Items);
        var first = (await s.Recommendations.GenerateAsync(id, Manager, Generate)).Payload!;
        Assert.Equal(Math.Min(3, places), first.Items.Count);
        Assert.Equal(places == 0 ? "noCandidates" : "saved", first.State);
        var repeat = (await s.Recommendations.GenerateAsync(id, Manager, Generate)).Payload!;
        Assert.Equal(first.Items.Select(x => (x.Id, x.Rank, x.Match)), repeat.Items.Select(x => (x.Id, x.Rank, x.Match)));
        Assert.Equal(RoomOutcome.Invalid, (await s.Recommendations.GenerateAsync(id, Manager, new(Regenerate: true))).Fail!.Outcome);
        Assert.Equal(first.Items.Count, await s.Db.Recommendations.CountAsync());
        Assert.Equal(places == 0 ? "prefs" : "recs", await s.Db.Rooms.Select(r => r.Stage).SingleAsync());
    }

    [Fact]
    public async Task FailedWriteCanRetryAndLostResponseReplaysTheSavedSet()
    {
        using var s = new PlanningScenario();
        await s.SubmitAsync(Manager, Member, Third);
        var id = s.Room.Id;
        await s.Db.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER fail_save BEFORE INSERT ON recommendations BEGIN SELECT RAISE(ABORT, 'test failure'); END;");
        var failed = await s.Recommendations.GenerateAsync(id, Manager, Generate);
        Assert.Equal(RoomOutcome.Conflict, failed.Fail!.Outcome);
        Assert.Empty(await s.Db.Recommendations.ToListAsync());
        await s.Db.Database.ExecuteSqlRawAsync("DROP TRIGGER fail_save");
        var retry = await s.Recommendations.GenerateAsync(id, Manager, Generate);
        Assert.Equal(3, retry.Payload!.Items.Count);
        var replay = await s.Recommendations.GenerateAsync(id, Manager, Generate);
        Assert.Equal(retry.Payload.Items.Select(i => i.Id), replay.Payload!.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task ConcurrentClickDoesNotRankTwiceAndStaleSubmissionCannotChangeTheGroup()
    {
        var ranker = new PausedRanker();
        using var s = new PlanningScenario(ranker: ranker);
        await s.SubmitAsync(Manager, Member, Third);
        var id = s.Room.Id;
        var first = s.Recommendations.GenerateAsync(id, Manager, Generate);
        await ranker.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var duplicate = await s.Recommendations.GenerateAsync(id, Manager, Generate);
        Assert.Equal(RoomOutcome.Conflict, duplicate.Fail!.Outcome);
        Assert.Equal(RoomOutcome.Conflict, (await s.Preferences.SaveAsync(id, Member, Answer(false, 99))).Outcome);
        ranker.Resume.SetResult();
        Assert.Equal(3, (await first).Payload!.Items.Count);
        Assert.Equal(1, ranker.Calls);
    }

    [Fact]
    public async Task SuccessfulShortlistBlocksStaleInviteAndCodeEvenIfAnOldPendingRowExists()
    {
        using var s = new PlanningScenario();
        await s.SubmitAsync(Manager, Member, Third);
        var id = s.Room.Id;
        var result = await s.Recommendations.GenerateAsync(id, Manager, Generate);
        Assert.NotNull(result.Payload);
        s.Db.RoomMembers.Add(new RoomMember { RoomId = id, UserId = 7, Status = "invited" });
        await s.Db.SaveChangesAsync();
        Assert.NotEqual(RoomOutcome.Ok, (await s.Membership.AcceptAsync(id, 7)).Outcome);
        Assert.NotEqual(RoomOutcome.Ok, (await s.Membership.JoinAsync(s.Room.JoinCode, 7)).Outcome);
        Assert.Null(await s.Rooms.GetInvitationPreviewAsync(s.Room.JoinCode, 7, default));
        Assert.Equal(3, await s.Db.Recommendations.CountAsync());
    }

    [Fact]
    public async Task OutsidersAndGuestsCannotGenerateAndEventsKeepTheirOwnFlow()
    {
        using var s = new PlanningScenario();
        var id = s.Room.Id;
        await s.Db.Rooms.ExecuteUpdateAsync(u => u.SetProperty(r => r.GatherType, "other"));
        await s.Db.RoomMembers.Where(m => m.UserId == Third).ExecuteUpdateAsync(u => u.SetProperty(m => m.Role, "guest"));
        Assert.Equal(RoomOutcome.NotFound, (await s.Recommendations.GenerateAsync(id, 99, Generate)).Fail!.Outcome);
        Assert.Equal(RoomOutcome.NotFound, (await s.Recommendations.GenerateAsync(id, Third, Generate)).Fail!.Outcome);
        Assert.Equal("event", (await s.Recommendations.GenerateAsync(id, Manager, Generate)).Payload!.State);
        Assert.Equal(RoomOutcome.Invalid, (await s.Membership.ContinueWithoutPendingAsync(id, Manager, default)).Outcome);
        Assert.False(await s.Db.Recommendations.AnyAsync());
    }

    [Fact]
    public async Task SavedRuleFallbackIsFinalEvenAfterVotingAndCompletion()
    {
        using var s = new PlanningScenario(ranker: new FallbackRanker());
        await s.SubmitAsync(Manager, Member, Third);
        var id = s.Room.Id;
        var first = (await s.Recommendations.GenerateAsync(id, Manager, Generate)).Payload!;
        Assert.All(first.Items, item => Assert.Equal("rules", item.RankedBy));
        foreach (var stage in new[] { "recs", "vote", "final", "done" })
        {
            await s.Db.Rooms.ExecuteUpdateAsync(u => u.SetProperty(r => r.Stage, stage));
            s.Db.ChangeTracker.Clear();
            var replay = (await s.Recommendations.GenerateAsync(id, Manager, Generate)).Payload!;
            Assert.Equal(first.Items.Select(i => i.Id), replay.Items.Select(i => i.Id));
            Assert.Equal(RoomOutcome.Invalid, (await s.Recommendations.GenerateAsync(id, Manager, new(Regenerate: true))).Fail!.Outcome);
            Assert.Equal(stage, await s.Db.Rooms.Select(r => r.Stage).SingleAsync());
        }
    }

    private sealed class FallbackRanker : IOptionRanker
    {
        public async Task<OptionRankingResult> RankAsync(OptionRankingRequest request, CancellationToken cancellationToken = default)
        {
            var rules = await new RuleRanker().RankAsync(request, cancellationToken);
            return rules with { Note = "Simulated fallback" };
        }
    }

    [Theory]
    [InlineData("cancelled", 0)]
    [InlineData("open", 3)]
    public async Task UnavailableSavedSessionDoesNotAuthorizeReplacement(string status, short booked)
    {
        using var s = new PlanningScenario();
        await s.SubmitAsync(Manager, Member, Third);
        int id = s.Room.Id;
        var saved = (await s.Recommendations.GenerateAsync(id, Manager, Generate)).Payload!;
        // Model a previously saved activity whose session has since become unavailable.
        await s.Db.Rooms.ExecuteUpdateAsync(u => u.SetProperty(r => r.GatherType, "activity"));
        var option = await s.Db.Recommendations.SingleAsync(r => r.Id == saved.Items[0].Id);
        option.PlaceId = null;
        option.Session = new ActivitySession { SessionDate = Day, Capacity = 3, SeatsBooked = booked, Status = status };
        await s.Db.SaveChangesAsync();
        s.Db.ChangeTracker.Clear();
        Assert.Equal(RoomOutcome.Invalid, (await s.Recommendations.GenerateAsync(id, Manager, new(Regenerate: true))).Fail!.Outcome);
        var replay = (await s.Recommendations.GenerateAsync(id, Manager, Generate)).Payload!;
        Assert.Equal(saved.Items.Select(i => i.Id), replay.Items.Select(i => i.Id));
        Assert.Equal(option.Session.Id, replay.Items[0].SessionId);
    }

    private sealed class PausedRanker : IOptionRanker
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Resume { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Calls { get; private set; }

        public async Task<OptionRankingResult> RankAsync(OptionRankingRequest request, CancellationToken cancellationToken = default)
        {
            Calls++;
            Started.TrySetResult();
            await Resume.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            return await new RuleRanker().RankAsync(request, cancellationToken);
        }
    }
}
