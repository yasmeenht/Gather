using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Data.Seeding;

/// <summary>
/// Development only. Gives the example businesses a year of invented history: people, Gathers, votes, requests, bookings, event studios,
/// messages, notices and page views. Everything is saved as normal rows, so the portal counts it the same way it counts real use.
/// It adds rows and never removes one. On the example accounts it moves only the day they joined to before their first request,
/// and fills the seats a restaurant gives to Gather where nobody entered a number. Running it again changes nothing.
/// <code>dotnet run --project MasterpieceMVC -- --seed-history</code>
/// </summary>
public static class DemoHistory
{
    public const string Flag = "--seed-history", Domain = "@gather.demo", AdminEmail = "admin" + Domain, FirstPerson = "yara.haddad" + Domain;
    /// <summary>These two come from --seed-demo and take part as well.</summary>
    private static readonly string[] Friends = ["gather.demo.lina@example.test", "gather.demo.rami@example.test"];

    public static async Task RunAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var password = scope.ServiceProvider.GetRequiredService<IConfiguration>()["Demo:Password"];
        if (string.IsNullOrWhiteSpace(password)) throw new InvalidOperationException("Set Demo:Password first.");
        var added = await SeedAsync(scope.ServiceProvider.GetRequiredService<GatherDbContext>(),
            scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(), password, DateTime.UtcNow);
        Console.WriteLine(added is null ? "The example history is already there. Nothing was changed." : "Example history added:");
        if (added is null) return;
        foreach (var (name, count) in added) Console.WriteLine($"  {name,-16} {count}");
    }

    /// <summary>Null when the history is already there. All or nothing: one transaction holds the whole year.</summary>
    public static async Task<IReadOnlyDictionary<string, int>?> SeedAsync(GatherDbContext db, UserManager<ApplicationUser> users, string password, DateTime now)
    {
        if (await users.FindByEmailAsync(FirstPerson) is not null) return null;
        if (!await db.Partners.AnyAsync(row => row.Owner.Email!.EndsWith(Domain))) throw new InvalidOperationException("Run --import-demo-providers first.");
        db.Database.SetCommandTimeout(TimeSpan.FromMinutes(5));
        await using var transaction = await db.Database.BeginTransactionAsync();

        // A whole year of columns in the charts, and a little before it for the comparisons.
        var start = now.Date.AddDays(-372);
        await db.Partners.Where(row => row.Owner.Email!.EndsWith(Domain) && row.CreatedAt > start)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.CreatedAt, start.AddDays(-20)));
        await db.PartnerApplications.Where(row => row.Email.EndsWith(Domain) && row.Status == "approved" && row.SubmittedAt > start)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.SubmittedAt, start.AddDays(-24)).SetProperty(row => row.ReviewedAt, start.AddDays(-20)));
        await db.Users.Where(row => (row.Email!.EndsWith(Domain) || Friends.Contains(row.Email)) && row.CreatedAt > start)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.CreatedAt, start.AddDays(-25)));
        await db.Partners.Where(row => row.Owner.Email!.EndsWith(Domain) && row.PartnerType == "restaurant" && row.GatherSeats == null && row.TotalSeats >= 40)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.GatherSeats, (short)40));

        var random = new Random(20261226);
        await CreateAsync(users, new ApplicationUser { FullName = "Demo Administrator", Email = AdminEmail, CreatedAt = start.AddDays(-30) }, password, AppRoles.Admin);
        var people = new List<DemoPerson>();
        for (var index = 0; index < DemoWords.People; index++)
        {
            var (first, last) = DemoWords.Person(index);
            // The first ones are in docs/test-accounts.md. They were there from the start and meet more often.
            var known = index < 8;
            var user = new ApplicationUser
            {
                FullName = $"{first} {last}", Email = $"{first}.{last}".ToLowerInvariant() + Domain, CityId = null,
                CreatedAt = known ? start.AddDays(-24) : start.AddDays(-22 + random.Next(0, 250))
            };
            await CreateAsync(users, user, password);
            people.Add(new(user.Id, first, user.CreatedAt, known ? 3 : 2));
        }
        foreach (var friend in await db.Users.AsNoTracking().Where(row => Friends.Contains(row.Email)).OrderBy(row => row.Id).ToListAsync())
            people.Add(new(friend.Id, friend.FullName.Split(' ')[0], friend.CreatedAt, 4));

        db.ChangeTracker.Clear();
        var writer = new DemoHistoryWriter(db, now, start, random, people);
        var added = await writer.WriteAsync();
        await transaction.CommitAsync();
        added["people"] = DemoWords.People;
        return added;
    }

    private static async Task CreateAsync(UserManager<ApplicationUser> users, ApplicationUser user, string password, string? role = null)
    {
        (user.UserName, user.EmailConfirmed, user.Status, user.EmailMyTurn) = (user.Email, true, UserStatuses.Active, false);
        var result = await users.CreateAsync(user, password);
        if (result.Succeeded && role is not null) result = await users.AddToRoleAsync(user, role);
        if (!result.Succeeded) throw new InvalidOperationException($"{user.Email}: " + string.Join(" ", result.Errors.Select(error => error.Description)));
    }
}

internal sealed record DemoPerson(int Id, string First, DateTime Joined, int Weight);
