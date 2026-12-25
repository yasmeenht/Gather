using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Models.ViewModels.Requests;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using MasterpieceMVC.Services.Tours;
using Microsoft.EntityFrameworkCore;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>Guided tours: the full price, the guide's time, the shortlist, and the choice to go without a guide.</summary>
public class TourTests
{
    private static TimeOnly At(int hour, int minute = 0) => new(hour, minute);
    private static readonly CandidateService.OpeningHours[] Friday = [new(5, false, At(9), At(18))];     // Day is a Friday

    [Fact]
    public void TheFullPriceNeedsEveryEntryFee()
    {
        TourPlace Place(decimal? entry) => new(1, "Petra", "Petra", "Wadi Musa", "south", null, entry, null, null, 0, null, []);
        TourFacts Tour(bool included, params decimal?[] entries) => new(1, 1, "Omar", "Day out", "", 300, false, 60, 5, 1, included, 1, 10, [.. entries.Select(Place)], []);
        Assert.Equal(28m, Tour(false, 8, 4).Price!.PerPerson(6));      // 60 / 6 + 5 + 1 + 12
        Assert.Equal(16m, Tour(true, 8, null).Price!.PerPerson(6));
        Assert.Null(Tour(false, 8, null).Price);
        Assert.Contains("Half day", Tour(true).Tags);
    }

    [Fact]
    public void AGuideLeadsOneTourAtATime()
    {
        GuideTour busy = new(Day.ToDateTime(At(9)), Day.ToDateTime(At(12)), null);
        var diary = new GuideDiary(24, 2, [Day.AddDays(7)], Friday, [busy], []);
        Assert.NotNull(diary.Problem(Day, At(11), 120));
        Assert.Null(diary.Problem(Day, At(12), 120));
        Assert.NotNull(diary.Problem(Day, At(17), 120));               // ends after work
        Assert.NotNull(diary.Problem(Day.AddDays(7), At(12), 60));     // blocked day
        Assert.NotNull((diary with { ToursPerDay = 1 }).Problem(Day, At(12), 120));
        var tomorrow = PartnerVisibility.AmmanNow().AddHours(20);
        var open = new GuideDiary(24, 1, [], [], [], []);
        Assert.Contains("1 day notice", open.Problem(DateOnly.FromDateTime(tomorrow), TimeOnly.FromDateTime(tomorrow), 60));
        Assert.Null(open.Problem(DateOnly.FromDateTime(tomorrow), TimeOnly.FromDateTime(tomorrow), 60, asked: false));
    }

    [Fact]
    public void AClosedPlaceStopsATourAndUnknownHoursDoNot()
    {
        TourPlace Place(TimeOnly? opens, TimeOnly? closes, byte closed = 0) => new(1, "Museum", "", null, null, null, 0, opens, closes, closed, null, []);
        Assert.False(Place(At(8), At(16), closed: 32).OpenDuring(Day, At(9), 120));
        Assert.False(Place(At(8), At(16)).OpenDuring(Day, At(16), 120));
        Assert.True(Place(At(8), At(16)).OpenDuring(Day, At(15), 120));
        Assert.True(Place(null, null).OpenDuring(Day, At(3), 120));
        Assert.Equal("08:00 to 16:00, closed Fri", Place(At(8), At(16), 32).HoursText);
    }

    [Fact]
    public async Task AGroupGetsToursWithTheFullPriceAndTheirGuide()
    {
        using var s = await GuidedAsync();
        var guide = await GuideAsync(s);
        await TourAsync(s, guide, "Walk", input => { input.GroupPrice = 30; input.PersonPrice = 5; });          // 10 + 5 + 5 entry = 20
        await TourAsync(s, guide, "Too expensive", input => input.GroupPrice = 90);
        await TourAsync(s, guide, "Too small", input => input.MaxGroup = 2);
        await TourAsync(s, guide, "Paused", _ => { }, "paused");
        await s.SubmitAsync(Manager, Member, Third);

        var payload = (await s.Recommendations.GenerateAsync(s.Room.Id, Manager, new(Generate: true))).Payload!;
        var item = Assert.Single(payload.Items);
        Assert.Equal(("Walk", "Omar"), (item.Name, item.Tour!.Guide));
        var saved = await s.Db.Recommendations.SingleAsync(row => row.RoomId == s.Room.Id);
        Assert.NotNull(saved.TourId);
        Assert.Contains(await new CandidateService(s.Db).FindAsync(s.Room.Id) is { } set ? set.Candidates : [], row => row.Facts.PricePerPerson == 20);
    }

