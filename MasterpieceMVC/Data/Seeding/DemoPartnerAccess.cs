using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Data.Seeding;

/// <summary>
/// Development only. The invented example partners start with a password nobody knows. This gives them Demo:Password,
/// so the partner portal can be opened on this computer. It touches only addresses that end in @gather.demo, never an administrator.
/// <code>dotnet run --project MasterpieceMVC -- --open-demo-partners</code>
/// </summary>
public static class DemoPartnerAccess
{
    public const string Flag = "--open-demo-partners";
    private const string Domain = "@gather.demo";

    public static async Task RunAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var password = scope.ServiceProvider.GetRequiredService<IConfiguration>()["Demo:Password"];
        if (string.IsNullOrWhiteSpace(password)) throw new InvalidOperationException("Set Demo:Password first.");
        Console.WriteLine($"Example partners opened: {await OpenAsync(scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(), password)}");
    }

    public static async Task<int> OpenAsync(UserManager<ApplicationUser> users, string password)
    {
        var opened = 0;
        foreach (var user in await users.Users.Where(row => row.Email!.EndsWith(Domain)).ToListAsync())
        {
            if (await users.IsInRoleAsync(user, AppRoles.Admin) || await users.CheckPasswordAsync(user, password)) continue;
            var result = await users.ResetPasswordAsync(user, await users.GeneratePasswordResetTokenAsync(user), password);
            if (!result.Succeeded) throw new InvalidOperationException("The example password does not follow the password rules.");
            opened++;
        }
        return opened;
    }
}
