using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.ViewModels.Account;

public sealed record ProfileInput(
    [Required, StringLength(100, MinimumLength = 2)] string FullName,
    [RegularExpression("^[a-z0-9._]{3,30}$", ErrorMessage = "Use 3–30 lower-case letters, digits, dots or underscores.")] string? Handle,
    [StringLength(160)] string? Bio,
    int? CityId,
    [MaxLength(10)] string?[]? Interests,
    bool PushEnabled,
    bool EmailMyTurn,
    bool ShowInSuggestions,
    bool? WeeklyDigestOptIn = null);

public sealed record ProfilePhotoInput(
    IFormFile? File,
    [StringLength(60)] string? Caption,
    [StringLength(140)] string? Location);

public sealed record ProfileCaptionInput([StringLength(60)] string? Caption);
