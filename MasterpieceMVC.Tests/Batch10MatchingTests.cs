using Microsoft.EntityFrameworkCore;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Rooms;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

public class Batch10MatchingTests
{
    [Fact]
    public void ConflictingWishesGiveAnAnonymousAverageAndLowestFit()
    {
        var group = new GroupFacts(Day, Day, null, 8, [[new(Day, 10, 20)], [new(Day, 10, 20)]],
            [new(25, ["Grill"], ["Indoor"]), new(8, ["Sushi"], ["Outdoor"])]);
        var option = new CandidateFacts("Amman", 10, Day, new(14, 0), 120, false, ["Grill"]);
        var measured = FairnessCalculator.Measure(group, [option, option with { PricePerPerson = 11 }]);
        Assert.All(measured.Options, fit => Assert.Equal((62, 25), fit));
        Assert.True(measured.SomeoneAlwaysCompromises);
    }

    [Fact]
    public void SavedSessionCannotSilentlyMove()
    {
        const string facts = """{"SuggestedDate":"2030-05-10","SuggestedTime":"10:00:00","DurationMinutes":90}""";
        Assert.True(RecommendationService.MatchesSavedSession(facts, Day, new(10, 0), 90));
        Assert.False(RecommendationService.MatchesSavedSession(facts, Day, new(11, 0), 90));
        Assert.False(RecommendationService.MatchesSavedSession(facts, Day, new(10, 0), 120));
    }

    [Fact]
    public async Task SavedFairnessSurvivesCatalogueChanges()
    {
        using var s = new PlanningScenario();
        await s.SubmitAsync(Manager, Member, Third);
        await s.Recommendations.GenerateAsync(s.Room.Id, Manager, new(Generate: true));
        var service = new FairnessService(s.Db, s.Rooms);   // Batch 10: fairness wording is template-only
        var before = await service.ForManagerAsync(s.Room.Id, Manager);
        Assert.NotEmpty(before.Result!.Sentence);
        var snapshots = await s.Db.Recommendations.Select(row => row.RuleScores).ToListAsync();
        foreach (var place in s.Db.Places) place.PriceFrom = 99;
        await s.Db.SaveChangesAsync();
        var after = await service.ForManagerAsync(s.Room.Id, Manager);
        Assert.Equal(before.Result, after.Result);
        Assert.Equal(snapshots, await s.Db.Recommendations.Select(row => row.RuleScores).ToListAsync());
    }

    [Fact]
    public async Task CompleteGroupWithoutDietAnswersIsNotWaiting()
    {
        using var s = new PlanningScenario();
        var row = s.Db.Rooms.Single();
        row.GatherType = "restaurant";
        await s.Db.SaveChangesAsync();
        s.Db.ChangeTracker.Clear();
        foreach (var user in new[] { Manager, Member, Third })
        {
            var answer = Answer();
            answer.Area = "Abdoun";
            Assert.Equal(RoomResult.Ok, await s.Preferences.SaveAsync(s.Room.Id, user, answer));
            s.Db.ChangeTracker.Clear();
        }
        var room = Assert.IsType<RoomDto>(Assert.Single((await s.Rooms.GetForUserAsync(Manager, "Test")).Rooms));
        var group = room.Preferences!["group"];
        Assert.Equal("private", group.DietStatus);
        Assert.Equal("unspecified", group.AreaStatus);
        Assert.Null(group.Area);
    }

    [Fact]
    public void LockRejectsARealSessionThatOnlyStartsWithinTheSlot()
    {
        var session = new MasterpieceMVC.Models.Entities.ActivitySession
        {
            SessionDate = Day, StartTime = new(17, 30), Activity = new() { DurationMinutes = 90 }
        };
        var result = FinalPlanService.ResolveSchedule(new(1, Day, null), session, [[new(Day, 17, 18)]]);
        Assert.NotNull(result.Error);
        Assert.Null(result.Date);
    }

    [Fact]
    public void MissingLocationAndHoursAreNotEvidenceOfAMatch()
    {
        var group = new GroupFacts(Day, Day, "Amman", 20, [], [new(20, [], [])]);
        var option = new CandidateFacts("", 10, Day, new(11, 0), 120, false, []);
        var score = RuleScorer.Score(group, option);
        Assert.Equal(0, score.Parts["hours"]);
        Assert.Contains("City unknown", score.Reasons);
    }

