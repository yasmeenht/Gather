using System.ComponentModel.DataAnnotations;
using MasterpieceMVC.Models.ViewModels.Shared;
using MasterpieceMVC.Services.Accounts;

namespace MasterpieceMVC.Models.ViewModels.Account;

/// <summary>The "Edit profile" dialog.</summary>
public class EditProfileViewModel
{
    [Required(ErrorMessage = "Enter a name between 2 and 100 characters.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Enter a name between 2 and 100 characters.")]
    public string FullName { get; set; } = "";

    [RegularExpression("^ *[a-z0-9._]{3,30} *$", ErrorMessage = "Use 3–30 lower-case letters, digits, dots or underscores.")]
    public string? Handle { get; set; }

    /// <summary>At most 160 characters. ProfileService checks it, because a form sends every new line as two characters.</summary>
    public string? Bio { get; set; }

    public int? CityId { get; set; }

    /// <summary>Separated by commas, for example "Hiking, Coffee".</summary>
    public string? Interests { get; set; }

    // Only shown, never read back from the form.
    public AvatarViewModel? Avatar { get; set; }
    public IReadOnlyList<ProfileCity> Cities { get; set; } = [];
}

public sealed record ProfilePhotoInput(
    IFormFile? File,
    [StringLength(60)] string? Caption,
    [StringLength(140)] string? Location);

public sealed record ProfileCaptionInput([StringLength(60)] string? Caption);
