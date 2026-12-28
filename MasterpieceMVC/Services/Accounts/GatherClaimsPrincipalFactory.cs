using System.Security.Claims;
using MasterpieceMVC.Models.Entities;
using Microsoft.AspNetCore.Identity;
using MasterpieceMVC.Data;
using Microsoft.Extensions.Options;

namespace MasterpieceMVC.Services.Accounts;

/// <summary>
/// Adds the user's full name to the sign-in cookie, so pages can greet them without a database query.
/// The cookie is rebuilt at each security-stamp check (every minute), so a renamed user is picked up.
/// </summary>
public sealed class GatherClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole<int>> roleManager,
    IOptions<IdentityOptions> options,
    GatherDbContext db)
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole<int>>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        if (!string.IsNullOrWhiteSpace(user.FullName))
            identity.AddClaim(new Claim(UserDisplay.FullNameClaim, user.FullName.Trim()));
        // Only for the menus. Every page and every action asks the database again.
        if (await AccountRoles.IsBusinessAsync(db, user.Id)) identity.AddClaim(new Claim(UserDisplay.BusinessClaim, "1"));
        return identity;
    }
}
