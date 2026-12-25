using System.ComponentModel.DataAnnotations;
using MasterpieceMVC.Models.Dtos.Requests;

namespace MasterpieceMVC.Models.ViewModels.FinalPlan;

/// <summary>What the group can do with one provider now: ask, wait for the answer, or read it.</summary>
public class ReservationStateViewModel
{
    public string RoomId { get; set; } = "";
    public int PartnerId { get; set; }
    public string ProviderName { get; set; } = "";
    public bool IsGuide { get; set; }
    /// <summary>The manager may ask when there is no request yet, or the last one was declined.</summary>
    public bool CanAsk { get; set; }
    /// <summary>The session itself was cancelled, so asking again makes no sense.</summary>
    public bool SessionGone { get; set; }
    /// <summary>The newest request to this provider.</summary>
    public RoomReservationDto? Request { get; set; }
}

/// <summary>The request dialog. Only the note and the language come from the form; the rest is read from the locked plan.</summary>
public class ReserveViewModel
{
    public string RoomId { get; set; } = "";
    public int PartnerId { get; set; }

    [StringLength(2000)]
    public string? Note { get; set; }
    /// <summary>The language that was chosen in the list of guides.</summary>
    public string? Language { get; set; }

    public string ProviderName { get; set; } = "";
    public bool IsGuide { get; set; }
    public string RoomName { get; set; } = "";
    public string Place { get; set; } = "";
    public string Occasion { get; set; } = "";
    public string ManagerName { get; set; } = "";
    public short GroupSize { get; set; }
    /// <summary>Restaurants and guides are asked for the locked day and time only.</summary>
    public bool UsesLockedTime { get; set; }
    /// <summary>False when the plan has no locked time, so nothing can be sent.</summary>
    public bool HasTime { get; set; }
    public string When { get; set; } = "";
    /// <summary>The group's own day and time, only when the activity session is at another time.</summary>
    public string? PlanWhen { get; set; }
    public string? GuideRate { get; set; }
    /// <summary>Set when the plan is a guided tour; its guide is the only one who can be asked.</summary>
    public MasterpieceMVC.Services.Tours.TourFacts? Tour { get; set; }
    public bool IsDeparture { get; set; }
    /// <summary>Restaurant: the average price now, and the offer inside it.</summary>
    public string? MealPrice { get; set; }
    public string? MealOffer { get; set; }

    // Sent to the service, never read from the form.
    public DateOnly Date { get; set; }
    public TimeOnly Time { get; set; }
    public int? SessionId { get; set; }
    public int? GuidePlaceId { get; set; }
    public int? LanguageId { get; set; }
}
