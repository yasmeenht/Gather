using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.ViewModels.Partners;

public sealed record HubProfileInput(
    [Required, StringLength(120)] string Name,
    [StringLength(140)] string? Tagline,
    [StringLength(2000)] string? Description,
    [StringLength(140)] string? Area,
    [Required, StringLength(120)] string City,
    [StringLength(200)] string? StreetAddress,
    [StringLength(140)] string? Landmark,
    [StringLength(20), Required] string Phone,
    [StringLength(254), EmailAddress, Required] string Email,
    [StringLength(20)] string? Whatsapp,
    [StringLength(500)] string? MapLocation,
    decimal? Latitude,
    decimal? Longitude,
    [StringLength(80)] string? Category,
    [StringLength(20)] string? PriceRange,
    byte? Experience);

public sealed record HubCapacityInput(short? MinGroup, short? MaxGroup, short? Seats);
public sealed record HubHourInput([Range(0, 6)] byte Weekday, bool Closed, TimeOnly? Open, TimeOnly? Close, TimeOnly? RooftopOpen);
public sealed record HubHoursInput([Required, MinLength(1), MaxLength(7)] HubHourInput[] Hours);
public sealed record HubTagsInput([Required, StringLength(20)] string Kind, [Required, MaxLength(30)] string[] Names);
public sealed record HubAcceptGroupsInput(bool AcceptGroups);
public sealed record HubSettingsInput(bool EmailAlerts, bool AutoReply, bool ShowPrices, [StringLength(500)] string? BookingLink);
public sealed record HubSetupInput([Range(0, 5)] byte Step);

public sealed class HubPhotoInput
{
    public IFormFile? Photo { get; set; }
    [StringLength(20)] public string? Kind { get; set; }
    [StringLength(20)] public string? Palette { get; set; }
    [Required, StringLength(120)] public string Caption { get; set; } = "";
}

public sealed record HubActivityInput(
    [Required, StringLength(120)] string Name, [Required, StringLength(80)] string Category,
    [Required, StringLength(1000)] string Description, [Range(0, 99999999.99)] decimal Price,
    [Range(1, short.MaxValue)] short Duration, [Range(1, short.MaxValue)] short MinGroup,
    [Range(1, short.MaxValue)] short MaxGroup, byte MinAge, [Required, StringLength(20)] string Mode,
    [MaxLength(30)] string[]? Tags);

public sealed record HubSessionInput([Range(1, int.MaxValue)] int ActivityId, DateOnly Date, TimeOnly Time,
    [Range(1, short.MaxValue)] short Capacity, [Range(1, 8)] int Repeat = 1);

public sealed record HubBookingInput([Required, StringLength(100)] string Name, [Range(1, short.MaxValue)] short Seats);

public sealed record HubOfferInput([Required, StringLength(120)] string Title, [StringLength(500)] string? Description,
    [Range(1, 100)] byte Percent, int? MenuItemId, DateOnly Start, DateOnly End);

public sealed record HubGuidePlaceInput([Range(1, int.MaxValue)] int PlaceId, [Range(0.01, 99999999.99)] decimal Price,
    [Required, StringLength(20)] string RateUnit, [Range(0.1, 999.9)] decimal? Duration,
    [StringLength(500)] string? Notes, [StringLength(200)] string? Offer);

public sealed record HubGuideServiceInput([Required, StringLength(2000)] string Scope,
    [Required, StringLength(300)] string Availability);

public sealed record MenuCategoryInput([Required, StringLength(60)] string Name);

public sealed record MenuItemInput([Range(1, int.MaxValue)] int CategoryId, [Required, StringLength(120)] string Name,
    [StringLength(500)] string? Description, [Range(0.01, 99999999.99)] decimal Price,
    [StringLength(500)] string? PhotoUrl, bool IsPopular, bool IsSoldOut);