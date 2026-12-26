using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.ViewModels.Partners;

public sealed record EventAboutInput(
    [Required, StringLength(120)] string Name,
    [Required, StringLength(254), EmailAddress] string Email,
    [Required, StringLength(20)] string Phone,
    [StringLength(20)] string? Whatsapp,
    [Required, StringLength(120)] string City,
    [StringLength(140)] string? Area,
    [StringLength(200)] string? StreetAddress,
    [StringLength(500)] string? MapLocation,
    decimal? Latitude,
    decimal? Longitude);

public sealed record EventPackageInput(
    [Required, StringLength(120)] string Title,
    [Required, StringLength(2000)] string Included,
    [Range(0.01, 99999999.99)] decimal Price,
    [Range(0, short.MaxValue)] short SortOrder);

public sealed record PartnerEventInput(
    [Required, StringLength(120)] string Title,
    DateOnly HeldOn,
    [Required, StringLength(2000)] string Description);

public sealed record EventFeatureInput(
    [Required, StringLength(120)] string Name,
    [Range(0.01, 99999.99, ErrorMessage = "Enter a price from 0.01 to 99,999.99 JD.")] decimal Price,
    [Required, StringLength(20)] string Unit,
    [Required, StringLength(20)] string Category,
    [StringLength(500, ErrorMessage = "Use at most 500 characters for the description.")] string? Description,
    [Range(0, 100000, ErrorMessage = "Enter how many you have, from 0 to 100,000.")] int? Available,
    bool AlwaysIncluded,
    IFormFile? Photo,
    bool RemovePhoto);

/// <summary>How an organiser works: see EventSettings.</summary>
public sealed record EventRulesInput(
    [Range(1, 20, ErrorMessage = "Enter 1 to 20 events for one day.")] byte EventsPerDay,
    [Range(1, 60, ErrorMessage = "Prices can hold for 1 to 60 days.")] byte OfferDays,
    [Range(0.01, 99999999.99, ErrorMessage = "Enter a smallest order above 0, or leave it empty.")] decimal? MinimumOrder,
    [StringLength(1000, ErrorMessage = "Use at most 1000 characters for the cancellation policy.")] string? CancellationPolicy,
    [Range(1, 1000, ErrorMessage = "Enter 1 to 1000 guests for the largest event.")] short? MaxGuests = null);