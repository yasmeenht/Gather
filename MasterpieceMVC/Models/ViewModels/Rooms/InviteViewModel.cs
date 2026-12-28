using MasterpieceMVC.Models.ViewModels.Shared;

namespace MasterpieceMVC.Models.ViewModels.Rooms;

/// <summary>The invite page. Members who are not the manager only see who is in the room.</summary>
public class InviteViewModel
{
    public string RoomId { get; set; } = "";
    public string RoomName { get; set; } = "";
    public bool IsManager { get; set; }
    public bool IsEvent { get; set; }
    public string JoinLink { get; set; } = "";
    public List<ContactViewModel> Contacts { get; set; } = [];
    public List<InvitedMemberViewModel> Members { get; set; } = [];
    public int Joined { get; set; }
    public int Pending { get; set; }
    /// <summary>Before matching starts, the manager may stop waiting for unanswered invitations.</summary>
    public bool CanContinueWithout { get; set; }
    /// <summary>After the top 3, a plan that ended or an event without a confirmed organiser, nobody new can come in.</summary>
    public bool CanInvite { get; set; }
}

/// <summary>Someone from the manager's other rooms. State is "Invite", "Sent" or "In room".</summary>
public record ContactViewModel(int UserId, string Name, string Initials, string Color, string State);

public record InvitedMemberViewModel(string Name, string Initials, string Color, bool IsManager, bool IsMe, bool Joined, int? CancelId, int? RemoveId);
