using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>Sign-in: register, verify, log in and reset a password.</summary>
public class AccountController : Controller
{
    [HttpGet("/pages/login/login.html")]
    public IActionResult Login() => View();

    [HttpGet("/pages/register/register.html")]
    public IActionResult Register() => View();

    [HttpGet("/pages/verify/verify.html")]
    public IActionResult Verify() => View();

    [HttpGet("/pages/forgot/forgot.html")]
    public IActionResult Forgot() => View();

    [HttpGet("/pages/reset/reset.html")]
    public IActionResult Reset() => View();
}
