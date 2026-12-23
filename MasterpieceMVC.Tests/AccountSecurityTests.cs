using System.Net;
using System.Text.RegularExpressions;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Account;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Email;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace MasterpieceMVC.Tests;

// Exercise real Identity token generation, confirmation, passwords and cookies with an in-memory inbox.
public sealed class AccountSecurityTests : IDisposable
{
    private const string Address = "reader+test@example.test";
    private const string Password = "Local-Only-Password9";
    private readonly PlanningScenario database = new();
    private readonly Inbox inbox = new();
    private readonly ServiceProvider services;
    private readonly IServiceScope scope;
    private readonly AccountService accounts;
    private readonly SignInManager<ApplicationUser> signIn;
    private readonly DefaultHttpContext http = new();
    private readonly IHttpContextAccessor accessor;

    public AccountSecurityTests()
    {
        database.Db.SiteSettings.Add(new SiteSetting { SettingsId = 1 });
        database.Db.SaveChanges();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AdminSeed:Email"] = " Admin@example.test ",
            ["App:PublicOrigin"] = "https://gather.example.test"
        }).Build();
        var collection = new ServiceCollection();
        collection.AddSingleton<IConfiguration>(config);
        collection.AddSingleton<IHostEnvironment>(new MailEnvironment("Development"));
        collection.AddLogging();
        collection.AddMemoryCache();
        collection.AddDataProtection().UseEphemeralDataProtectionProvider();
        collection.AddSingleton(database.Db);
        collection.AddSingleton<IEmailSender>(inbox);
        collection.AddScoped<AccountService>();
        collection.AddIdentity<ApplicationUser, IdentityRole<int>>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
            options.SignIn.RequireConfirmedEmail = true;
            options.Tokens.EmailConfirmationTokenProvider = TokenOptions.DefaultEmailProvider;
        }).AddEntityFrameworkStores<GatherDbContext>()
          .AddSignInManager<GatherSignInManager>()
          .AddDefaultTokenProviders();
        services = collection.BuildServiceProvider();
        scope = services.CreateScope();
        http.RequestServices = scope.ServiceProvider;
        http.Request.Host = new HostString("untrusted.example.test");
        accessor = http.RequestServices.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = http;
        accounts = http.RequestServices.GetRequiredService<AccountService>();
        signIn = http.RequestServices.GetRequiredService<SignInManager<ApplicationUser>>();
    }

    private static RegisterViewModel Form(string email = Address) =>
        new() { FullName = "Test Reader", Email = email, Password = Password, ConfirmPassword = Password };

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task ClosedRegistrationDoesNotCreateAUserOrSendMail(bool signups, bool maintenance)
    {
        var settings = await database.Db.SiteSettings.FindAsync((byte)1);
        settings!.SignupsOpen = signups;
        settings.MaintenanceMode = maintenance;
        await database.Db.SaveChangesAsync();
        var result = await accounts.RegisterAsync(Form());
        Assert.False(result.Succeeded);
        Assert.Contains("temporarily closed", Assert.Single(result.Errors));
        Assert.Null(await signIn.UserManager.FindByEmailAsync(Address));
        Assert.Empty(inbox.Messages);
    }

    [Fact]
    public async Task MaintenanceOnlyAllowsAdministratorSignIn()
    {
        await accounts.RegisterAsync(Form());
        Assert.True((await accounts.VerifyEmailAsync(Address, inbox.Code, Password, "Verified Reader")).Succeeded);
        var user = await signIn.UserManager.FindByEmailAsync(Address);
        var settings = await database.Db.SiteSettings.FindAsync((byte)1);
        settings!.MaintenanceMode = true;
        await database.Db.SaveChangesAsync();
        Assert.False(await signIn.CanSignInAsync(user!));
        await AdministratorSettingsTests.MakeAdminAsync(database, user!.Id);
        Assert.True(await signIn.CanSignInAsync(user));
    }

    [Fact]
    public async Task ReservedAdminAddressCannotBeRegisteredEvenWithoutSeedPassword()
    {
        var result = await accounts.RegisterAsync(Form("  ADMIN@example.TEST "));
        Assert.Equal(AccountResult.Success, result);
        Assert.Null(await signIn.UserManager.FindByEmailAsync("admin@example.test"));
        Assert.Empty(inbox.Messages);
    }

    [Fact]
    public async Task DuplicateAndNewSignupHaveSamePublicResultWithoutDuplicateMail()
    {
        Assert.Equal(AccountResult.Success, await accounts.RegisterAsync(Form()));
        Assert.Equal(AccountResult.Success, await accounts.RegisterAsync(Form(Address.ToUpperInvariant())));
        Assert.Single(inbox.Messages);
        Assert.Equal(1, await database.Db.Users.CountAsync(user => user.NormalizedEmail == Address.ToUpperInvariant()));
    }

    [Fact]
    public async Task DuplicateUnconfirmedSignupCanResendTheCodeWithoutChangingTheAccount()
    {
        var user = new ApplicationUser { Email = Address, UserName = Address, FullName = "Existing", EmailConfirmed = false };
        Assert.True((await signIn.UserManager.CreateAsync(user, Password)).Succeeded);
        Assert.Equal(AccountResult.Success, await accounts.RegisterAsync(Form(Address.ToUpperInvariant())));
        Assert.Single(inbox.Messages);
        Assert.False((await signIn.UserManager.FindByEmailAsync(Address))!.EmailConfirmed);
        Assert.True((await accounts.VerifyEmailAsync(Address, inbox.Code, Password, "Verified Reader")).Succeeded);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EmailProofSavesTheVerifierCredentialInsteadOfAnyUnconfirmedCredential(bool legacy)
    {
        const string initialPassword = "Initial-Test-Password9";
        if (legacy)
        {
            var pending = new ApplicationUser { FullName = "Pending", Email = Address, UserName = Address };
            Assert.True((await signIn.UserManager.CreateAsync(pending, initialPassword)).Succeeded);
        }
        Assert.True((await accounts.RegisterAsync(Form())).Succeeded);
        var user = (await signIn.UserManager.FindByEmailAsync(Address))!;
        Assert.Equal(legacy, user.PasswordHash is not null);
        Assert.False((await accounts.VerifyEmailAsync(Address, inbox.Code, "", "Verified Reader")).Succeeded);
        Assert.True((await accounts.VerifyEmailAsync(Address, inbox.Code, Password, "Verified Reader")).Succeeded);
        var verified = (await signIn.UserManager.FindByEmailAsync(Address))!;
        Assert.True(verified.EmailConfirmed);
        Assert.Equal("Verified Reader", verified.FullName);
        Assert.True(await signIn.UserManager.CheckPasswordAsync(verified, Password));
        Assert.False(await signIn.UserManager.CheckPasswordAsync(verified, initialPassword));
    }

    [Fact]
    public async Task DuplicateConfirmedSignupQuietlyNotifiesTheOwnerFromTheTrustedOrigin()
    {
        var user = new ApplicationUser { Email = Address, UserName = Address, FullName = "Existing", EmailConfirmed = true };
        Assert.True((await signIn.UserManager.CreateAsync(user, Password)).Succeeded);
        Assert.Equal(AccountResult.Success, await accounts.RegisterAsync(Form(Address.ToUpperInvariant())));
        Assert.Equal(AccountResult.Success, await accounts.RegisterAsync(Form(Address)));
        var message = Assert.Single(inbox.Messages);
        Assert.Contains("https://gather.example.test/pages/login/login.html", message);
        Assert.Contains("https://gather.example.test/pages/forgot/forgot.html", message);
        Assert.DoesNotContain("untrusted.example.test", message);
        Assert.DoesNotContain("token=", message);
        Assert.Equal(1, await database.Db.Users.CountAsync(row => row.Email == Address));
    }

    [Fact]
    public async Task RegistrationRequiresProofBeforeLoginAndAConfirmedCodeCannotBeReplayed()
    {
        Assert.True((await accounts.RegisterAsync(Form())).Succeeded);
        var user = await signIn.UserManager.FindByEmailAsync(Address);
        Assert.NotNull(user);
        Assert.False(user.EmailConfirmed);
        Assert.False(await signIn.ValidateSecurityStampAsync(user, user.SecurityStamp));
        Assert.True((await signIn.PasswordSignInAsync(user, Password, false, true)).IsNotAllowed);
        Assert.Equal(0, http.Response.Headers.SetCookie.Count);
        await accounts.ResendVerificationCodeAsync(Address.ToUpperInvariant());
        Assert.Single(inbox.Messages);
        Assert.False((await accounts.VerifyEmailAsync(Address, inbox.WrongCode, Password, "Verified Reader")).Succeeded);
        Assert.True((await accounts.VerifyEmailAsync(Address, inbox.Code, Password, "Verified Reader")).Succeeded);
        Assert.True(user.EmailConfirmed);
        Assert.True(http.Response.Headers.SetCookie.Count > 0);
        Assert.False((await accounts.VerifyEmailAsync(Address, inbox.Code, Password, "Verified Reader")).Succeeded);
        Assert.True((await signIn.PasswordSignInAsync(user, Password, false, true)).Succeeded);
    }

    [Fact]
    public async Task SuspendedAccountsCannotConfirmSignInOrKeepAnExistingSession()
    {
        await accounts.RegisterAsync(Form());
        var user = await signIn.UserManager.FindByEmailAsync(Address);
        Assert.NotNull(user);
        user.Status = "suspended";
        await database.Db.SaveChangesAsync();
        Assert.False((await accounts.VerifyEmailAsync(Address, inbox.Code, Password, "Verified Reader")).Succeeded);
        Assert.False(user.EmailConfirmed);
        user.Status = "active";
        await database.Db.SaveChangesAsync();
        Assert.True((await accounts.VerifyEmailAsync(Address, inbox.Code, Password, "Verified Reader")).Succeeded);
        Assert.True(await signIn.ValidateSecurityStampAsync(user, user.SecurityStamp));
        user.Status = "suspended";
        await database.Db.SaveChangesAsync();
        Assert.False(await signIn.ValidateSecurityStampAsync(user, user.SecurityStamp));
        Assert.True((await signIn.PasswordSignInAsync(user, Password, false, true)).IsNotAllowed);
    }

    [Fact]
    public async Task WrongPasswordsLockAnOtherwiseConfirmedAccount()
    {
        await accounts.RegisterAsync(Form());
        Assert.True((await accounts.VerifyEmailAsync(Address, inbox.Code, Password, "Verified Reader")).Succeeded);
        for (int i = 0; i < 5; i++)
            await signIn.PasswordSignInAsync(Address, "incorrect", false, true);
        Assert.True((await signIn.PasswordSignInAsync(Address, Password, false, true)).IsLockedOut);
    }

    [Fact]
    public async Task WrongCodesTriggerLockoutEvenWithTheCorrectCodeAfterwards()
    {
        await accounts.RegisterAsync(Form());
        for (int i = 0; i < 5; i++)
            Assert.False((await accounts.VerifyEmailAsync(Address, inbox.WrongCode, Password, "Verified Reader")).Succeeded);
        var user = await signIn.UserManager.FindByEmailAsync(Address);
        Assert.True(await signIn.UserManager.IsLockedOutAsync(user!));
        Assert.False((await accounts.VerifyEmailAsync(Address, inbox.Code, Password, "Verified Reader")).Succeeded);
        Assert.Equal(0, http.Response.Headers.SetCookie.Count);
    }

    [Fact]
    public async Task DeliveryFailureLeavesUnconfirmedUserWithWorkingResend()
    {
        inbox.Fail = true;
        var registration = await accounts.RegisterAsync(Form());
        Assert.Equal(AccountResult.Success, registration);
        Assert.False((await signIn.UserManager.FindByEmailAsync(Address))!.EmailConfirmed);
        Assert.Equal(0, http.Response.Headers.SetCookie.Count);
        inbox.Fail = false;
        await accounts.ResendVerificationCodeAsync(Address);
        Assert.True((await accounts.VerifyEmailAsync(Address, inbox.Code, Password, "Verified Reader")).Succeeded);
        inbox.Fail = true;
        await accounts.SendPasswordResetAsync(Address);
        Assert.Single(inbox.Messages);
    }

    [Fact]
    public async Task ResetRequiresConfirmationUsesTrustedHostAndRejectsReusedToken()
    {
        await accounts.RegisterAsync(Form());
        await accounts.SendPasswordResetAsync("absent@example.test");
        await accounts.SendPasswordResetAsync(Address);
        Assert.Single(inbox.Messages);
        Assert.True((await accounts.VerifyEmailAsync(Address, inbox.Code, Password, "Verified Reader")).Succeeded);
        await accounts.SendPasswordResetAsync(Address);
        await accounts.SendPasswordResetAsync(Address);
        Assert.Equal(2, inbox.Messages.Count);
        var link = WebUtility.HtmlDecode(Regex.Match(inbox.Messages.Last(), "href=\\\"([^\\\"]+)").Groups[1].Value);
        var url = new Uri(link);
        Assert.Equal("https://gather.example.test/pages/reset/reset.html", url.GetLeftPart(UriPartial.Path));
        var query = QueryHelpers.ParseQuery(url.Query);
        Assert.Equal(Address, query["email"].ToString());
        var form = new ResetViewModel { Email = Address, Token = query["token"].ToString(), NewPassword = "Only-Test-Password2" };
        Assert.True((await accounts.ResetPasswordAsync(form)).Succeeded);
        Assert.False((await accounts.ResetPasswordAsync(form)).Succeeded);
    }

    private sealed class Inbox : IEmailSender
    {
        public bool Fail { get; set; }
        public List<string> Messages { get; } = [];
        public string Code => Regex.Match(Messages.Single(), @"<b>([0-9]{6})</b>").Groups[1].Value;
        public string WrongCode => Code == "000000" ? "111111" : "000000";
        public Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default)
        {
            if (Fail) throw new InvalidOperationException("Synthetic delivery failure");
            Messages.Add(htmlBody);
            return Task.CompletedTask;
        }
    }

    public void Dispose()
    {
        accessor.HttpContext = null;
        scope.Dispose();
        services.Dispose();
        database.Dispose();
    }
}
