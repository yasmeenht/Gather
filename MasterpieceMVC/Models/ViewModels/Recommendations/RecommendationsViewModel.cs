using MasterpieceMVC.Models.ViewModels.Shared;
using MasterpieceMVC.Services.Matching;

namespace MasterpieceMVC.Models.ViewModels.Recommendations;

/// <summary>
/// The saved top 3. Scores and budgets are never here: in a small group they could give away someone's answers.
/// </summary>
public class RecommendationsViewModel
{
    public string RoomId { get; set; } = "";
    public string RoomName { get; set; } = "";
    public bool IsManager { get; set; }
    public bool VotingHasStarted { get; set; }
    public List<string> Summary { get; set; } = [];
    public List<OptionViewModel> Options { get; set; } = [];
    public List<OptionFactRow> CompareRows { get; set; } = [];

    public WhyTheseViewModel Why { get; set; } = null!;

    /// <summary>Set instead of the full page when there are only one or two options, or none.</summary>
    public FewOptionsViewModel? Few { get; set; }
    /// <summary>Set when there is nothing to show yet.</summary>
    public PlanWaitingViewModel? Waiting { get; set; }
}

/// <summary>"Why these 3". RankedBy is "groq", "fake" or "rules".</summary>
public record WhyTheseViewModel(int Count, string RankedBy, int ScoringVersion);

/// <summary>The combine animation. It tells only facts that everyone may know.</summary>
public class CombineViewModel
{
    public string RoomId { get; set; } = "";
    public List<CombineMemberViewModel> Members { get; set; } = [];
    public int People { get; set; }
    public bool HasSharedTime { get; set; }
    public int Options { get; set; }
    public string ReadyText => Options == 1 ? "Your best match is ready." : $"Your top {Options} are ready.";

    public bool IsManager { get; set; }
    public FewOptionsViewModel? Few { get; set; }
    public PlanWaitingViewModel? Waiting { get; set; }
}

public record CombineMemberViewModel(AvatarViewModel Avatar, string FirstName, bool Submitted);