    [Fact]
    public void WholeSessionMustFitEverySlot()
    {
        IReadOnlyList<IReadOnlyList<FreeSlot>> slots = [[new(Day, 9, 20)], [new(Day, 11, 19)]];
        Assert.Equal(new SharedWindow(Day, 11, 19), Assert.Single(SharedAvailability.Intersect(slots)));
        Assert.True(SharedAvailability.Covers(slots, Day, new(17, 30), 90));
        Assert.False(SharedAvailability.Covers(slots, Day, new(17, 30, 1), 90));
        Assert.False(SharedAvailability.Covers(slots, Day, new(10, 59), 90));
        Assert.False(SharedAvailability.Covers(slots, Day, new(11, 0), 0));
        Assert.Empty(SharedAvailability.Intersect([slots[0], [new(Day.AddDays(1), 9, 20)]]));
        Assert.False(SharedAvailability.Covers([[new(Day, 20, 24)]], Day, new(23, 30), 31));
    }

    [Fact]
    public async Task DraftDoesNotReduceBudgetOrCreateAnIntersection()
    {
        using var s = new PlanningScenario();
        await s.SubmitAsync(Manager, Member);
        Assert.Equal(RoomOutcome.Ok, (await s.Preferences.SaveAsync(s.Room.Id, Third, Answer(false, 10))).Outcome);
        var room = Assert.IsType<RoomDto>(Assert.Single((await s.Rooms.GetForUserAsync(Manager, "Test")).Rooms));
        var group = room.Preferences!["group"];
        Assert.Equal((2, 3), (group.Submitted, group.Joined));
        Assert.Null(group.Budget);
        Assert.Empty(group.SharedAvailability);
        Assert.Null(group.Area);
        Assert.Equal("waiting", group.AreaStatus);
    }

    [Fact]
    public async Task ShortOverlapIsSharedButCannotFitFullDayTrip()
    {
        using var s = new PlanningScenario();
        await s.SubmitAsync(Manager, Member);
        var final = Answer(true, 15);
        final.Slots[0].FromHour = 14;
        Assert.Equal(RoomOutcome.Ok, (await s.Preferences.SaveAsync(s.Room.Id, Third, final)).Outcome);
        var room = Assert.IsType<RoomDto>(Assert.Single((await s.Rooms.GetForUserAsync(Manager, "Test")).Rooms));
        var group = room.Preferences!["group"];
        Assert.Null(group.Budget);
        Assert.Empty(group.SharedAvailability);
        Assert.Equal("shared", group.AvailabilityStatus);
        Assert.Equal("noCandidates", (await s.Recommendations.GenerateAsync(s.Room.Id, Manager, new(Generate: true))).Payload!.State);
    }

    [Fact]
    public async Task UnknownPriceIsNotFreeAndHardCeilingIsExplicit()
    {
        using var s = new PlanningScenario(places: 4);
        await s.SubmitAsync(Manager, Member, Third);
        var places = s.Db.Places.OrderBy(p => p.Id).ToList();
        places[0].PriceFrom = null;
        places[1].PriceFrom = 25;
        places[2].PriceFrom = 37.50m;
        places[3].PriceFrom = 37.51m;
        await s.Db.SaveChangesAsync();
        var options = (await new CandidateService(s.Db).FindAsync(s.Room.Id))!.Candidates;
        Assert.Equal(new decimal[] { 25 }, options.Select(c => c.Facts.PricePerPerson).Order());
        Assert.Single(options, c => c.Facts.PricePerPerson <= 25);
        var saved = (await s.Recommendations.GenerateAsync(s.Room.Id, Manager, new(Generate: true))).Payload!;
        Assert.All(saved.Items, item =>
        {
            Assert.Equal(Day, item.SuggestedDate);
            Assert.Equal(new TimeOnly(10, 0), item.SuggestedTime);
            Assert.Equal(480, item.DurationMinutes);
            Assert.Empty(item.Dist);
        });
        Assert.All(s.Db.Recommendations, row => Assert.Null(row.PlannedDate));
        Assert.All(options, c => Assert.Equal(new TimeOnly(10, 0), c.Facts.Start));
    }

    [Fact]
    public async Task PriceChangeDuringRankingDoesNotSaveStaleFacts()
    {
        var ranker = new ChangedCatalogue();
        using var s = new PlanningScenario(ranker: ranker);
        await s.SubmitAsync(Manager, Member, Third);
        ranker.Change = () =>
        {
            foreach (var place in s.Db.Places) place.PriceFrom = 99;
            s.Db.SaveChanges();
        };
        var result = await s.Recommendations.GenerateAsync(s.Room.Id, Manager, new(Generate: true));
        Assert.Equal(RoomOutcome.Conflict, result.Fail!.Outcome);
        Assert.Empty(s.Db.Recommendations);
    }

    private sealed class ChangedCatalogue : IOptionRanker
    {
        public Action Change { get; set; } = null!;
        public Task<OptionRankingResult> RankAsync(OptionRankingRequest request, CancellationToken cancellationToken = default)
        {
            Change();
            return new RuleRanker().RankAsync(request, cancellationToken);
        }
    }
}
