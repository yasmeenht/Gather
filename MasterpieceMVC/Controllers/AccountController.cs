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
public class AccountController(AccountService accounts, SignInManager<ApplicationUser> signIn, MailQuota? quota = null) : Controller
{
    private const string DashboardUrl = "/pages/dashboard/dashboard.html";
    private const string AdminDashboardUrl = "/pages/admin/dashboard/dashboard.html";
    private const string CreateUrl = "/pages/create/create.html";
    private const string NoticeKey = "AuthNotice";

    [HttpGet("/pages/login/login.html")]
    public IActionResult Login(string? next, string? returnUrl)
    {
        ViewData["ReturnUrl"] = LocalReturnUrl(next, returnUrl);
        return View(new LoginViewModel());
    }





    [HttpPost("/pages/login/login.html")]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl)
    {
        const string genericError = "Email or password is incorrect.";

        returnUrl = LocalReturnUrl(null, returnUrl);
        ViewData["ReturnUrl"] = returnUrl;

        if (!ModelState.IsValid)
        {
            return LoginView(model, returnUrl);
        }

        var user = await signIn.UserManager.FindByEmailAsync(model.Email);

        if (user == null || user.Status != UserStatuses.Active)
        {
            ModelState.AddModelError("", genericError);
            model.Password = "";
            return LoginView(model, returnUrl);
        }

        var result = await signIn.PasswordSignInAsync(user.UserName!, model.Password, model.RememberMe, lockoutOnFailure: true);


        if (result.Succeeded)
        {
            // Admins always land in the admin area (or the admin page they asked for).
            if (await signIn.UserManager.IsInRoleAsync(user, AppRoles.Admin))
            {
                var adminTarget = returnUrl is not null && returnUrl.StartsWith("/pages/admin/") ? returnUrl : AdminDashboardUrl;
                return LocalRedirect(adminTarget);
            }

            return LocalRedirect(returnUrl ?? DashboardUrl);
        }
        else if (result.IsLockedOut)
        {
            ModelState.AddModelError("", "Too many attempts. Try again in a few minutes.");
        }
        else
        {
            ModelState.AddModelError("", genericError);
        }

        model.Password = "";
        return LoginView(model, returnUrl);
    }

    private IActionResult LoginView(LoginViewModel model, string? returnUrl) =>
        returnUrl == PartnersController.WorkspaceUrl ? View("~/Views/Partners/Login.cshtml", model) : View("Login", model);






    [HttpGet("/pages/register/register.html")]
    public IActionResult Register(string? next, string? returnUrl)
    {
        ViewData["ReturnUrl"] = LocalReturnUrl(next, returnUrl);
        return View(new RegisterViewModel());
    }

    [HttpPost("/pages/register/register.html")]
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

        ViewData["ReturnUrl"] = returnUrl;
        model.Password = model.ConfirmPassword = "";
        return View(model);
    }

    [HttpGet("/pages/verify/verify.html")]
    public IActionResult Verify(string? email, string? next, string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(email)) return RedirectToAction(nameof(Register), new { next, returnUrl });
        ViewData["ReturnUrl"] = LocalReturnUrl(next, returnUrl);
        return View(new VerifyViewModel { Email = email.Trim() });
    }

    [HttpPost("/pages/verify/verify.html")]
    public async Task<IActionResult> Verify(VerifyViewModel model, string? returnUrl)
    {
        returnUrl = LocalReturnUrl(null, returnUrl);
        if (ModelState.IsValid)
        {
            var result = await accounts.VerifyEmailAsync(model.Email, model.Code, model.Password, model.FullName);
            if (result.Succeeded) return LocalRedirect(returnUrl ?? DashboardUrl);
            AddErrors(result);
        }

        ViewData["ReturnUrl"] = returnUrl;
        model.Digits = [];
        model.Password = "";
        return View(model);
    }

    [HttpPost("/account/resend-code")]
    public async Task<IActionResult> ResendCode(string? email, string? returnUrl)
    {
        returnUrl = LocalReturnUrl(null, returnUrl);
        if (quota is null || await quota.TakeAsync("Verification", null, email, HttpContext.Connection.RemoteIpAddress, HttpContext.RequestAborted))
            await accounts.ResendVerificationCodeAsync(email);
        TempData[NoticeKey] = "If that email is waiting for a code, a new one is on its way.";
        return Redirect(VerifyUrl(email?.Trim() ?? "", returnUrl));
    }

    [HttpGet("/pages/forgot/forgot.html")]
    public IActionResult Forgot(string? email) => View(new ForgotViewModel { Email = email?.Trim() ?? "" });

    [HttpPost("/pages/forgot/forgot.html")]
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
    [HttpGet("/pages/reset/reset.html")]
    public IActionResult Reset(string? email, string? token)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        var model = new ResetViewModel { Email = email?.Trim() ?? "", Token = token ?? "" };
        if (string.IsNullOrEmpty(model.Email) || string.IsNullOrEmpty(model.Token))
            ModelState.AddModelError("", "This reset link is incomplete. Request a new one from Forgot password.");
        return View(model);
    }

    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpPost("/pages/reset/reset.html")]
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

    [HttpPost("/account/logout")]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    /// <summary>Only a local URL may be a return target; next=create is kept as the create page.</summary>
    private string? LocalReturnUrl(string? next, string? returnUrl)
    {
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return returnUrl;
        return next == "create" ? CreateUrl : null;
    }

    private string VerifyUrl(string email, string? returnUrl) => returnUrl switch
    {
        null => Url.Action(nameof(Verify), new { email })!,
        CreateUrl => Url.Action(nameof(Verify), new { email, next = "create" })!,
        _ => Url.Action(nameof(Verify), new { email, returnUrl })!
    };

    private void AddErrors(AccountResult result)
    {
        foreach (var error in result.Errors) ModelState.AddModelError("", error);
    }
}