    [Fact]
    public async Task TheDialogShowsTheTourThatWasClicked()
    {
        // One guide can have two tours in the same top 3.
        using var s = await GuidedAsync();
        var guide = await GuideAsync(s);
        await TourAsync(s, guide, "Walk");
        await TourAsync(s, guide, "Second walk");
        await s.SubmitAsync(Manager, Member, Third);
        var items = (await s.Recommendations.GenerateAsync(s.Room.Id, Manager, new(Generate: true))).Payload!.Items;
        Assert.Equal(2, items.Count);
        s.Db.ChangeTracker.Clear();
        foreach (var item in items)
        {
            var page = Assert.IsType<Microsoft.AspNetCore.Mvc.PartialViewResult>(await s.Page<Controllers.ProvidersController>(Manager).Details(item.ProviderId!, s.Room.Id, item.Tour!.Id, default));
            Assert.Equal(item.Name, Assert.IsType<Models.ViewModels.Providers.ProviderDetailsViewModel>(page.Model).Tour!.Name);
        }
    }

    [Fact]
    public async Task GoingWithoutAGuideIsTheManagersOpenChoice()
    {
        using var s = await GuidedAsync();
        await s.SubmitAsync(Manager, Member);
        var choice = new GuideChoiceService(s.Db, new CandidateService(s.Db));
        Assert.Equal(RoomOutcome.Conflict, (await choice.ChangeAsync(s.Room.Id, Manager, false, default)).Outcome);   // one answer is missing
        s.Db.ChangeTracker.Clear();
        await s.SubmitAsync(Third);
        var none = (await s.Recommendations.GenerateAsync(s.Room.Id, Manager, new(Generate: true))).Payload!;
        Assert.Equal(("noTours", 0), (none.State, none.Items.Count));
        s.Db.ChangeTracker.Clear();

        Assert.Equal(RoomOutcome.Forbidden, (await choice.ChangeAsync(s.Room.Id, Member, false, default)).Outcome);
        Assert.Equal(RoomOutcome.NotFound, (await choice.ChangeAsync(s.Room.Id, 99, false, default)).Outcome);
        Assert.Equal(RoomResult.Ok, await choice.ChangeAsync(s.Room.Id, Manager, false, default));
        s.Db.ChangeTracker.Clear();
        var room = await s.Db.Rooms.SingleAsync(row => row.Id == s.Room.Id);
        Assert.Equal((false, (int?)Manager), (room.WantsGuide, room.SelfGuidedBy));
        Assert.NotNull(room.SelfGuidedAt);
        Assert.Equal([Member, Third], await s.Db.Notifications.Where(row => row.Kind == "nudge").Select(row => row.UserId).Order().ToListAsync());

        // Back to tours, and away again: possible until the options are saved.
        Assert.Equal(RoomResult.Ok, await choice.ChangeAsync(s.Room.Id, Manager, true, default));
        s.Db.ChangeTracker.Clear();
        Assert.Null((await s.Db.Rooms.SingleAsync(row => row.Id == s.Room.Id)).SelfGuidedAt);
        Assert.Equal(RoomResult.Ok, await choice.ChangeAsync(s.Room.Id, Manager, false, default));
        s.Db.ChangeTracker.Clear();
        var places = (await s.Recommendations.GenerateAsync(s.Room.Id, Manager, new(Generate: true))).Payload!;
        Assert.Equal(3, places.Items.Count);
        Assert.All(places.Items, item => Assert.Null(item.Tour));
        s.Db.ChangeTracker.Clear();
        Assert.Equal(RoomOutcome.Conflict, (await choice.ChangeAsync(s.Room.Id, Manager, true, default)).Outcome);
    }

    [Fact]
    public async Task AFittingTourKeepsTheGuideRequirement()
    {
        using var s = await GuidedAsync();
        await TourAsync(s, await GuideAsync(s), "Walk");
        await s.SubmitAsync(Manager, Member, Third);
        var result = await new GuideChoiceService(s.Db, new CandidateService(s.Db)).ChangeAsync(s.Room.Id, Manager, false, default);
        Assert.Contains("A guided tour fits", result.Message);
    }

