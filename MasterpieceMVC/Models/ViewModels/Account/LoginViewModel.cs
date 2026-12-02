namespace MasterpieceMVC.Models.ViewModels.Account;

/// <summary>The Log in form. The POST action and validation are written by the project owner.</summary>
public class LoginViewModel
{
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public bool RememberMe { get; set; }
}
