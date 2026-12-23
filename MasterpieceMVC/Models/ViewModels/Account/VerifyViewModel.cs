using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.ViewModels.Account;

/// <summary>The Confirm your email form: one digit per OTP box.</summary>
public class VerifyViewModel
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = "";

    /// <summary>The six OTP boxes, each posted as "Digits".</summary>
    public List<string?> Digits { get; set; } = [];

    [Required(ErrorMessage = "Choose the password for your verified account.")]
    [StringLength(100)]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Enter your name."), StringLength(100, MinimumLength = 2)]
    public string FullName { get; set; } = "";

    public string Code => string.Concat(Digits.Select(d => d?.Trim() ?? ""));
}
