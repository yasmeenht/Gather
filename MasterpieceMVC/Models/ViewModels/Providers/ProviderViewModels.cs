using MasterpieceMVC.Services.Tours;
using MasterpieceMVC.Models.Dtos.Providers;
using MasterpieceMVC.Models.ViewModels.FinalPlan;
using MasterpieceMVC.Models.ViewModels.Shared;

namespace MasterpieceMVC.Models.ViewModels.Providers;

/// <summary>The details dialog of a partner or place: photos, menu, matched session, local guides and facts.</summary>
public class ProviderDetailsViewModel
{
    public ProviderDto Provider { get; set; } = null!;
    public string Category { get; set; } = "";
    public string Location { get; set; } = "";
    public string? Story { get; set; }
    public List<(string Label, string Value)> Facts { get; set; } = [];

    public bool ShowMenu { get; set; }
    public bool ShowSessions { get; set; }
    /// <summary>The session that was saved with the group's option: "Sat 12 Dec · 18:00".</summary>
    public string? Session { get; set; }
    public int GroupSize { get; set; }
    public bool PlanIsLocked { get; set; }
    /// <summary>Only for a destination.</summary>
    public GuideListViewModel? Guides { get; set; }
    /// <summary>The tour in the group's plan, and the other tours of this guide.</summary>
    public TourFacts? Tour { get; set; }
    public List<TourFacts> Tours { get; set; } = [];
    /// <summary>Only when the locked plan includes this provider.</summary>
    public ReservationStateViewModel? Reservation { get; set; }
}

/// <summary>Local guides for a trip, with the two filters.</summary>
public class GuideListViewModel
{
    public int? RoomId { get; set; }
    /// <summary>A fixed place: the guides of one destination. Empty: the place can be chosen.</summary>
    public string Place { get; set; } = "";
    public string? ChosenPlace { get; set; }
    public string? Language { get; set; }
    public List<string> Places { get; set; } = [];
    public List<string> Languages { get; set; } = [];
    public List<GuideCardViewModel> Guides { get; set; } = [];
}

public class GuideCardViewModel
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Scope { get; set; }
    /// <summary>What the guide entered. Null when they did not say.</summary>
    public int? Years { get; set; }
    public string Languages { get; set; } = "";
    public ProviderPhotoDto? Photo { get; set; }
    public List<ProviderGuidePlaceDto> Places { get; set; } = [];
    public List<TourFacts> Tours { get; set; } = [];
    public ReservationStateViewModel? Reservation { get; set; }
}
