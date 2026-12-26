using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Account;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Email;
using MasterpieceMVC.Services.Partners;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>
/// The account inside the first step of the partner application (apply-account.js). The rules are those of the normal sign-up and log in
/// pages: the same service, mail limits and lockout. The application itself still accepts only a signed-in member.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class PartnerAccountController(AccountService accounts, PartnerApplicationService applications, SignInManager<ApplicationUser> signIn,
    MailQuota quota, IAntiforgery antiforgery) : Controller
{
    /// <summary>Emails the six-digit code. The answer is the same when the email already has an account.</summary>
    [HttpPost]
    public async Task<IActionResult> Start(RegisterViewModel model, CancellationToken token)
    {
        if (!ModelState.IsValid) return Refused(FirstError());
        if (!await MayMailAsync(model.Email, token)) return StatusCode(StatusCodes.Status429TooManyRequests, new { error = "Too many requests. Try again later." });
        var result = await accounts.RegisterAsync(model);
        return result.Succeeded ? Json(new { }) : Refused(result.Errors[0]);
    }

    [HttpPost]
    public async Task<IActionResult> Resend(string? email, CancellationToken token)
    {
        if (await MayMailAsync(email, token)) await accounts.ResendVerificationCodeAsync(email);
        return Json(new { message = "If that email is waiting for a code, a new one is on its way." });
    }

    [HttpPost]
    public async Task<IActionResult> Verify(VerifyViewModel model, string? type, CancellationToken token)
    {
        if (!ModelState.IsValid) return Refused(FirstError());
        var result = await accounts.VerifyEmailAsync(model.Email, model.Code, model.Password, model.FullName);
        return result.Succeeded ? await SignedInAsync(model.Email, type, token) : Refused(result.Errors[0]);
    }

    [HttpPost]
    public async Task<IActionResult> LogIn(LoginViewModel model, string? type, CancellationToken token)
    {
        if (!ModelState.IsValid) return Refused(FirstError());
        var result = await accounts.LogInMemberAsync(model.Email, model.Password);
        return result.Succeeded ? await SignedInAsync(model.Email, type, token) : Refused(result.Errors[0]);
    }

    /// <summary>
    /// The page was opened by a visitor, so its form token belongs to nobody. The script gets a token of the new account, and an address
    /// to open instead when this account already has an application.
    /// </summary>
    private async Task<IActionResult> SignedInAsync(string email, string? type, CancellationToken token)
    {
        var user = await signIn.UserManager.FindByEmailAsync(email.Trim());
        HttpContext.User = await signIn.CreateUserPrincipalAsync(user!);
        var earlier = await applications.MineAsync(user!.Id, token);
        var open = earlier is not null && (earlier.Status is "pending" or "approved" || earlier.TypeId == type);
        return Json(new
        {
            token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken,
            next = open ? Url.Action("Apply", "Partners", new { type }) : null
        });
    }

    private Task<bool> MayMailAsync(string? email, CancellationToken token) =>
        quota.TakeAsync("Verification", null, email, HttpContext.Connection.RemoteIpAddress, token);

    private string FirstError() => ModelState.Values.SelectMany(value => value.Errors).First().ErrorMessage;

    private BadRequestObjectResult Refused(string message) => BadRequest(new { error = message });
}
