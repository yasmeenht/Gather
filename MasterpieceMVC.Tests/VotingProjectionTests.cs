using MasterpieceMVC.Models.ViewModels.Voting;
using MasterpieceMVC.Controllers;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

public class VotingProjectionTests
{
    private static async Task<int[]> OpenAsync(PlanningScenario s)
    {
        await s.SubmitAsync(Manager, Member, Third);
        var result = await s.Recommendations.GenerateAsync(s.Room.Id, Manager, new(Generate: true));
        s.Db.ChangeTracker.Clear();
        Assert.Equal(RoomOutcome.Ok, (await s.Voting.OpenAsync(s.Room.Id, Manager, "Dana")).Outcome);
        s.Db.ChangeTracker.Clear();
        return result.Payload!.Items.Select(i => i.Id).ToArray();
    }

    private static async Task Cast(PlanningScenario s, int user, int choice)
    {
        Assert.Equal(RoomOutcome.Ok, (await s.Voting.CastAsync(s.Room.Id, user, choice)).Outcome);
        s.Db.ChangeTracker.Clear();
    }

    private static async Task<RoomVotingDto> Summary(PlanningScenario s, int user, string? expected = "open")
    {
        var room = Assert.IsType<RoomDto>(Assert.Single((await s.Rooms.GetForUserAsync(user, "Member " + user, default)).Rooms));
        Assert.Equal(expected, room.VoteOutcome);
        Assert.Empty(room.Votes);
        var json = JsonSerializer.SerializeToElement<RoomListItem>(room, JsonSerializerOptions.Web);
        Assert.Empty(json.GetProperty("votes").EnumerateObject());
        if (expected != null) Assert.Equal(expected, json.GetProperty("voteOutcome").GetString());
        else Assert.False(json.TryGetProperty("voteOutcome", out _));
        foreach (var key in new[] { "counts", "mine", "votedBy", "recommendationId", "allowed", "top" })
            Assert.DoesNotContain(JsonSerializer.Serialize(key), json.GetRawText());
        Assert.NotNull(room.Voting);
        Assert.Equal(room.Members.Count(m => m.Voted), room.Voting.Voted);
        return room.Voting;
    }

    [Fact]
    public async Task LeavingAfterFinalizationCannotRevealABallotOrChangeTheWinner()
    {
        using var s = new PlanningScenario();
        int id = s.Room.Id;
        var ids = await OpenAsync(s);
        int member = await s.Db.RoomMembers.Where(m => m.UserId == Third).Select(m => m.Id).SingleAsync();
        await Cast(s, Manager, ids[1]);
        await Cast(s, Member, ids[0]);
        Assert.Equal(RoomOutcome.Conflict, (await s.Membership.RevokeMemberAsync(id, Manager, member, true)).Outcome);
        await Cast(s, Third, ids[0]);
        var before = await s.Voting.GetAsync(id, Manager);
        Assert.Equal(new[] { 2, 1, 0 }, before!.Counts);
        Assert.IsType<RedirectResult>(await s.Page<VotingController>(Manager).Lock(id, new LockPlanViewModel { RecommendationId = ids[0], Date = Day, Time = new TimeOnly(12, 0) }, default));
        s.Db.ChangeTracker.Clear();
        // Nobody is taken out of a decided group any more, but an account can still leave the list in another way.
        Assert.Equal(RoomOutcome.Conflict, (await s.Membership.RevokeMemberAsync(id, Manager, member, true)).Outcome);
        await s.Db.RoomMembers.Where(row => row.Id == member).ExecuteUpdateAsync(set => set.SetProperty(row => row.Status, "revoked"));
        s.Db.ChangeTracker.Clear();
        var after = await s.Voting.GetAsync(id, Manager);
        Assert.Equal(before.Counts, after!.Counts);
        Assert.Equal(before.Winner, after.Winner);
        Assert.Equal(ids[0], await s.Voting.FindWinnerAsync(id, null));
        Assert.DoesNotContain("u" + Third, after.VotedBy);
        Assert.Empty(after.Votes);
        Assert.Null(await s.Voting.GetAsync(id, Third));
    }

