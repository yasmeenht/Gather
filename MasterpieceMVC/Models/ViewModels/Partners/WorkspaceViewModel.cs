using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Requests;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Partners;

namespace MasterpieceMVC.Models.ViewModels.Partners;

public sealed record Moderation(string Status, string? Reason, bool ReviewRequested) { public bool Hidden => Status == "hidden"; }
public sealed record WorkspaceMenuCategory(int Id, string Name);
public sealed record WorkspaceMenuItem(int Id, int CategoryId, string Name, string? Description, decimal Price, string? Url,
    bool Popular, bool SoldOut, IReadOnlyList<string> Tags, bool HiddenByOwner, Moderation Moderation);
public sealed record WorkspaceMenu(IReadOnlyList<WorkspaceMenuCategory> Categories, IReadOnlyList<WorkspaceMenuItem> Items)
{
    public static readonly WorkspaceMenu Empty = new([], []);
}
public sealed record WorkspaceActivity(int Id, string Name, string Category, string Description, decimal Price, short Duration,
    short MinGroup, short MaxGroup, byte MinAge, string Mode, string? Url, string Status, IReadOnlyList<string> Tags, Moderation Moderation);
public sealed record WorkspaceSession(int Id, int ActivityId, DateOnly Date, TimeOnly Time, short Capacity, short Booked, string Status)
{
    public int Left => Math.Max(0, Capacity - Booked);
    public bool Cancelled => Status == "cancelled";
    public string When => $"{PageText.ShortDay(Date)} · {PartnerText.Clock(Time)}";
}
public sealed record WorkspaceOffer(int Id, string Title, string Description, byte Percent, int? MenuItemId, DateOnly Start, DateOnly End,
    bool Ended, Moderation Moderation)
{
    public string Status(DateOnly today) => Ended || End < today ? "expired" : Start > today ? "scheduled" : "active";
}
public sealed record WorkspaceGuidePlace(int Id, int PlaceId, string Name, decimal Price, string RateUnit, decimal? Duration, string Notes,
    string Offer, Moderation Moderation)
{
    public string Rate => Price == 0 ? "Price by agreement" : $"{PageText.Number(Price)} JD / {(RateUnit is "hour" or "session" ? RateUnit : "group")}";
}
public sealed record WorkspaceService(string Scope, string Pricing, string Availability)
{
    public static readonly WorkspaceService Empty = new("", "", "");
}
public sealed record WorkspaceDestination(int Id, string Name);
public sealed record WorkspaceListings(WorkspaceMenu Menu, IReadOnlyList<WorkspaceActivity> Activities, IReadOnlyList<WorkspaceSession> Sessions,
    IReadOnlyList<WorkspaceOffer> Offers, IReadOnlyList<WorkspaceGuidePlace> Places, WorkspaceService Service,
    IReadOnlyList<WorkspaceDestination> Destinations, int Count);
public sealed record WorkspacePhoto(int Id, string? Url, string? Scene, string? Palette, string? Caption, bool Cover);
public sealed record WorkspaceNotice(int Id, string Text);

public sealed record WorkspaceDay(string Name, bool Closed, string Open, string Close, string Rooftop)
{
    public static WorkspaceDay For(string name, PartnerHour? hour) => new(name, hour?.IsClosed ?? true,
        PartnerText.Clock(hour?.OpensAt), PartnerText.Clock(hour?.ClosesAt), PartnerText.Clock(hour?.RooftopOpensAt));
}

/// <summary>Something the partner still has to do before the listing can go live. Tab is where it is done.</summary>
public sealed record MissingItem(string Label, string Hint, string Tab);

/// <summary>The signed-in owner's workspace. Tab is the page that is open; the other options belong to one tab.</summary>
public sealed class WorkspaceViewModel
{
    public required Partner Partner { get; init; }
    public required PartnerTypeInfo Type { get; init; }
    public required string City { get; init; }
    public required ILookup<string, string> Tags { get; init; }
    public required IReadOnlyList<WorkspaceDay> Hours { get; init; }
    public required IReadOnlyList<WorkspacePhoto> Gallery { get; init; }
    public required IReadOnlyList<WorkspaceNotice> Notices { get; init; }
    public required IReadOnlyList<HubInquiryDto> Requests { get; init; }
    public required WorkspaceListings Listings { get; init; }
    public required SubscriptionStateDto Subscription { get; init; }
    public EventSectionsDto? Events { get; init; }

    public string Tab { get; set; } = "Profile";
    /// <summary>The filter chip of the offers and the sessions.</summary>
    public string Show { get; set; } = "";
    public int? CategoryId { get; set; }
    public int? ActivityId { get; set; }
    public IReadOnlyList<PartnerCityDto> Cities { get; set; } = [];
    public IReadOnlyList<int> ServiceCityIds { get; set; } = [];
    /// <summary>The setup step that is open (0–4). Reviewing: the partner looks at a finished setup again.</summary>
    public int Step { get; set; }
    public bool Reviewing { get; set; }
    public string? SetupError { get; set; }
    /// <summary>Publishing was refused although the subscription is active.</summary>
    public bool PublishRefused { get; set; }

