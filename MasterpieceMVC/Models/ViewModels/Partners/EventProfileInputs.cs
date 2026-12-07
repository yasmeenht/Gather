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
    [Range(0.01, 99999999.99)] decimal Price,
    [Required, StringLength(20)] string Unit);