    [Fact]
    public async Task CompletedRoundKeepsParticipationAndOnlyExposesTotals()
    {
        using var s = new PlanningScenario();
        int id = s.Room.Id;
        var ids = await OpenAsync(s);
        await Cast(s, Manager, ids[0]);
        Assert.Equal("vote", (await Summary(s, Member)).NextAction);
        Assert.Equal("viewVoting", (await Summary(s, Manager)).NextAction);
        var open = await s.Voting.GetAsync(id, Member);
        Assert.Null(open!.Counts);
        Assert.Empty(open.Votes);
        Assert.Equal(0, (await s.Voting.GetAsync(id, Manager))!.Votes["me"]);
        await Cast(s, Member, ids[0]);
        await Cast(s, Third, ids[0]);
        Assert.Equal(new RoomVotingDto(1, "decided", true, false, 3, 3, true, "lockPlan"), await Summary(s, Manager, "winner"));
        Assert.Equal("viewResults", (await Summary(s, Member, "winner")).NextAction);
        foreach (int user in new[] { Manager, Member, Third })
        {
            var closed = await s.Voting.GetAsync(id, user);
            Assert.Empty(closed!.Votes);
            Assert.Null(closed.Mine);
            Assert.Equal(3, closed.VotedBy.Count);
            Assert.Equal(new[] { 3, 0, 0 }, closed.Counts);
            Assert.Equal(0, closed.Winner);
        }
        Assert.Equal(ids, (await s.Recommendations.GenerateAsync(id, Manager, new(Generate: true))).Payload!.Items.Select(i => i.Id));
        Assert.IsType<RedirectResult>(await s.Page<VotingController>(Manager).Lock(id, new LockPlanViewModel { RecommendationId = ids[0], Date = Day, Time = new TimeOnly(12, 0) }, default));
        Assert.Equal("viewPlan", (await Summary(s, Member, null)).NextAction);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TiedRoundsStayAnonymousAndRevoteStartsWithZeroParticipation(bool matchBreaksTie)
    {
        using var s = new PlanningScenario();
        var ids = await OpenAsync(s);
        if (matchBreaksTie)
            await s.Db.Recommendations.Where(r => r.Id == ids[0]).ExecuteUpdateAsync(u => u.SetProperty(r => r.MatchScore, (byte)100));
        for (int round = 1; round <= 2; round++)
        {
            await Cast(s, Manager, ids[0]);
            await Cast(s, Member, ids[1]);
            await Cast(s, Third, ids[2]);
            var status = await s.Voting.GetAsync(s.Room.Id, Manager);
            Assert.True(status!.Tie);
            Assert.Empty(status.Votes);
            Assert.Null(status.Mine);
            Assert.Equal(new[] { 1, 1, 1 }, status.Counts);
            var outcome = round == 1 ? "revote" : matchBreaksTie ? "winner" : "managerPicks";
            var action = round == 1 ? "startRevote" : matchBreaksTie ? "lockPlan" : "chooseWinner";
            Assert.Equal(action, (await Summary(s, Manager, outcome)).NextAction);
            Assert.Equal("viewResults", (await Summary(s, Member, outcome)).NextAction);
            if (round == 2)
            {
                Assert.Equal(!matchBreaksTie, status.ManagerPicks);
                Assert.Equal(matchBreaksTie ? ids[0] : ids[1], await s.Voting.FindWinnerAsync(s.Room.Id, ids[1]));
                break;
            }
            Assert.Equal(RoomOutcome.Ok, (await s.Voting.RevoteAsync(s.Room.Id, Manager)).Outcome);
            s.Db.ChangeTracker.Clear();
            Assert.Equal(new RoomVotingDto(2, "open", false, true, 3, 0, false, "vote"), await Summary(s, Manager));
        }
    }
}
