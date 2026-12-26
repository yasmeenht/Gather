using System.Net;
using System.Text;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Account;
using MasterpieceMVC.Services.Email;
using MasterpieceMVC.Services.Admin;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace MasterpieceMVC.Services.Accounts;

/// <summary>The outcome of an account action: either success or messages for the form's error element.</summary>
public sealed record AccountResult(bool Succeeded, IReadOnlyList<string> Errors)
{
    public static AccountResult Success { get; } = new(true, []);
    public static AccountResult Fail(params string[] errors) => new(false, errors);
}

/// <summary>Account rules: registration, email verification, password reset and invitation linking.</summary>
public sealed class AccountService(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    GatherDbContext db,
    IEmailSender email,
    IMemoryCache cache,
    ILogger<AccountService> logger,
    IConfiguration configuration,
    IHostEnvironment environment)
{
    private static readonly object CooldownLock = new();
    private static readonly TimeSpan MailCooldown = TimeSpan.FromSeconds(60);
    private const string WrongCode = "That code can’t be verified. Check the newest email. If you tried several times, wait ten minutes before trying again.";

    /// <summary>Creates an unconfirmed user and emails a six-digit code.</summary>
    public async Task<AccountResult> RegisterAsync(RegisterViewModel model)
    {
        if (!await SiteSettingsService.AllowsRegistrationAsync(db))
            return AccountResult.Fail("New sign-ups are temporarily closed. Please try again later.");

        var address = (model.Email ?? "").Trim();
        var reserved = configuration["AdminSeed:Email"]?.Trim();
        var user = new ApplicationUser
        {
            FullName = (model.FullName ?? "").Trim(),
            Email = address,
            UserName = address,
            Status = UserStatuses.Active,
            EmailConfirmed = false
        };

        var passwordCheck = await ValidatePasswordAsync(user, model.Password ?? "");
        if (!passwordCheck.Succeeded) return passwordCheck;
        // Match the public response without creating an account or sending mail to the reserved address.
        if (!string.IsNullOrEmpty(reserved) && users.NormalizeEmail(address) == users.NormalizeEmail(reserved))
            return AccountResult.Success;

        // Verification is the first time a password is stored for a public registration.
        var created = await users.CreateAsync(user);
        if (!created.Succeeded)
        {
            var errors = created.Errors.ToArray();
            if (errors.Length > 0 && errors.All(error => error.Code is
                    nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)))
            {
                await NotifyExistingAccountAsync(address);
                return AccountResult.Success;
            }
            return AccountResult.Fail(errors.Select(error => error.Description).Distinct().ToArray());
        }

        // Account creation does not sign the user in. Keep the verification page usable if delivery fails.
        await SendVerificationCodeAsync(user);
        return AccountResult.Success;
    }

    /// <summary>Emails a new code. Says nothing about whether the email has an account.</summary>
    public async Task ResendVerificationCodeAsync(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return;
        var user = await users.FindByEmailAsync(address.Trim());
        if (user is { EmailConfirmed: false, Status: UserStatuses.Active }) await SendVerificationCodeAsync(user);
    }

    /// <summary>
    /// Confirms the email with the six-digit code. Wrong codes count towards Identity's lockout,
    /// so the code cannot be guessed. On success, links waiting room invitations and signs the user in.
    /// </summary>
    public async Task<AccountResult> VerifyEmailAsync(string address, string code, string password, string fullName)
    {
        code = new string((code ?? "").Where(char.IsDigit).ToArray());
        if (code.Length != 6) return AccountResult.Fail("Enter all six digits of the verification code.");

        var user = await users.FindByEmailAsync((address ?? "").Trim());
        if (user is null || user.EmailConfirmed || user.Status != UserStatuses.Active) return AccountResult.Fail(WrongCode);
        if (await users.IsLockedOutAsync(user)) return AccountResult.Fail(WrongCode);

        if (!await users.VerifyUserTokenAsync(user, users.Options.Tokens.EmailConfirmationTokenProvider,
                UserManager<ApplicationUser>.ConfirmEmailTokenPurpose, code))
        {
            await users.AccessFailedAsync(user);
            return AccountResult.Fail(WrongCode);
        }

        var passwordCheck = await ValidatePasswordAsync(user, password);
        if (!passwordCheck.Succeeded) return passwordCheck;

        // Identity saves the credential and confirmation together using the user's concurrency stamp.
        // An unconfirmed signup must never choose the verified account's password.
        var name = fullName?.Trim();
        if (name is null || name.Length is < 2 or > 100) return AccountResult.Fail("Enter a name of 2 to 100 characters.");
        user.FullName = name;
        user.PasswordHash = users.PasswordHasher.HashPassword(user, password);
        user.AccessFailedCount = 0;
        var confirmed = await users.ConfirmEmailAsync(user, code);
        if (!confirmed.Succeeded)
        {
            db.Entry(user).State = EntityState.Detached;
            return AccountResult.Fail(WrongCode);
        }

        await AttachInvitationsAsync(user);

        if (!await signIn.CanSignInAsync(user))
            return AccountResult.Fail("Your email is confirmed, but this account can’t sign in right now.");

        await signIn.SignInAsync(user, isPersistent: false);
        return AccountResult.Success;
    }

    /// <summary>Logs a member in from inside another form. An administrator uses the normal log in page.</summary>
    public async Task<AccountResult> LogInMemberAsync(string address, string password)
    {
        const string wrong = "Email or password is incorrect.";
        var user = await users.FindByEmailAsync(address.Trim());
        if (user is null || user.Status != UserStatuses.Active) return AccountResult.Fail(wrong);

        var result = await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (result.IsLockedOut) return AccountResult.Fail("Too many attempts. Try again in a few minutes.");
        if (!result.Succeeded) return AccountResult.Fail(wrong);
        if (await users.IsInRoleAsync(user, AppRoles.Admin)) return AccountResult.Fail("An administrator account can’t apply. Use a personal account.");

        await signIn.SignInAsync(user, isPersistent: false);
        return AccountResult.Success;
    }

    /// <summary>Emails a reset link when the account exists and is confirmed. The caller always shows the same answer.</summary>
    public async Task SendPasswordResetAsync(string address)
    {
        var user = await users.FindByEmailAsync(address.Trim());
        if (user is not { EmailConfirmed: true } || !TryStartCooldown("reset", address)) return;

        var token = await users.GeneratePasswordResetTokenAsync(user);
        var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        string link;
        try { link = new PublicLinks(configuration, environment).Reset(user.Email!, encoded); }
        catch (InvalidOperationException)
        {
            logger.LogError("Password reset mail requires a valid App:PublicOrigin.");
            return;
        }

        await TrySendAsync(user.Email!, "Reset your Gather password",
            $"""
            <p>Hi {WebUtility.HtmlEncode(user.FullName)},</p>
            <p>Someone asked to reset the password for your Gather account. If it was you, choose a new password here:</p>
            <p><a href="{WebUtility.HtmlEncode(link)}">{WebUtility.HtmlEncode(link)}</a></p>
            <p>If you didn’t ask for this, you can ignore this email. Your password stays the same.</p>
            """);
    }

    /// <summary>Sets a new password with Identity's reset token.</summary>
    public async Task<AccountResult> ResetPasswordAsync(ResetViewModel model)
    {
        const string invalidLink = "This reset link is invalid or has expired. Request a new one.";

        string token;
        try { token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(model.Token)); }
        catch (FormatException) { return AccountResult.Fail(invalidLink); }

        var user = await users.FindByEmailAsync(model.Email.Trim());
        if (user is null) return AccountResult.Fail(invalidLink);

        var reset = await users.ResetPasswordAsync(user, token, model.NewPassword);
        if (!reset.Succeeded)
        {
            return AccountResult.Fail(reset.Errors
                .Select(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken) ? invalidLink : e.Description)
                .Distinct().ToArray());
        }

        // A successful reset proves the person controls the inbox, so clear failed attempts.
        await users.ResetAccessFailedCountAsync(user);
        await users.SetLockoutEndDateAsync(user, null);
        return AccountResult.Success;
    }

    private async Task<AccountResult> ValidatePasswordAsync(ApplicationUser user, string password)
    {
        if (password.Length is < 8 or > 100)
            return AccountResult.Fail("Choose a password of 8 to 100 characters.");
        var errors = new List<string>();
        foreach (var validator in users.PasswordValidators)
        {
            var validated = await validator.ValidateAsync(users, user, password);
            errors.AddRange(validated.Errors.Select(error => error.Description));
        }
        return errors.Count == 0 ? AccountResult.Success : AccountResult.Fail(errors.Distinct().ToArray());
    }

    private async Task NotifyExistingAccountAsync(string address)
    {
        var account = await users.FindByEmailAsync(address);
        if (account is not { Status: UserStatuses.Active, Email: { } inbox }) return;
        if (!account.EmailConfirmed)
        {
            await SendVerificationCodeAsync(account);
            return;
        }
        if (!TryStartCooldown("verify", inbox)) return;

        Uri origin;
        try { origin = new PublicLinks(configuration, environment).Origin; }
        catch (InvalidOperationException)
        {
            logger.LogError("Account sign-up notices require a valid App:PublicOrigin.");
            return;
        }

        var login = WebUtility.HtmlEncode(new Uri(origin, "/Account/Login").AbsoluteUri);
        var reset = WebUtility.HtmlEncode(new Uri(origin, "/Account/Forgot").AbsoluteUri);
        await TrySendAsync(inbox, "You already have a Gather account",
            $"""
            <p>Someone entered your email address on Gather’s sign-up page.</p>
            <p>If it was you, <a href="{login}">sign in</a> or <a href="{reset}">request a password reset</a>.</p>
            <p>Otherwise you can ignore this message. Your account has not changed.</p>
            """);
    }

    private async Task SendVerificationCodeAsync(ApplicationUser user)
    {
        if (!TryStartCooldown("verify", user.Email!)) return;
        // EmailConfirmationTokenProvider is TokenOptions.DefaultEmailProvider, so this is a six-digit code.
        var code = await users.GenerateEmailConfirmationTokenAsync(user);
        bool delivered = await TrySendAsync(user.Email!, "Your Gather verification code",
            $"""
            <p>Your Gather verification code is:</p>
            <p style="font-size:28px;letter-spacing:6px"><b>{code}</b></p>
            <p>It works for a few minutes. If you didn’t create a Gather account, you can ignore this email.</p>
            """);
        if (!delivered) cache.Remove(CooldownKey("verify", user.Email!));
    }

    private async Task<bool> TrySendAsync(string address, string subject, string body)
    {
        try
        {
            await email.SendAsync(address, subject, body);
            return true;
        }
        catch (Exception error) when (error is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            // Never log addresses, links, provider responses or verification codes.
            logger.LogWarning("Account email delivery failed.");
            return false;
        }
    }

    /// <summary>Gives the new user the room invitations that were sent to their email before they had an account.</summary>
    private async Task AttachInvitationsAsync(ApplicationUser user)
    {
        var linked = await db.RoomMembers
            .Where(m => m.UserId == null && m.Status == "invited" && m.Email == user.Email)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.UserId, user.Id));
        if (linked > 0) logger.LogInformation("Linked {Count} room invitation(s) to user {UserId}", linked, user.Id);
    }

    /// <summary>One email of each kind per address per minute, so the forms can't be used to flood an inbox.</summary>
    private bool TryStartCooldown(string purpose, string address)
    {
        var key = CooldownKey(purpose, address);
        lock (CooldownLock)
        {
            if (cache.TryGetValue(key, out _)) return false;
            cache.Set(key, true, MailCooldown);
            return true;
        }
    }

    private static string CooldownKey(string purpose, string address) =>
        $"mail-cooldown:{purpose}:{address.Trim().ToUpperInvariant()}";
}
