using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Rooms;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

public class Batch10MatchingTests
{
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
        Assert.Equal((2, 3, 25m), (group.Submitted, group.Joined, group.Budget));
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
        Assert.Equal(15m, group.Budget);
        Assert.Equal(new SharedWindow(Day, 14, 20), Assert.Single(group.SharedAvailability));
        Assert.Equal("noCandidates", (await s.Recommendations.GenerateAsync(s.Room.Id, Manager, new(Generate: true))).Payload!.State);
    }

    [Fact]
    public async Task UnknownPriceIsNotFreeAndCurrentToleranceIsExplicit()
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
        Assert.Equal(new decimal[] { 25, 37.50m }, options.Select(c => c.Facts.PricePerPerson).Order());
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
