using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.ViewModels.Account;

/// <summary>The Log in form. The POST action and validation are written by the project owner.</summary>
public class LoginViewModel
{

    [Required(ErrorMessage ="Enter your email")]
    [EmailAddress(ErrorMessage ="Enter a valid email")]
    [StringLength(254)]
    public string Email { get; set; } = "";

    [Required(ErrorMessage ="Enter your password")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";
    public bool RememberMe { get; set; }
}
