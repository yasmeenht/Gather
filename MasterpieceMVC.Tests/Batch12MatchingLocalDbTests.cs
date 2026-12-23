using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Tests;

[Collection(VotingLocalDbCollection.Name)]
public class Batch12MatchingLocalDbTests(VotingLocalDbFixture database)
{
    [Theory]
    [InlineData("restaurant")]
    [InlineData("activity")]
    public async Task RankingReceivesOnlyLocalOpenOptionsAndReplaysOriginalPrice(string kind)
    {
        await using var db = database.CreateContext();
        var day = PlanningScenario.Day;
        var now = DateTime.UtcNow;
        var today = PartnerVisibility.AmmanToday();
        var manager = User();
        var local = await db.Cities.SingleAsync(c => c.Name == "Irbid");
        var remote = await db.Cities.SingleAsync(c => c.Name == "Amman");
        var room = new Room
        {
            CreatedByUser = manager, Name = "SQL city test", JoinCode = Guid.NewGuid().ToString("N")[..12],
            GatherType = kind, City = local, Stage = "prefs", StartDate = day, EndDate = day
        };
        db.RoomMembers.Add(new RoomMember { Room = room, User = manager, Role = "manager", Status = "joined", JoinedAt = now });

        Partner CreatePartner(int city, string name, bool fits)
        {
            var owner = User();
            var partner = new Partner
            {
                Name = name, PartnerType = kind, Owner = owner, IsPublished = true, SetupDoneAt = now, CityId = city,
                Email = owner.Email!, Phone = "0790000000",
                Application = new PartnerApplication
                {
                    User = owner, PartnerType = kind, CityId = city, Status = "approved",
                    BusinessName = name, OwnerName = name, Area = "Test area", Email = owner.Email!,
                    Phone = "0790000000", MapUrl = "https://example.test/map", Answers = "{}",
                    ConsentedAt = now, ReviewedAt = now, ReviewedByUser = manager
                }
            };
            db.PartnerSubscriptions.Add(new PartnerSubscription
            {
                Partner = partner, PlanCode = "trial", Status = "active", StartsOn = today.AddDays(-1),
                EndsOn = today.AddDays(3), ReviewedAt = now, ReviewedByUser = manager
            });
            if (kind == "activity")
            {
                var activity = new Activity
                {
                    Listing = new Listing { Partner = partner, Kind = "activity" },
                    Name = name, Category = "Workshop", DurationMinutes = 120,
                    Price = 12.50m, MinGroup = 1, MaxGroup = 4
                };
                // Everyone is free 10:00-20:00. One session ends a minute too late.
                db.ActivitySessions.Add(new ActivitySession
                {
                    Activity = activity, SessionDate = day, StartTime = new(18, 1), Capacity = 4
                });
                if (fits) db.ActivitySessions.Add(new ActivitySession
                {
                    Activity = activity, SessionDate = day, StartTime = new(11, 30), Capacity = 4
                });
                return partner;
            }
            db.PartnerHours.Add(new PartnerHour
            {
                Partner = partner, Weekday = (byte)day.DayOfWeek, IsClosed = false,
                OpensAt = new TimeOnly(11, 30), ClosesAt = new TimeOnly(13, fits ? 30 : 29)
            });
            var category = new MenuCategory { Partner = partner, Name = "Lunch" };
            void Dish(string name, decimal price, bool sold = false, bool hidden = false) =>
                db.MenuItems.Add(new MenuItem
                {
                    Name = name, Price = price, IsSoldOut = sold, Category = category, Partner = partner,
                    Listing = new Listing { Partner = partner, Kind = "menu_item", Moderation = hidden ? "hidden" : "visible",
                        HiddenReason = hidden ? "spam" : null, ModeratedByUser = hidden ? manager : null }
                });
            Dish("First", 10);
            Dish("Second", 15);
            Dish("Unavailable", 100, sold: true);
            Dish("Removed", 100, hidden: true);
            return partner;
        }

        CreatePartner(remote.Id, "Other city", true);
        CreatePartner(local.Id, "One minute short", false);
        var exact = CreatePartner(local.Id, "Fits exactly", true);
        var answer = PlanningScenario.Answer();
        if (kind == "restaurant")
        {
            // Same city, hours and menu. Only one restaurant has BOTH required tags.
            var partial = CreatePartner(local.Id, "Only vegan", true);
            db.PartnerTags.AddRange(new PartnerTag { Partner = exact, TagId = 9 },
                new PartnerTag { Partner = exact, TagId = 10 }, new PartnerTag { Partner = partial, TagId = 9 });
            answer.OptionIds = [8, 9];
        }
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.Equal(RoomResult.Ok, await new PreferenceService(db, null!).SaveAsync(room.Id, manager.Id, answer));
        db.ChangeTracker.Clear();
        var queries = new RoomQueryService(db, new MailEnvironment("Testing"), new VotingService(db));
        var ranker = new Capture();
        var candidates = new CandidateService(db);
        var matches = new RecommendationService(db, candidates, queries, ranker);
        var first = await matches.GenerateAsync(room.Id, manager.Id, new(Generate: true));
        Assert.Null(first.Fail);
        var item = Assert.Single(first.Payload!.Items);
        Assert.Equal("Fits exactly", item.Name);
        Assert.Equal(12.50m, item.EstimatedSpend);
        Assert.Equal(new TimeOnly(11, 30), item.SuggestedTime);
        Assert.Equal("Irbid", item.City);
        Assert.True(await candidates.CanLockAsync(room.Id, exact.Id, null, item.SessionId, day, new TimeOnly(11, 30), default));
        Assert.False(await candidates.CanLockAsync(room.Id, exact.Id, null, item.SessionId, day, new TimeOnly(11, 31), default));
        if (kind == "restaurant")
            await db.MenuItems.Where(i => i.PartnerId == exact.Id).ExecuteUpdateAsync(u => u.SetProperty(i => i.Price, 99m));
        else
            await db.Activities.Where(a => a.Listing.PartnerId == exact.Id).ExecuteUpdateAsync(u => u.SetProperty(a => a.Price, 99m));
        Assert.Empty((await candidates.FindAsync(room.Id))!.Candidates);
        var replay = await matches.GenerateAsync(room.Id, manager.Id, new(Generate: true));
        Assert.Equal(item.Price, Assert.Single(replay.Payload!.Items).Price);
        Assert.Equal(first.Payload.Message, replay.Payload.Message);
        Assert.Contains("when the recommendations were saved", replay.Payload.Message);
        Assert.Equal(1, ranker.Calls);
    }

    private static ApplicationUser User()
    {
        var name = Guid.NewGuid().ToString("N");
        return new ApplicationUser { FullName = name, UserName = name, Email = name + "@example.test", EmailConfirmed = true };
    }

    private sealed class Capture : IOptionRanker
    {
        public int Calls { get; private set; }
        public Task<OptionRankingResult> RankAsync(OptionRankingRequest request, CancellationToken cancellationToken = default)
        {
            Calls++;
            Assert.Equal("Fits exactly", Assert.Single(request.Candidates).Candidate.Title);
            return new RuleRanker().RankAsync(request, cancellationToken);
        }
    }
}
