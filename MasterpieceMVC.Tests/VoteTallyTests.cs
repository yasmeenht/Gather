using MasterpieceMVC.Services.Matching;

namespace MasterpieceMVC.Tests;

/// <summary>Exercise 8: a round is incomplete, has one winner, or ties between leaders.</summary>
public class VoteTallyTests
{
    // room_members.id 1-4 are the joined members; recommendation ids 10, 20, 30 are the options.
    private static readonly int[] Members = [1, 2, 3, 4];
    private static readonly int[] Options = [10, 20, 30];

    private static BallotVote V(int member, int option) => new(member, option);

    [Fact]
    public void TwoTwo_IsATie_BetweenTheTwoLeaders()
    {
        var result = VoteTally.Count([V(1, 10), V(2, 10), V(3, 20), V(4, 20)], Members, Options);

        Assert.Equal(TallyOutcome.Tied, result.Outcome);
        Assert.Null(result.WinnerId);
        Assert.Equal(new[] { 10, 20 }, result.Leaders);
    }

    [Fact]
    public void ThreeOne_HasAWinner()
    {
        var result = VoteTally.Count([V(1, 10), V(2, 10), V(3, 10), V(4, 20)], Members, Options);

        Assert.Equal(TallyOutcome.Winner, result.Outcome);
        Assert.Equal(10, result.WinnerId);
        Assert.Equal(3, result.Counts[10]);
        Assert.Equal(0, result.Counts[30]);      // every allowed option is counted, even with 0
    }

    [Fact]
    public void ThreeOfFour_IsIncomplete()
    {
        var result = VoteTally.Count([V(1, 10), V(2, 20), V(3, 10)], Members, Options);

        Assert.Equal(TallyOutcome.Incomplete, result.Outcome);
        Assert.Equal(3, result.Voted);
        Assert.Equal(4, result.Total);
        Assert.Empty(result.Leaders);
    }

    [Fact]
    public void VoteByANonMember_IsIgnored()
    {
        var result = VoteTally.Count([V(1, 10), V(2, 10), V(3, 20), V(4, 30), V(99, 20)], Members, Options);

        Assert.Equal(4, result.Voted);
        Assert.Equal(1, result.Counts[20]);
        Assert.Equal(10, result.WinnerId);
    }

    [Fact]
    public void VoteForAnOptionOutsideTheRound_IsIgnored()
    {
        // A revote between 10 and 20: member 4's vote for 30 doesn't count, so the round isn't complete.
        var result = VoteTally.Count([V(1, 10), V(2, 20), V(3, 10), V(4, 30)], Members, [10, 20]);

        Assert.Equal(TallyOutcome.Incomplete, result.Outcome);
        Assert.False(result.Counts.ContainsKey(30));
    }

    [Fact]
    public void NoMembers_IsIncomplete_AndDoesNotThrow()
    {
        var result = VoteTally.Count([], [], Options);

        Assert.Equal(TallyOutcome.Incomplete, result.Outcome);
    }
}