    [Fact]
    public async Task ATourChecksWhatTheGuideTypes()
    {
        using var s = new PlanningScenario();
        var guide = await GuideAsync(s);
        var other = await GuideAsync(s, "Other");
        var tours = new TourService(s.Db);
        async Task Refused(Action<TourInput> change)
        {
            var input = Form();
            change(input);
            Assert.Equal(RoomOutcome.Invalid, (await tours.SaveAsync(guide, null, input, null, _ => { }, default)).Outcome);
            s.Db.ChangeTracker.Clear();
        }
        await Refused(input => input.Stops = []);
        await Refused(input => input.Stops = [1, 1]);
        await Refused(input => input.Stops = [999]);
        await Refused(input => input.Hours = null);
        await Refused(input => (input.GroupPrice, input.PersonPrice) = (0, null));
        await Refused(input => (input.MinGroup, input.MaxGroup) = (5, 4));
        await Refused(input => input.Traits = ["Made up"]);
        await Refused(input => input.Traits = ["Easy walk", "Hard walk"]);
        await Refused(input => input.Traits = [WishCatalogue.StepFree, WishCatalogue.Stairs]);

        var id = await TourAsync(s, guide, "Walk", input => (input.Stops, input.Notes) = ([1, 2], ["Tea", null]));
        Assert.Equal(RoomOutcome.NotFound, (await tours.SaveAsync(other, id, Form(), null, _ => { }, default)).Outcome);
        Assert.Null(await tours.EditorAsync(other, id, null, null, default));
        Assert.Equal(RoomOutcome.NotFound, (await tours.PauseAsync(other, id, true, default)).Outcome);

        var swapped = Form();
        (swapped.Stops, swapped.Notes) = ([2, 1], ["First", "Second"]);
        Assert.Equal(RoomResult.Ok, await tours.SaveAsync(guide, id, swapped, null, _ => { }, default));
        await s.Db.SaveChangesAsync();
        s.Db.ChangeTracker.Clear();
        Assert.Equal([(2, "First"), (1, "Second")], (await TourFacts.FindAsync(s.Db, id, default))!.Places.Select(place => (place.Id, place.Note!)));
    }

    [Fact]
    public async Task ATourAGroupAskedForKeepsItsRoute()
    {
        using var s = new PlanningScenario();
        var guide = await GuideAsync(s);
        var id = await TourAsync(s, guide, "Walk", input => (input.Stops, input.Notes) = ([1, 2], ["Tea", null]));
        s.Db.PartnerRequests.Add(new PartnerRequest { PartnerId = guide.Id, RoomId = s.Room.Id, TourId = id, RequestedBy = Manager, RequestedDate = Day, RequestedTime = At(10), GroupSize = 3, Status = RequestStatus.New });
        await s.Db.SaveChangesAsync();
        var tours = new TourService(s.Db);
        Assert.Equal(RoomOutcome.Conflict, (await tours.SaveAsync(guide, id, Form(), null, _ => { }, default)).Outcome);
        Assert.Equal(RoomOutcome.Conflict, (await new ListingService(s.Db).RemoveAsync(guide, id, "tour", default)).Outcome);

        // What the locked form sends: no places and no length. The name and the notes can still change.
        var locked = Form("New name");
        (locked.Stops, locked.Hours, locked.Notes, locked.FixedDates) = (null, null, ["Coffee", "View"], true);
        Assert.Equal(RoomResult.Ok, await tours.SaveAsync(guide, id, locked, null, _ => { }, default));
        await s.Db.SaveChangesAsync();
        s.Db.ChangeTracker.Clear();
        var saved = (await TourFacts.FindAsync(s.Db, id, default))!;
        Assert.Equal(("New name", 240, false, "Coffee"), (saved.Name, saved.Minutes, saved.FixedDates, saved.Places[0].Note));
    }

