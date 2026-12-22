using MasterpieceMVC.Data;
using MasterpieceMVC.Data.Seeding;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace MasterpieceMVC.Tests;

[Collection(SoloCollection.Name)]
public class DemoDataSeederTests
{
    [Fact]
    public async Task RequiresExplicitFlagDevelopmentAndSecretBeforeDatabaseAccess()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IHostEnvironment>(new MailEnvironment("Production"));
        using var production = services.BuildServiceProvider();
        await DemoDataSeeder.SeedAsync(production, []);
        await Assert.ThrowsAsync<InvalidOperationException>(() => DemoDataSeeder.SeedAsync(production, [DemoDataSeeder.Flag]));
        services.AddSingleton<IHostEnvironment>(new MailEnvironment("Development"));
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        using var dev = services.BuildServiceProvider();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => DemoDataSeeder.SeedAsync(dev, [DemoDataSeeder.Flag]));
        Assert.Contains("Demo:Password", error.Message);
    }

    [Fact]
    public async Task TwoRunsCreateOneRoomPerStageWithoutChangingExistingRooms()
    {
        using var s = new PlanningScenario();
        s.Db.SiteSettings.Add(new SiteSetting { SettingsId = 1 });
        await s.Db.SaveChangesAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IHostEnvironment>(new MailEnvironment("Development"));
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["Demo:Password"] = Guid.NewGuid().ToString("N") + "!aA1";
        services.AddSingleton<IConfiguration>(config);
        services.AddSingleton(s.Db);
        services.AddSingleton(s.Membership);
        services.AddSingleton(s.Preferences);
        services.AddSingleton(s.Rooms);
        services.AddSingleton(s.Voting);
        services.AddSingleton(new FinalPlanService(s.Db, s.Rooms, s.Voting));
        services.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole<int>>().AddEntityFrameworkStores<GatherDbContext>();
        using var provider = services.BuildServiceProvider();
        await DemoDataSeeder.SeedAsync(provider, [DemoDataSeeder.Flag]);
        s.Db.ChangeTracker.Clear();
        await DemoDataSeeder.SeedAsync(provider, [DemoDataSeeder.Flag]);
        Assert.Equal(5, await s.Db.Users.CountAsync());
        Assert.Equal("prefs", (await s.Db.Rooms.SingleAsync(r => r.Id == s.Room.Id)).Stage);
        var stages = await s.Db.Rooms.Where(r => r.Id != s.Room.Id).Select(r => r.Stage).OrderBy(x => x).ToArrayAsync();
        Assert.Equal(new[] { "done", "final", "prefs", "recs", "setup", "vote" }, stages);
        Assert.Equal(2, await s.Db.Recommendations.CountAsync(r => r.IsFinal));
    }
}

/// <summary>
/// Runs alone, after the parallel tests. RecommendationService keeps a static "generating" guard keyed by room id;
/// separate SQLite test databases reuse ids, so the seeder could meet another test's room 1. One database in production.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SoloCollection
{
    public const string Name = "Runs alone";
}
