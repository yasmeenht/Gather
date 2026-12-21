using MasterpieceMVC.Data;
using MasterpieceMVC.Services.Admin;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace MasterpieceMVC.Services.Accounts;

/// <summary>
/// Identity's sign-in rules plus a check for an active account and confirmed email on session revalidation.
/// The same check runs when the security stamp is revalidated, so an open session of a user
/// who is made inactive or suspended ends at the next check (see SecurityStampValidatorOptions in Program.cs).
/// </summary>
public sealed class GatherSignInManager(
    UserManager<ApplicationUser> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory,
    IOptions<IdentityOptions> optionsAccessor,
    ILogger<SignInManager<ApplicationUser>> logger,
    IAuthenticationSchemeProvider schemes,
    IUserConfirmation<ApplicationUser> confirmation,
    GatherDbContext db)
    : SignInManager<ApplicationUser>(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
{
    public override async Task<bool> CanSignInAsync(ApplicationUser user) =>
        CanUseAccount(user) && await base.CanSignInAsync(user) &&
        (!await SiteSettingsService.MaintenanceAsync(db, default) ||
            await AccountRoles.IsActiveAdministratorAsync(db, user.Id));

    public override async Task<bool> ValidateSecurityStampAsync(ApplicationUser? user, string? securityStamp) =>
        user is not null && CanUseAccount(user) && await base.ValidateSecurityStampAsync(user, securityStamp);

    private static bool CanUseAccount(ApplicationUser user) =>
        user.EmailConfirmed && user.Status == UserStatuses.Active;
}
