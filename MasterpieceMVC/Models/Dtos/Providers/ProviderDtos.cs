namespace MasterpieceMVC.Models.Dtos.Providers;

// A published partner or place, as every visitor may see it. Public profile only: no owner email or phone,
// no password, no subscription, no inquiries or analytics.

public record ProviderDto(
    string Id,
    string Type,
    string Name,
    string? City,
    string? Area,
    string? Category,
    string? ActivityCategory,
    string? PlanType,
    bool Destination,
    string? Description,
    IReadOnlyList<string> Tags,
    string? PhotoKey,
    IReadOnlyList<ProviderPhotoDto> Photos,
    string Status,
    bool Published,
    ProviderWorkspaceDto Workspace,
    string? TownSection = null);

/// <summary>What the homepage and the town pages show of a partner or place.</summary>
public record ProviderCardDto(string Id, string Type, string Name, string? City, string? Area, string? Category, string? PlanType, bool Destination,
    IReadOnlyList<string> Tags, string? Photo, string? Price, string? TownSection);

public record ProviderPhotoDto(string Id, string Url, string? Caption, bool Cover, string? Kind, string? Palette);

public record ProviderWorkspaceDto(
    string Type,
    bool Published,
    ProviderProfileDto Profile,
    IReadOnlyList<ProviderActivityDto> Activities,
    IReadOnlyList<ProviderSessionDto> Sessions,
    ProviderMenuDto? Menu,
    ProviderServiceDto? Service,
    IReadOnlyList<ProviderPhotoDto> Gallery,
    IReadOnlyList<ProviderOfferDto> Offers,
    IReadOnlyList<object> Inquiries);

/// <summary>An offer that runs now or starts later. Dish is null for the whole bill.</summary>
public record ProviderOfferDto(string Title, string? Description, int Percent, string? Dish, string Terms, DateOnly Starts, DateOnly Ends);

public record ProviderProfileDto(
    string Name,
    string? Tagline,
    string? Description,
    string? City,
    string? Area,
    string? Landmark,
    string? Category,
    string? Price,
    IReadOnlyList<string> Tags,
    IReadOnlyList<string> Cuisine,
    IReadOnlyList<string> Languages,
    int? Experience,
    int? MinGroup,
    int? MaxGroup,
    IReadOnlyList<ProviderHourDto> Hours,
    ProviderCapacityDto? Capacity)
{
    public IReadOnlyDictionary<string, int>? LanguageIds { get; init; }
}

/// <summary>Day is "Sun" … "Sat"; times are "HH:mm".</summary>
public record ProviderHourDto(string Day, string? Open, string? Close, bool Closed);

public record ProviderCapacityDto(int? MinGroup, int? MaxGroup, int? Seats);

public record ProviderActivityDto(
    string Id,
    string Name,
    string Category,
    string Desc,
    decimal Price,
    int Duration,
    int MinGroup,
    int MaxGroup,
    int MinAge,
    string Status,
    string Mode,
    IReadOnlyList<string> Tags);

/// <summary>Date "yyyy-MM-dd", time "HH:mm" (Amman local), booked = seats already taken.</summary>
public record ProviderSessionDto(string Id, string ActivityId, string Date, string Time, int Capacity, int Booked, string Status);

public record ProviderMenuDto(IReadOnlyList<ProviderMenuCategoryDto> Categories, IReadOnlyList<ProviderMenuItemDto> Items);

public record ProviderMenuCategoryDto(string Id, string Name);

public record ProviderMenuItemDto(string Id, string Cat, string Name, decimal Price, string? Desc, IReadOnlyList<string> Tags, bool SoldOut, string? Url);

public record ProviderServiceDto(
    string? Area,
    string Scope,
    string? Pricing,
    string Availability,
    IReadOnlyList<string> Occasions,
    IReadOnlyList<string> Services,
    bool Active,
    IReadOnlyList<ProviderGuidePlaceDto> Places)
{
    /// <summary>The tours a group can book with this guide</summary>
    public IReadOnlyList<MasterpieceMVC.Services.Tours.TourFacts> Tours { get; init; } = [];
}

public record ProviderGuidePlaceDto(int Id, string Name, decimal Price, string RateUnit, decimal? Duration,
    string? Notes, string? Offer);
