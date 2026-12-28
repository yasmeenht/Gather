using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Account;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Email;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;


namespace MasterpieceMVC.Controllers;

/// <summary>Sign-in: register, verify, log in and reset a password.</summary>
public class AccountController(AccountService accounts, SignInManager<ApplicationUser> signIn, MailQuota? quota = null,
    ILogger<AccountController>? logger = null, Services.Admin.SiteSettingsService? settings = null) : Controller
{
    private const string NoticeKey = "AuthNotice";

    [HttpGet]
    public IActionResult Login(string? next, string? returnUrl)
    {
        KeepReturnUrl(LocalReturnUrl(next, returnUrl));
        return View(new LoginViewModel());
    }





    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl)
    {
        const string genericError = "Email or password is incorrect.";

        returnUrl = LocalReturnUrl(null, returnUrl);
        KeepReturnUrl(returnUrl);

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await signIn.UserManager.FindByEmailAsync(model.Email);

        if (user == null || user.Status != UserStatuses.Active)
        {
            ModelState.AddModelError("", genericError);
            model.Password = "";
            return View(model);
        }

        var result = await signIn.PasswordSignInAsync(user.UserName!, model.Password, model.RememberMe, lockoutOnFailure: true);


        if (result.Succeeded)
        {
            // Admins always land in the admin area (or the admin page they asked for).
            if (await signIn.UserManager.IsInRoleAsync(user, AppRoles.Admin))
            {
                return returnUrl is not null && IsAdminPage(returnUrl)
                    ? Enter(returnUrl)
                    : Enter(Url.Action("Index", "Dashboard", new { area = "Admin" })!);
            }

            // One form for everyone: a business works in its workspace, a personal account has no workspace.
            var business = (await signIn.CreateUserPrincipalAsync(user)).IsBusiness();
            if (business ? returnUrl == CreateRoomUrl : returnUrl == PartnersController.WorkspaceUrl) returnUrl = null;
            return AfterSignIn(returnUrl);
        }
        else if (result.IsLockedOut)
        {
            logger?.LogWarning("Sign-in of user {UserId} is locked after too many wrong passwords.", user.Id);
            ModelState.AddModelError("", "Too many attempts. Try again in a few minutes.");
        }
        else
        {
            ModelState.AddModelError("", genericError);
        }

        model.Password = "";
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Register(string? next, string? returnUrl, string? type = null)
    {
        // First the choice between a personal account and a provider application; type=personal opens the form.
        ViewData["Choosing"] = type != "personal";
        ViewData["SignupsClosed"] = settings is not null && !await settings.SignupsOpenAsync();
        KeepReturnUrl(LocalReturnUrl(next, returnUrl));
        return View(new RegisterViewModel());
    }

    [HttpPost]
    public async Task<IActionResult> Register(RegisterViewModel model, string? returnUrl)
    {
        returnUrl = LocalReturnUrl(null, returnUrl);
        if (ModelState.IsValid)
        {
            if (quota is not null && !await quota.TakeAsync("Verification", null, model.Email, HttpContext.Connection.RemoteIpAddress, HttpContext.RequestAborted))
            {
                Response.StatusCode = StatusCodes.Status429TooManyRequests;
                ModelState.AddModelError("", "Too many requests. Try again later.");
            }
            else
            {
                var result = await accounts.RegisterAsync(model);
                if (result.Succeeded) return Redirect(VerifyUrl(model.Email.Trim(), returnUrl));
                AddErrors(result);
            }
        }

        KeepReturnUrl(returnUrl);
        model.Password = model.ConfirmPassword = "";
        ViewData["SignupsClosed"] = settings is not null && !await settings.SignupsOpenAsync();
        return View(model);
    }

    [HttpGet]
    public IActionResult Verify(string? email, string? next, string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(email)) return RedirectToAction(nameof(Register), new { next, returnUrl });
        KeepReturnUrl(LocalReturnUrl(next, returnUrl));
        return View(new VerifyViewModel { Email = email.Trim() });
    }

    [HttpPost]
    public async Task<IActionResult> Verify(VerifyViewModel model, string? returnUrl)
    {
        returnUrl = LocalReturnUrl(null, returnUrl);
        if (ModelState.IsValid)
        {
            var result = await accounts.VerifyEmailAsync(model.Email, model.Code, model.Password, model.FullName);
            if (result.Succeeded) return AfterSignIn(returnUrl);
            AddErrors(result);
        }

        KeepReturnUrl(returnUrl);
        model.Digits = [];
        model.Password = "";
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> ResendCode(string? email, string? returnUrl)
    {
        returnUrl = LocalReturnUrl(null, returnUrl);
        if (quota is null || await quota.TakeAsync("Verification", null, email, HttpContext.Connection.RemoteIpAddress, HttpContext.RequestAborted))
            await accounts.ResendVerificationCodeAsync(email);
        TempData[NoticeKey] = "If that email is waiting for a code, a new one is on its way.";
        return Redirect(VerifyUrl(email?.Trim() ?? "", returnUrl));
    }

    [HttpGet]
    public IActionResult Forgot(string? email) => View(new ForgotViewModel { Email = email?.Trim() ?? "" });

    [HttpPost]
    public async Task<IActionResult> Forgot(ForgotViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        if (quota is null || await quota.TakeAsync("Reset", null, model.Email, HttpContext.Connection.RemoteIpAddress, HttpContext.RequestAborted))
            await accounts.SendPasswordResetAsync(model.Email);

        // The same answer whether or not the email has an account.
        TempData[NoticeKey] = "If an account uses that email, a reset link is on its way.";
        return RedirectToAction(nameof(Forgot));
    }

    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpGet]
    public IActionResult Reset(string? email, string? token)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        var model = new ResetViewModel { Email = email?.Trim() ?? "", Token = token ?? "" };
        if (string.IsNullOrEmpty(model.Email) || string.IsNullOrEmpty(model.Token))
            ModelState.AddModelError("", "This reset link is incomplete. Request a new one from Forgot password.");
        return View(model);
    }

    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpPost]
    public async Task<IActionResult> Reset(ResetViewModel model)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (ModelState.IsValid)
        {
            var result = await accounts.ResetPasswordAsync(model);
            if (result.Succeeded) model.Completed = true;
            else AddErrors(result);
        }

        model.NewPassword = model.ConfirmPassword = "";
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Logout(string? returnUrl = null)
    {
        await signIn.SignOutAsync();
        if (LocalReturnUrl(null, returnUrl) is { } next) return LocalRedirect(next);
        return RedirectToAction("Index", "Home");
    }

    /// <summary>Only a local URL may be a return target; next=create is kept as the create page.</summary>
    private string? LocalReturnUrl(string? next, string? returnUrl)
    {
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return returnUrl;
        return next == "create" ? CreateRoomUrl : null;
    }

    private string CreateRoomUrl => Url.Action("Create", "Rooms")!;

    /// <summary>The form posts ReturnUrl again; the links between Log in and Create account carry Next or the address itself.</summary>
    private void KeepReturnUrl(string? returnUrl)
    {
        ViewData["ReturnUrl"] = returnUrl;
        ViewData["Next"] = returnUrl == CreateRoomUrl ? "create" : null;
        ViewData["LinkReturnUrl"] = returnUrl == CreateRoomUrl ? null : returnUrl;
    }

    private IActionResult AfterSignIn(string? returnUrl) =>
        Enter(returnUrl ?? Url.Action("Index", "Dashboard")!);

    /// <summary>The sign-in is confirmed. auth.js asks for the address, so it can tear the pass before it opens the page.</summary>
    private IActionResult Enter(string url) =>
        Request.Headers.ContainsKey("X-Gather-Pass") ? Json(new { next = url }) : LocalRedirect(url);

    private static bool IsAdminPage(string url) =>
        url.StartsWith("/Admin", StringComparison.OrdinalIgnoreCase) || url.StartsWith("/pages/admin/");

    private string VerifyUrl(string email, string? returnUrl) => returnUrl == CreateRoomUrl
        ? Url.Action(nameof(Verify), new { email, next = "create" })!
        : Url.Action(nameof(Verify), new { email, returnUrl })!;

    private void AddErrors(AccountResult result)
    {
        foreach (var error in result.Errors) ModelState.AddModelError("", error);
    }
}
