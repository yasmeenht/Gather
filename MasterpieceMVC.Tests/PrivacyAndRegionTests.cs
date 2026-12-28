using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Admin;
using MasterpieceMVC.Services.Admin;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Requests;
using Microsoft.EntityFrameworkCore;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

public class PrivacyAndRegionTests
{
    [Theory]
    [InlineData("Downtown", "Downtown Amman", 15)]
    [InlineData("Jabal Amman", "Jabal Amman, 2nd Circle", 15)]
    [InlineData("Abdoun", "Abdoun, Amman", 15)]
    [InlineData("Jabal Weibdeh", "Jabal Weibdeh, Amman", 15)]
    [InlineData("Downtown", "Downtown Hotel", 0)]
    public void AreaMatchingUsesOnlyVerifiedAliases(string member, string place, int points)
    {
        var group = new GroupFacts(Day, Day, "Amman", 25, [], [new(25, [], [], Area: member)]);
        var candidate = new CandidateFacts("Amman", 10, Day, null, 120, false, [], Area: place);
        Assert.Equal(points, RuleScorer.Score(group, candidate).Parts["city"]);
        Assert.Equal(0, RuleScorer.Score(group, candidate with { City = "Irbid" }).Parts["city"]);
    }

    [Theory]
    [InlineData("North Jordan", "north", 15)]
    [InlineData("North Jordan", "south", 0)]
    [InlineData("Central Jordan", "central", 15)]
    [InlineData("South Jordan", "south", 15)]
    [InlineData("Anywhere in Jordan", "south", 15)]
    [InlineData("North Jordan", null, 0)]
    public void TourismScoresSupportedRegions(string choice, string? place, int points)
    {
        var group = new GroupFacts(Day, Day, null, 25, [], [new(25, [], [], Area: choice)], Tourism: true);
        var candidate = new CandidateFacts("Somewhere", 10, Day, null, 120, false, [], Area: "Town", Region: place);
        Assert.Equal(points, RuleScorer.Score(group, candidate).Parts["city"]);
    }

    [Fact]
    public async Task ZeroPriceNeedsExplicitConfirmationOnCreate()
    {
        using var s = new PlanningScenario();
        await AdministratorSettingsTests.MakeAdminAsync(s, Manager);
        s.Db.SiteSettings.Add(new SiteSetting { SettingsId = 1 });
        await s.Db.SaveChangesAsync();
        var service = new AdminPlaceService(s.Db);
        var input = new PlaceInput("Free site", "destination", "Park", null, "Area", 0m, null, null, null, null);
        var initial = await s.Db.Places.CountAsync();
        var rejected = await service.SaveAsync(null, Manager, input, default);
        Assert.Equal(400, rejected.StatusCode);
        Assert.Equal(initial, await s.Db.Places.CountAsync());
        Assert.Equal(204, (await service.SaveAsync(null, Manager, input with { ConfirmFreeEntry = true }, default)).StatusCode);
        Assert.Equal("Free entry", await s.Db.Places.Where(p => p.Name == "Free site").Select(p => p.PriceLabel).SingleAsync());
        Assert.Contains("already in the list", (await service.SaveAsync(null, Manager, input with { ConfirmFreeEntry = true }, default)).Message);
    }

    [Fact]
    public async Task NorthRoomAdmitsAjlounYetRejectsAqaba()
    {
        using var s = new PlanningScenario(places: 2);
        var places = await s.Db.Places.OrderBy(p => p.Id).ToListAsync();
        places[0].City = new City { Name = "Ajloun", Region = "north" };
        places[1].City = new City { Name = "Aqaba", Region = "south" };
        await s.Db.SaveChangesAsync();
        await s.Db.Rooms.ExecuteUpdateAsync(update => update.SetProperty(room => room.Region, "north"));
        await s.SubmitAsync(Manager, Member, Third);
        var pool = await new CandidateService(s.Db).FindAsync(s.Room.Id);
        Assert.Equal("Ajloun", Assert.Single(pool!.Candidates).Facts.City);
    }

