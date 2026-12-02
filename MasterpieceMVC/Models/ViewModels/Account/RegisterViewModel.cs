using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.ViewModels.Account;

/// <summary>The Create account form. Validation attributes are added by the project owner.</summary>
public class RegisterViewModel
{
    [Required(ErrorMessage ="Enter your name")]
    [StringLength(100)]
    [Display(Name ="Full Name")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage ="Enter your email")]
    [EmailAddress(ErrorMessage ="Enter a valid email address")]
    [StringLength(254)]
    public string Email { get; set; } = "";

    [Required(ErrorMessage ="Create a password")]
    [StringLength(100, MinimumLength =8, ErrorMessage ="Use at least 8 characters")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Repeat your password.")]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}
