using MasterpieceMVC.Data;
using MasterpieceMVC.Data.Seeding;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace MasterpieceMVC.Tests;

/// <summary>The step that opens the example partners must never touch a real account or an administrator.</summary>
public class DemoPartnerAccessTests
{
    private const string Known = "Example-Pass-A1", Own = "Someones-Own-A1";

    [Fact]
    public async Task OnlyExamplePartnersGetTheExamplePassword()
    {
        using var s = new PlanningScenario();
        var builder = new ServiceCollection();
        builder.AddLogging();
        builder.AddSingleton(s.Db);
        builder.AddDataProtection();
        builder.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole<int>>().AddEntityFrameworkStores<GatherDbContext>().AddDefaultTokenProviders();
        using var services = builder.BuildServiceProvider();
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole<int>>>();
        if (!await roles.RoleExistsAsync(AppRoles.Admin)) await roles.CreateAsync(new IdentityRole<int>(AppRoles.Admin));

        async Task<ApplicationUser> AddAsync(string email)
        {
            var user = new ApplicationUser { Email = email, UserName = email, FullName = "Someone" };
            Assert.True((await users.CreateAsync(user, Own)).Succeeded);
            return user;
        }
        var partner = await AddAsync("tables@gather.demo");
        var person = await AddAsync("person@example.test");
        var lookalike = await AddAsync("person@gather.demo.example.test");
        var admin = await AddAsync("admin@gather.demo");
        await users.AddToRoleAsync(admin, AppRoles.Admin);

        Assert.Equal(1, await DemoPartnerAccess.OpenAsync(users, Known));
        Assert.Equal(0, await DemoPartnerAccess.OpenAsync(users, Known));       // running it again changes nothing

        Assert.True(await users.CheckPasswordAsync(partner, Known));
        foreach (var other in new[] { person, lookalike, admin }) Assert.True(await users.CheckPasswordAsync(other, Own));
    }
}
