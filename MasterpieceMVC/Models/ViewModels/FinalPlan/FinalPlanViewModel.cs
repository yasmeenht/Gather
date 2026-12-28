using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.ViewModels.Providers;
using MasterpieceMVC.Models.ViewModels.Shared;

namespace MasterpieceMVC.Models.ViewModels.FinalPlan;

/// <summary>The locked plan of a room: the winning place, or the accepted event offer.</summary>
public class FinalPlanViewModel
{
    public RoomDto Room { get; set; } = null!;
    public bool IsManager { get; set; }
    public bool IsEventGuest { get; set; }
    public bool IsEvent => Room.EventPlan is not null;
    public bool IsDone => Room.Stage == "done";
    /// <summary>The planned day while it is still ahead: until then the plan cannot be completed.</summary>
    public DateOnly? DayAhead => (IsEvent ? Room.StartDate : Room.PlannedDate) is { } day && day > MasterpieceMVC.Services.Partners.PartnerVisibility.AmmanToday() ? day : null;

    public string Name { get; set; } = "";
    public string Area { get; set; } = "";
    public string Price { get; set; } = "";
    public PhotoViewModel Photo { get; set; } = null!;
    /// <summary>"Decided by 4 people" or "Picked by the manager".</summary>
    public string Decision { get; set; } = "";
    /// <summary>Why the group chose this place, or what the event offer includes.</summary>
    public List<string> Reasons { get; set; } = [];
    public List<string> Chips { get; set; } = [];
    public string DirectionsLink { get; set; } = "";
    public int Conversations { get; set; }

    /// <summary>The place with its details dialog. Null for an event.</summary>
    public OptionViewModel? Option { get; set; }
    /// <summary>Null when this place cannot be asked for a reservation.</summary>
    public ReservationStateViewModel? Reservation { get; set; }

    /// <summary>Set after the partner cancelled the session of this plan.</summary>
    public CancelledPlanViewModel? Cancelled { get; set; }

    /// <summary>Only for a trip.</summary>
    public GuideListViewModel? Guides { get; set; }
    public int GuideCount { get; set; }
    public string GuideTitle { get; set; } = "";
    public string GuideText { get; set; } = "";
}
