using MasterpieceMVC.Models.ViewModels.Shared;
using MasterpieceMVC.Services.Matching;

namespace MasterpieceMVC.Models.ViewModels.Voting;

/// <summary>
/// The voting page as one member may see it. While the round is open there are no totals: the page only knows
/// who has voted and this member's own choice.
/// </summary>
public class VotingViewModel
{
    public string RoomId { get; set; } = "";
    public string RoomName { get; set; } = "";
    public bool IsManager { get; set; }

    /// <summary>Posted back with a vote, so an old page cannot vote in a newer round.</summary>
    public int? Round { get; set; }
    public bool IsRevote { get; set; }
    public bool Complete { get; set; }
    public int Voted { get; set; }
    public int Total { get; set; }
    public List<VoterViewModel> Voters { get; set; } = [];

    public List<VotingOptionViewModel> Options { get; set; } = [];
    public VotingOptionViewModel? Winner { get; set; }

    /// <summary>A tie that is not settled yet.</summary>
    public bool Tie { get; set; }
    /// <summary>The revote tied too and the options match equally well, so the manager chooses.</summary>
    public bool ManagerPicks { get; set; }
    /// <summary>The revote tied and the better match won.</summary>
    public bool WonByMatch { get; set; }
    public List<VotingOptionViewModel> Leaders { get; set; } = [];

    /// <summary>Options that still matter for the result but can no longer be booked.</summary>
    public List<VotingOptionViewModel> Lost { get; set; } = [];
    public bool CanRestart { get; set; }

    public List<VotingOptionViewModel> Compared { get; set; } = [];
    public List<OptionFactRow> CompareRows { get; set; } = [];
}

public record VoterViewModel(AvatarViewModel Avatar, bool HasVoted);

public class VotingOptionViewModel
{
    public int Id { get; set; }
    public int Index { get; set; }
    public OptionViewModel Option { get; set; } = null!;
    public bool InThisRound { get; set; }
    public bool IsMine { get; set; }
    public bool IsWinner { get; set; }
    public bool Unavailable { get; set; }
    public bool CanVote { get; set; }
    /// <summary>Only after the round has closed.</summary>
    public int? Votes { get; set; }
    public decimal Percent { get; set; }
}

/// <summary>The page when a room has no saved option.</summary>
public class NoOptionsViewModel
{
    public string RoomId { get; set; } = "";
    public string RoomName { get; set; } = "";
    public string? Message { get; set; }
}
