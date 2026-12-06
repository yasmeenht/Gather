namespace MasterpieceMVC.Services.Matching;

/// <summary>One saved vote: who (room_members.id) chose what (recommendations.id).</summary>
public sealed record BallotVote(int MemberId, int RecommendationId);

public enum TallyOutcome { Incomplete, Winner, Tied }

/// <summary>What a round adds up to. Leaders holds one id for a winner, several for a tie, none while incomplete.</summary>
public sealed record TallyResult(
    TallyOutcome Outcome,
    int? WinnerId,
    IReadOnlyList<int> Leaders,
    IReadOnlyDictionary<int, int> Counts,
    int Voted,
    int Total);

/// <summary>Exercise 8. Pure: no database, no clock. VotingService calls it when the last member votes.</summary>
public static class VoteTally
{
    public static TallyResult Count(
        IEnumerable<BallotVote> votes,
        IReadOnlyCollection<int> eligibleMemberIds,
        IReadOnlyCollection<int> allowedOptionIds)
    {
        var eligible = eligibleMemberIds.ToHashSet();
        var allowed = allowedOptionIds.ToHashSet();

        // Only members of this round, only options of this round, and one vote each (the latest wins).
        var valid = votes
            .Where(vote => eligible.Contains(vote.MemberId) && allowed.Contains(vote.RecommendationId))
            .GroupBy(vote => vote.MemberId)
            .Select(group => group.Last())
            .ToList();

        // Every allowed option gets a count, 0 included.
        var counts = allowed.ToDictionary(id => id, id => valid.Count(vote => vote.RecommendationId == id));
        var total = eligible.Count;

        // Nobody to vote, nothing to vote for, or someone still missing: no result yet.
        if (total == 0 || allowed.Count == 0 || valid.Count < total)
            return new TallyResult(TallyOutcome.Incomplete, null, [], counts, valid.Count, total);

        var max = counts.Values.Max();
        var leaders = counts.Where(pair => pair.Value == max).Select(pair => pair.Key).Order().ToList();

        return leaders.Count == 1
            ? new TallyResult(TallyOutcome.Winner, leaders[0], leaders, counts, valid.Count, total)
            : new TallyResult(TallyOutcome.Tied, null, leaders, counts, valid.Count, total);
    }
}
