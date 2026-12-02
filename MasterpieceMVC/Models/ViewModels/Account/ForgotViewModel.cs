using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.ViewModels.Account;

/// <summary>The Forgot your password form.</summary>
public class ForgotViewModel
{
    [Required(ErrorMessage = "Enter your email address.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(254)]
    public string Email { get; set; } = "";
}