    [Fact]
    public async Task TwoMemberResponsesHidePrivateBudgetAndLocationAndPublishOneNoticeForOptedInMember()
    {
        using var s = new PlanningScenario();
        await s.Db.RoomMembers.Where(m => m.UserId == Third)
            .ExecuteUpdateAsync(update => update.SetProperty(m => m.Status, "revoked"));
        await s.SubmitAsync(Manager, Member);
        var one = await s.Db.Preferences.Include(p => p.Member).SingleAsync(p => p.Member.UserId == Member);
        one.Budget = 17.83m;
        one.OriginLatitude = 31.912345m;
        one.OriginLongitude = 35.932345m;
        one.Area = "North Jordan";
        one.MaxDistance = 40;
        await s.Db.Places.ExecuteUpdateAsync(update => update.SetProperty(p => p.Latitude, 31.9m).SetProperty(p => p.Longitude, 35.9m));
        await s.Db.SaveChangesAsync();
        var mine = (await s.Preferences.GetAsync(s.Room.Id, Member))!.Mine!;
        Assert.Equal(17.83m, mine.Budget);
        Assert.Equal(31.912345m, mine.OriginLatitude);

        var payload = await s.Rooms.GetForUserAsync(Manager, "Manager");
        var prefs = Assert.IsType<RoomDto>(Assert.Single(payload.Rooms)).Preferences!["group"];
        Assert.Null(prefs.Budget);
        Assert.Null(prefs.Area);
        Assert.Empty(prefs.Selections);
        Assert.Empty(prefs.SharedAvailability);
        Assert.Equal("shared", prefs.AvailabilityStatus);
        var generate = new GenerateRecommendationsRequest(Generate: true);
        var result = await s.Recommendations.GenerateAsync(s.Room.Id, Manager, generate);
        Assert.Null(result.Fail);
        Assert.All(result.Payload!.Items, row =>
        {
            Assert.Empty(row.Dist);
            Assert.Null(row.Match);
            Assert.Null(row.Explain);
            Assert.Empty(row.Scores);
            Assert.Contains(row.Why, reason => reason.Contains("Everyone was free"));
            Assert.DoesNotContain(row.Why, reason => reason.Contains("North Jordan") || reason.Contains("17.83"));
        });
        await s.Recommendations.GenerateAsync(s.Room.Id, Manager, generate);
        var notice = Assert.Single(await s.Db.Notifications.Where(n => n.Kind == "your_turn").ToListAsync());
        Assert.Equal(Member, notice.UserId);
        var bell = Assert.Single(await new NotificationService(s.Db).ListAsync(Member, default));
        Assert.Equal($"/Recommendations/Index/{s.Room.Id}", bell.Href);
    }

    [Fact]
    public async Task DashboardHonorsExplicitRoundKindWhenRecoveryRoundAlsoTies()
    {
        using var s = new PlanningScenario();
        await s.Db.Rooms.ExecuteUpdateAsync(update => update.SetProperty(room => room.Stage, "vote"));
        s.Db.VoteRounds.AddRange(
            new VoteRound { RoomId = s.Room.Id, RoundNo = 1, Status = "tied", ClosedAt = DateTime.UtcNow },
            new VoteRound { RoomId = s.Room.Id, RoundNo = 2, Status = "tied", ClosedAt = DateTime.UtcNow, IsTieRevote = false });
        await s.Db.SaveChangesAsync();
        var room = Assert.IsType<RoomDto>(Assert.Single((await s.Rooms.GetForUserAsync(Manager, "Manager")).Rooms));
        Assert.False(room.Voting!.Revote);
        Assert.Equal("startRevote", room.Voting.NextAction);
    }

    [Fact]
    public async Task OrdinaryInquiryAndConversationDoNotExposeThePrivateBudgetTotal()
    {
        using var s = new PlanningScenario();
        var partner = new Partner { Name = "Host", OwnerId = Third, PartnerType = "restaurant" };
        s.Db.PartnerRequests.Add(new PartnerRequest
        {
            Partner = partner, RoomId = s.Room.Id, RequestedBy = Manager, GroupSize = 2,
            RequestedDate = Day, TotalBudget = 35.66m, Intent = "reservation"
        });
        await s.Db.SaveChangesAsync();
        var threads = await new ConversationService(s.Db).ThreadsAsync(s.Room.Id, Member, default);
        Assert.Null(Assert.Single(threads!).Budget);
        var inquiries = await new RequestService(s.Db).ForOwnerAsync(partner.Id, Third, default);
        var inquiry = Assert.Single(inquiries!);
        Assert.Null(inquiry.Budget);
        Assert.Null(inquiry.Plan!.PerPersonBudget);
        Assert.Equal(35.66m, (await s.Db.PartnerRequests.SingleAsync()).TotalBudget);
    }

    [Fact]
    public async Task OptedOutMemberReceivesNoReadyNoticeAndCurrentPriceDoesNotRewriteTheSnapshot()
    {
        using var s = new PlanningScenario();
        await s.Db.Users.Where(user => user.Id == Third).ExecuteUpdateAsync(update => update.SetProperty(user => user.PushEnabled, false));
        await s.SubmitAsync(Manager, Member, Third);
        var result = await s.Recommendations.GenerateAsync(s.Room.Id, Manager, new(Generate: true));
        var first = result.Payload!.Items[0];
        var stored = await s.Db.Recommendations.AsNoTracking().SingleAsync(row => row.Id == first.Id);
        await s.Db.Places.Where(p => p.Id == stored.PlaceId)
            .ExecuteUpdateAsync(update => update.SetProperty(p => p.MandatoryFeePerPerson, 2m));
        var refreshed = (await s.Recommendations.GetAsync(s.Room.Id, Member))!.Items[0];
        Assert.Equal(first.Price, refreshed.Price);
        Assert.Equal(7m, refreshed.CurrentPricePerPerson);
        Assert.True(refreshed.PriceChanged);
        Assert.True(refreshed.Available);
        Assert.Equal(Member, Assert.Single(await s.Db.Notifications.Where(n => n.Kind == "your_turn").ToListAsync()).UserId);
        Assert.Equal(stored.RuleScores, (await s.Db.Recommendations.AsNoTracking().SingleAsync(row => row.Id == first.Id)).RuleScores);
    }
}
