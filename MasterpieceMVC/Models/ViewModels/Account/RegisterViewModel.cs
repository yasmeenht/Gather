namespace MasterpieceMVC.Models.ViewModels.Account;

/// <summary>The Create account form. Validation attributes are added by the project owner.</summary>
public class RegisterViewModel
{
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public string ConfirmPassword { get; set; } = "";
}