    [Fact]
    public async Task DatesNeverOverlapAndACancelledOneTellsTheGroup()
    {
        var soon = PartnerVisibility.AmmanToday().AddDays(20);
        using var s = new PlanningScenario();
        var guide = await GuideAsync(s);
        var id = await TourAsync(s, guide, "Shared walk", input => input.FixedDates = true);
        var tours = new TourService(s.Db);
        Assert.Equal(RoomResult.Ok, await tours.AddDatesAsync(guide, new(id, soon, At(9), 10, 2, 2), default));
        await s.Db.SaveChangesAsync();
        Assert.Equal([(soon, (short)2), (soon.AddDays(7), (short)0)], (await s.Db.TourDepartures.OrderBy(row => row.StartsOn).ToListAsync()).Select(row => (row.StartsOn, row.OtherSeats)));
        Assert.Equal(RoomOutcome.Conflict, (await tours.AddDatesAsync(guide, new(id, soon, At(12), 10), default)).Outcome);
        Assert.Equal(RoomResult.Ok, await tours.AddDatesAsync(guide, new(id, soon, At(13), 10), default));
        Assert.Equal(RoomOutcome.Invalid, (await tours.AddDatesAsync(guide, new(id, new DateOnly(2020, 1, 1), At(13), 10), default)).Outcome);
        await s.Db.SaveChangesAsync();

        var date = await s.Db.TourDepartures.OrderBy(row => row.StartsOn).ThenBy(row => row.StartTime).FirstAsync();
        s.Db.Recommendations.Add(new Recommendation { RoomId = s.Room.Id, Rank = 1, PartnerId = guide.Id, TourId = id, DepartureId = date.Id, Title = "Shared walk", IsFinal = true, PlannedDate = soon, PlannedTime = At(9), LockedBy = Manager, LockedAt = DateTime.UtcNow });
        s.Db.PartnerRequests.Add(new PartnerRequest { PartnerId = guide.Id, RoomId = s.Room.Id, TourId = id, DepartureId = date.Id, RequestedBy = Manager, RequestedDate = soon, RequestedTime = At(9), GroupSize = 6, Status = RequestStatus.Confirmed });
        await s.Db.Rooms.ExecuteUpdateAsync(set => set.SetProperty(row => row.Stage, "final"));
        await s.Db.SaveChangesAsync();

        Assert.Contains("at least 8", (await tours.ChangeSeatsAsync(guide, date.Id, 7, 2, default)).Message);
        Assert.Equal(RoomResult.Ok, await tours.ChangeSeatsAsync(guide, date.Id, 9, 3, default));
        Assert.Equal(1, (await tours.CancelDialogAsync(guide, date.Id, default))!.Groups);
        Assert.Equal(RoomOutcome.Invalid, (await tours.CancelAsync(guide, date.Id, " ", default)).Outcome);
        Assert.Equal(RoomResult.Ok, await tours.CancelAsync(guide, date.Id, "The road is closed.", default));
        await s.Db.SaveChangesAsync();
        s.Db.ChangeTracker.Clear();
        Assert.Equal(RequestStatus.Cancelled, (await s.Db.PartnerRequests.SingleAsync()).Status);
        Assert.Equal(3, await s.Db.Notifications.CountAsync(row => row.Title == "Tour cancelled"));

        // The plan stays readable, says what happened and can be planned again.
        var cancelled = await ActivatorReplan(s).CancelledPlanAsync(s.Room.Id, Manager, default);
        Assert.Equal(("This tour date was cancelled", "The road is closed."), (cancelled!.Title, cancelled.Reason));
        // A date nobody used simply disappears.
        var unused = await s.Db.TourDepartures.Where(row => row.Status == "open").OrderBy(row => row.StartsOn).FirstAsync();
        Assert.Equal(RoomResult.Ok, await tours.CancelAsync(guide, unused.Id, null, default));
        await s.Db.SaveChangesAsync();
        Assert.False(await s.Db.TourDepartures.AnyAsync(row => row.Id == unused.Id));
    }

    // ---------- helpers ----------

    private static ReplanService ActivatorReplan(PlanningScenario s) =>
        Microsoft.Extensions.DependencyInjection.ActivatorUtilities.CreateInstance<ReplanService>(s.Page<Controllers.RoomsController>(Manager).HttpContext.RequestServices);

    private static async Task<PlanningScenario> GuidedAsync()
    {
        var s = new PlanningScenario();
        await s.Db.Rooms.ExecuteUpdateAsync(set => set.SetProperty(row => row.WantsGuide, true));
        s.Db.ChangeTracker.Clear();
        return s;
    }

    private static TourInput Form(string name = "Walk") => new() { Name = name, Summary = "A good day.", Stops = [1], Hours = 4, GroupPrice = 30, MaxGroup = 10 };

    private static async Task<int> TourAsync(PlanningScenario s, Partner guide, string name, Action<TourInput>? change = null, string status = "active")
    {
        var input = Form(name);
        change?.Invoke(input);
        Assert.Equal(RoomResult.Ok, await new TourService(s.Db).SaveAsync(guide, null, input, null, _ => { }, default));
        await s.Db.SaveChangesAsync();
        var tour = await s.Db.TourPackages.SingleAsync(row => row.Name == name);
        tour.Status = status;
        await s.Db.SaveChangesAsync();
        return tour.ListingId;
    }

    private static async Task<Partner> GuideAsync(PlanningScenario s, string name = "Omar")
    {
        var today = PartnerVisibility.AmmanToday();
        var partner = new Partner
        {
            OwnerId = Member, PartnerType = "guide", IsPublished = true, Name = name, Status = "active", City = new City { Name = "Amman", Region = "central" }, AcceptGroups = true, TourNoticeHours = 24, ToursPerDay = 2,
            Application = new PartnerApplication { UserId = Member, Status = "approved", PartnerType = "guide" }
        };
        s.Db.Partners.Add(partner);
        s.Db.PartnerSubscriptions.Add(new PartnerSubscription { Partner = partner, PlanCode = "trial", Status = "active", StartsOn = today.AddDays(-1), EndsOn = today.AddDays(9) });
        await s.Db.SaveChangesAsync();
        return partner;
    }
}
