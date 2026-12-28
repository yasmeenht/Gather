using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.ViewModels.Shared;
using MasterpieceMVC.Services.Rooms;

namespace MasterpieceMVC.Models.ViewModels.Rooms;

/// <summary>The room page of a member.</summary>
public class RoomDetailsViewModel
{
    public RoomDto Room { get; set; } = null!;
    public GatherTypeInfo Type { get; set; } = null!;
    /// <summary>The colours of the card at the top.</summary>
    public string CardStyle { get; set; } = "";
    public RoomStatus Status { get; set; } = null!;
    public MemberDto Me { get; set; } = null!;
    public MemberDto Host { get; set; } = null!;
    public bool IsManager { get; set; }

    public List<MemberDto> Joined { get; set; } = [];
    public int Pending { get; set; }
    public int Submitted { get; set; }
    /// <summary>Submitted preferences of the joined members, in percent.</summary>
    public int Percent { get; set; }

    /// <summary>The position of the room in RoomStageInfo.All.</summary>
    public int StageIndex { get; set; }
    public List<GroupFact> GroupFacts { get; set; } = [];
    public int Conversations { get; set; }
    /// <summary>The link people join with. Only the manager has it.</summary>
    public string? JoinLink { get; set; }

    /// <summary>Set after the partner of the locked plan cancelled or refused.</summary>
    public CancelledPlanViewModel? Cancelled { get; set; }
    /// <summary>The Gather this one was started from.</summary>
    public ReplacedRoom? Replaces { get; set; }
    /// <summary>Activities only. Null when nobody said.</summary>
    public byte? YoungestAge { get; set; }
    public bool CanSetAge => IsManager && Room.Type == "activity" && Room.Stage is "setup" or "prefs";

    public bool IsEvent => Room.Type == "other";
    public bool CanRemind => Me.Host && (Room.Stage is "setup" or "prefs" or "recs");
    public bool HasNextPage => Status.Link != Helpers.PageLinks.Room(Room.Id);
}

/// <summary>One line of "What the group has so far". It never says what one person chose.</summary>
public record GroupFact(string Label, string Value, string Icon);

/// <summary>The invitation page, for an invited person or for someone with the join link.</summary>
public class InvitationViewModel
{
    public string RoomId { get; set; } = "";
    public string RoomName { get; set; } = "";
    /// <summary>Set when the person came with the join link.</summary>
    public string? JoinCode { get; set; }
    /// <summary>False for a join link without a personal invitation: there is nothing to decline.</summary>
    public bool IsInvited { get; set; }
    /// <summary>An invitation to a planned event: the person only answers "going" or "can't go".</summary>
    public bool IsEventGuest { get; set; }
    public string Area { get; set; } = "";
    public string Window { get; set; } = "";
    public GatherTypeInfo Type { get; set; } = null!;
    public PhotoViewModel Photo { get; set; } = null!;
    public AvatarViewModel? Host { get; set; }
    public List<AvatarViewModel> Joined { get; set; } = [];
}

/// <summary>"Your RSVP" for an event guest, or the totals for the manager. Used by the room and the final plan.</summary>
public record RsvpViewModel(RoomDto Room, string ReturnTo);
