using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Mvc;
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

    private static async Task<RoomVotingDto> Summary(PlanningScenario s, int user)
    {
        var room = Assert.IsType<RoomDto>(Assert.Single((await s.As(user).Get(default)).Rooms));
        Assert.Empty(room.Votes);
        Assert.NotNull(room.Voting);
        Assert.Equal(room.Members.Count(m => m.Voted), room.Voting.Voted);
        return room.Voting;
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
        Assert.Equal(new RoomVotingDto(1, "decided", true, false, 3, 3, true, "lockPlan"), await Summary(s, Manager));
        Assert.Equal("viewResults", (await Summary(s, Member)).NextAction);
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
        Assert.IsType<NoContentResult>(await s.As(Manager).LockPlan(id, new(ids[0], Day, new TimeOnly(13, 0)), default));
        Assert.Equal("viewPlan", (await Summary(s, Member)).NextAction);
    }

    [Fact]
    public async Task TiedRoundsStayAnonymousAndRevoteStartsWithZeroParticipation()
    {
        using var s = new PlanningScenario();
        var ids = await OpenAsync(s);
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
            Assert.Equal(round == 1 ? "startRevote" : "resolveTie", (await Summary(s, Manager)).NextAction);
            if (round == 2)
            {
                Assert.True(status.ManagerPicks);
                Assert.Equal(ids[1], await s.Voting.FindWinnerAsync(s.Room.Id, ids[1]));
                break;
            }
            Assert.Equal(RoomOutcome.Ok, (await s.Voting.RevoteAsync(s.Room.Id, Manager)).Outcome);
            s.Db.ChangeTracker.Clear();
            Assert.Equal(new RoomVotingDto(2, "open", false, true, 3, 0, false, "vote"), await Summary(s, Manager));
        }
    }
}
