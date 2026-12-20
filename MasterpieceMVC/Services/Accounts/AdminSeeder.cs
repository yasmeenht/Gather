using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using Microsoft.AspNetCore.Identity;

namespace MasterpieceMVC.Services.Accounts;

/// <summary>
/// Creates the first administrator from configuration (user-secrets in Development), only when no admin exists.
/// <code>
/// dotnet user-secrets set "AdminSeed:Email" "admin@example.com"
/// dotnet user-secrets set "AdminSeed:Password" "a-long-password"
/// dotnet user-secrets set "AdminSeed:FullName" "Gather Admin"
/// </code>
/// </summary>
public static class AdminSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(AdminSeeder));

        if ((await users.GetUsersInRoleAsync(AppRoles.Admin)).Count > 0) return;

        var email = config["AdminSeed:Email"]?.Trim();
        var password = config["AdminSeed:Password"];
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
        {
            logger.LogWarning("No admin exists and AdminSeed:Email / AdminSeed:Password are not set; skipping the admin seed.");
            return;
        }

        if (await users.FindByEmailAsync(email) is not null)
        {
            logger.LogWarning("Admin bootstrap skipped: the email belongs to an existing account");
            return;
        }

        var admin = new ApplicationUser
        {
            FullName = config["AdminSeed:FullName"]?.Trim() is { Length: > 0 } name ? name : "Gather Admin",
            Email = email,
            UserName = email,
            EmailConfirmed = true,
            Status = UserStatuses.Active
        };
        var created = await users.CreateAsync(admin, password);
        if (!created.Succeeded)
            throw new InvalidOperationException("Admin seed failed: " + string.Join(" ", created.Errors.Select(e => e.Description)));

        var added = await users.AddToRoleAsync(admin, AppRoles.Admin);
        if (!added.Succeeded)
            throw new InvalidOperationException("Admin seed failed: " + string.Join(" ", added.Errors.Select(e => e.Description)));
        logger.LogInformation("Seeded administrator user {UserId}", admin.Id);
    }
}
