using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Rooms;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Data;

public static class DemoDataSeeder
{
    public const string Flag = "--seed-demo";
    private const decimal Budget = 35m;

    public static async Task SeedAsync(IServiceProvider services, string[] args)
    {
        if (!args.Contains(Flag)) return;
        if (!services.GetRequiredService<IHostEnvironment>().IsDevelopment())
            throw new InvalidOperationException("Demo rooms are only available in Development.");

        var password = services.GetRequiredService<IConfiguration>()["Demo:Password"];
        if (string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Set Demo:Password in development user secrets first.");

        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;
        var db = provider.GetRequiredService<GatherDbContext>();
        if (!await db.Places.AnyAsync(p => p.Kind == "destination" && p.Status == "live" &&
            p.PriceFrom != null && p.PriceFrom <= Budget * CandidateService.BudgetCap))
            throw new InvalidOperationException("Add an eligible live destination before preparing demo rooms.");

        var users = provider.GetRequiredService<UserManager<ApplicationUser>>();
        int manager = await DemoUserAsync(users, "lina", "Lina Khalil", password);
        int friend = await DemoUserAsync(users, "rami", "Rami Nasser", password);
        int[] participants = [manager, friend];
        var rooms = provider.GetRequiredService<RoomService>();
        var preferences = provider.GetRequiredService<PreferenceService>();
        var voting = provider.GetRequiredService<VotingService>();
        var final = provider.GetRequiredService<FinalPlanService>();
        // Never resolve the configured live ranker for demo data.
        var matches = new RecommendationService(db, new CandidateService(db),
            provider.GetRequiredService<RoomQueryService>(), new RuleRanker());

        (string Stage, string Name)[] examples =
        [
            ("setup", "Cousins on the road"), ("prefs", "A Saturday outdoors"),
            ("recs", "Exploring Jordan together"), ("vote", "Our next day trip"),
            ("final", "A birthday adventure"), ("done", "An afternoon with friends")
        ];
        var today = PartnerVisibility.AmmanToday();
        foreach (var (stage, name) in examples)
        {
            // Never rewind a room someone has already used for a demonstration.
            if (await db.Rooms.AnyAsync(r => r.CreatedBy == manager && r.Name == name)) continue;
            var date = stage == "done" ? today : today.AddDays(7);
            var room = new Room
            {
                Name = name, JoinCode = JoinCode.New(), GatherType = "tourism", StartDate = date, EndDate = date
            };
            Check(await rooms.CreateAsync(room, manager));
            int id = room.Id;
            db.ChangeTracker.Clear();
            Check(await rooms.JoinAsync(room.JoinCode, friend));
            if (stage == "setup") continue;

            foreach (int user in participants)
            {
                db.ChangeTracker.Clear();
                Check(await preferences.SaveAsync(id, user, new PreferencesViewModel
                {
                    Budget = Budget, Submit = true,
                    Slots = [new SlotInput { Date = date, FromHour = 10, ToHour = 18 }]
                }));
                if (stage == "prefs") break;
            }
            if (stage == "prefs") continue;

            db.ChangeTracker.Clear();
            var result = await matches.GenerateAsync(id, manager, new(Generate: true));
            if (result.Fail != null) Check(result.Fail);
            if (result.Payload?.Items.Count is not > 0)
                throw new InvalidOperationException("No eligible demo destinations were found.");
            if (stage == "recs") continue;

            db.ChangeTracker.Clear();
            Check(await voting.OpenAsync(id, manager, "Lina"));
            if (stage == "vote") continue;

            int choice = result.Payload.Items.First().Id;
            foreach (int user in participants)
            {
                db.ChangeTracker.Clear();
                Check(await voting.CastAsync(id, user, choice));
            }
            db.ChangeTracker.Clear();
            Check(await final.LockAsync(id, manager, new(choice, date, new TimeOnly(10, 0))));
            if (stage == "done")
            {
                db.ChangeTracker.Clear();
                Check(await final.CompleteAsync(id, manager));
            }
        }
    }

    private static async Task<int> DemoUserAsync(UserManager<ApplicationUser> users, string alias, string name, string password)
    {
        string email = $"gather.demo.{alias}@example.test";
        var existing = await users.FindByEmailAsync(email);
        if (existing != null)
        {
            if (existing.UserName != email || existing.FullName != name || !existing.EmailConfirmed ||
                existing.Status != "active" || await users.IsInRoleAsync(existing, Models.AppRoles.Admin) ||
                !await users.CheckPasswordAsync(existing, password))
                throw new InvalidOperationException("Demo account conflict. Existing accounts will not be reset.");
            return existing.Id;
        }
        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, FullName = name };
        var created = await users.CreateAsync(user, password);
        if (!created.Succeeded)
            throw new InvalidOperationException("Could not create demo account. Check the Identity password policy.");
        return user.Id;
    }

    private static void Check(RoomResult result)
    {
        if (result.Outcome != RoomOutcome.Ok)
            throw new InvalidOperationException(result.Message ?? "Demo room setup failed.");
    }
}
