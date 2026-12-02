using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.ViewModels.Account;

/// <summary>The Choose a new password form, opened from the emailed reset link.</summary>
public class ResetViewModel
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = "";

    /// <summary>Identity's password reset token, Base64Url-encoded for the link.</summary>
    [Required(ErrorMessage = "This reset link is incomplete. Request a new one.")]
    public string Token { get; set; } = "";

    [Required(ErrorMessage = "Enter a new password.")]
    [StringLength(100)]
    [DataType(DataType.Password)]
    public string NewPassword { get; set; } = "";

    [Required(ErrorMessage = "Confirm your new password.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Your passwords do not match. Enter the same password in both fields.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";

    /// <summary>Set after a successful reset so the page shows its success state.</summary>
    public bool Completed { get; set; }
}