    public DateOnly Today { get; } = PartnerVisibility.AmmanToday();
    public bool ReadOnly => Partner.Status != "active";
    public bool SetupDone => Partner.SetupStep == 5 || Partner.SetupDoneAt.HasValue;
    public bool Subscribed => Subscription.Status == "active";
    public int NewRequests => Requests.Count(request => request.Status == "New");
    public IReadOnlyList<WorkspaceMenuItem> VisibleDishes => Listings.Menu.Items.Where(item => !item.Moderation.Hidden).ToList();
    public IReadOnlyList<WorkspaceActivity> ActiveActivities => Listings.Activities.Where(item => item.Status == "active" && !item.Moderation.Hidden).ToList();
    public IReadOnlyList<WorkspaceSession> UpcomingSessions => Listings.Sessions.Where(item => item.Status == "open" && item.Date >= Today).ToList();

    public string Address => string.Join(", ", new[] { Partner.StreetAddress, Partner.Area, City }.Where(text => !string.IsNullOrEmpty(text)));

    public IReadOnlyList<(string Action, string Label)> Tabs => Type.Id switch
    {
        "restaurant" => [("Profile", "Profile"), ("Gallery", "Gallery"), ("Menu", "Menu Studio"), ("Offers", "Offers"), ("Requests", "Inquiries")],
        "activity" => [("Profile", "Profile"), ("Gallery", "Gallery"), ("Activities", "Activities"), ("Sessions", "Sessions"), ("Requests", "Requests")],
        "guide" => [("Profile", "Profile"), ("Gallery", "Portfolio"), ("Services", "Service details"), ("Requests", "Trip requests")],
        _ => [("About", "About"), ("Packages", "Packages"), ("PastEvents", "Past events"), ("Features", "Features"), ("Requests", "Event requests")]
    };

    /// <summary>How many listings Gather hid. Restaurants count their offers; dishes show their own note.</summary>
    public int HiddenListings => Type.Id switch
    {
        "restaurant" => Listings.Offers.Count(item => item.Moderation.Hidden),
        "activity" => Listings.Activities.Count(item => item.Moderation.Hidden),
        "guide" => Listings.Places.Count(item => item.Moderation.Hidden),
        _ => 0
    };

    public IReadOnlyList<MissingItem> Missing
    {
        get
        {
            var missing = new List<MissingItem>();
            if (Type.Id == "events") return missing;
            if ((Partner.Description ?? "").Trim().Length < 40) missing.Add(new("Write your story", "A short description (40+ characters)", "Profile"));
            if (Gallery.Count < 3) missing.Add(new("Add 3+ photos", $"{Gallery.Count} added", "Gallery"));
            if (Type.Id == "restaurant" && VisibleDishes.Count < 5)
                missing.Add(new("Build your menu", $"{VisibleDishes.Count} of 5 dishes added (5 are needed to publish)", "Menu"));
            if (Type.Id == "activity" && ActiveActivities.Count == 0) missing.Add(new("Add an activity", "0 active", "Activities"));
            if (Type.Id == "guide" && Listings.Places.Count == 0)
                missing.Add(new("List the places you guide", "Add at least one specific destination", "Services"));
            return missing;
        }
    }

    /// <summary>Why the partner cannot leave a setup step yet; null when the step is complete.</summary>
    public string? SetupProblem(int step)
    {
        var p = Partner;
        switch (step)
        {
            case 0:
                var filled = new[] { p.Name, p.Tagline, City, p.Phone, Type.Id == "guide" ? "-" : p.Area }.All(text => !string.IsNullOrWhiteSpace(text));
                return filled && (p.Description ?? "").Trim().Length >= 40 && System.Text.RegularExpressions.Regex.IsMatch(p.Email, @"^\S+@\S+\.\S+$") ? null
                    : "Add your name, introduction, story (40+ characters), location and valid contact details.";
            case 1 when Type.Id == "guide":
                return Tags["language"].Any() ? null : "Add experience and at least one language.";
            case 1:
                if (p.MinGroup is null or < 1 || p.MaxGroup is null || p.MaxGroup < p.MinGroup)
                    return "Choose whole group sizes, with the maximum at least the minimum.";
                if (Type.Id == "restaurant" && (p.TotalSeats is null || p.TotalSeats < p.MaxGroup)) return "Total seats must cover your largest group.";
                var open = Hours.Where(day => !day.Closed).ToList();
                return open.Count > 0 && open.All(day => day.Open != "" && day.Close != "" && day.Open != day.Close) ? null
                    : "Set valid opening and closing times for at least one day.";
            case 2:
                return Gallery.Count >= 3 ? null : "Add at least three photos or scenes before continuing.";
            case 3 when Type.Id == "restaurant":
                return VisibleDishes.Count > 0 ? null : "Add your first visible menu item before continuing.";
            case 3 when Type.Id == "activity":
                return Listings.Activities.Any(item => item.Status == "active") ? null : "Add at least one active activity.";
            case 3:
                return Listings.Places.Count == 0 ? "List at least one specific place you guide."
                    : string.IsNullOrWhiteSpace(Listings.Service.Scope) || string.IsNullOrWhiteSpace(Listings.Service.Availability)
                        ? "Describe your service and availability." : null;
            default: return null;
        }
    }
}
