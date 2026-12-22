using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.Dtos.Rooms;

/// <summary>
/// GET /api/rooms/{id}/voting, in the shape vote.js's getVotingStatus builds. Indexes are recommendations.rank - 1;
/// member keys are "me" or "u" + user id, like /api/rooms. While the round is open: who voted and my own
/// choice only (Counts null, Votes holds "me" alone). After it closes: aggregate results only.
/// </summary>
public record VotingStatusDto(
    int? Round,
    string? Status,                                 // open, tied, decided; null before voting
    bool Revote,                                    // this round is the revote between tied leaders
    IReadOnlyList<int> Allowed,                     // the indexes in this round
    int Total,                                      // joined members
    int Voted,
    IReadOnlyList<string> VotedBy,
    int? Mine,
    bool Complete,
    IReadOnlyList<int>? Counts,                     // votes per index; null while open (the seal)
    IReadOnlyList<int> Top,                         // leader indexes once closed
    bool Tie,
    int? Winner,
    bool ManagerPicks,
    string? TieBreak,                               // "match", "manager" or null
    IReadOnlyList<int>? MatchScores)
{
    // Keep the legacy shape without accepting a map of other members' ballots.
    public IReadOnlyDictionary<string, int> Votes => !Complete && Mine is int index
        ? new Dictionary<string, int> { ["me"] = index }
        : new Dictionary<string, int>();
}

/// <summary>POST /voting/cast: my choice. Who votes always comes from the cookie, never the body.</summary>
public record CastVoteRequest([Range(1, int.MaxValue)] int RecommendationId, [Range(1, int.MaxValue)] int? Round = null);
