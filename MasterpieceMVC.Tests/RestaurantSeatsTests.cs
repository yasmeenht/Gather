using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>The seat and offer rules without a database, and the forms of the restaurant.</summary>
public class RestaurantSeatsTests
{
    private const byte Friday = 32;     // Day is a Friday
    private static TimeOnly At(int hour, int minute = 0) => new(hour, minute);
    private static SeatedGroup Group(int hour, int people, int minutes = 120, int minute = 0) =>
        new(Day.ToDateTime(At(hour, minute)), Day.ToDateTime(At(hour, minute)).AddMinutes(minutes), people);

    [Fact]
    public void GroupsThatFollowEachOtherDoNotCountTogether()
    {
        // 17 to 19 and 19 to 21 share the same ten seats, so a visit from 18 to 20 finds ten taken, never twenty.
        var plan = new SeatPlan(16, 120, [], [Group(17, 10), Group(19, 10)]);
        Assert.Equal(6, plan.FreeDuring(Day, At(18)));
        Assert.Equal(16, plan.FreeDuring(Day, At(21)));
        Assert.Equal(16, plan.FreeDuring(Day, At(15)));
        // Two groups that really sit at the same time do count together, even when only the last minutes overlap.
        Assert.Equal(-4, new SeatPlan(16, 120, [], [Group(17, 10), Group(18, 10, minute: 59)]).FreeDuring(Day, At(17)));
    }

    [Fact]
    public void AVisitAfterMidnightStillMeetsTheEveningBefore()
    {
        var plan = new SeatPlan(10, 120, [], [Group(23, 8)]);
        Assert.Equal(2, plan.FreeDuring(Day.AddDays(1), At(0, 30)));
        Assert.Equal(10, plan.FreeDuring(Day.AddDays(1), At(1)));
        Assert.Equal(2, plan.FreeDuring(Day, At(22)));
    }

    [Fact]
    public void SpecialTimesCountForTheWholeVisit()
    {
        var plan = new SeatPlan(30, 120, [new(Friday, At(20), At(2), 4)], []);
        Assert.Equal(30, plan.FreeDuring(Day, At(18)));
        Assert.Equal(4, plan.FreeDuring(Day, At(18, 30)));
        Assert.Equal(4, plan.FreeDuring(Day.AddDays(1), At(1)));     // still Friday's evening
        Assert.Equal(30, plan.FreeDuring(Day.AddDays(1), At(20)));   // Saturday is normal
        Assert.Null(new SeatPlan(null, 120, [], [Group(18, 50)]).FreeDuring(Day, At(18)));
    }

    [Theory]
    [InlineData(127, "Every day")]
    [InlineData(31, "Sun to Thu")]
    [InlineData(96, "Fri and Sat")]
    [InlineData(42, "Mon, Wed, Fri")]
    [InlineData(32, "Fri")]
    public void DaysReadAsWords(byte days, string text) => Assert.Equal(text, Weekdays.Text(days));

    [Fact]
    public void SpecialTimesMayNotOverlapEvenAcrossTheWeek()
    {
        SeatWindow late = new(64, At(22), At(3), 0);                // Saturday night, into Sunday
        Assert.NotNull(PartnerSeats.WindowProblem(new(1, At(2), At(4), 5), [late], 50));
        Assert.Null(PartnerSeats.WindowProblem(new(1, At(3), At(4), 5), [late], 50));
        Assert.Null(PartnerSeats.WindowProblem(new(2, At(2), At(4), 5), [late], 50));
        Assert.NotNull(PartnerSeats.WindowProblem(new(2, At(2), At(2), 5), [], 50));
        Assert.NotNull(PartnerSeats.WindowProblem(new(2, At(2), At(4), 51), [], 50));
    }

    [Fact]
    public void OnlyTheBestOfferCountsAndTheFeeStays()
    {
        BillOffer Offer(int id, byte percent, short? min = null, byte days = Weekdays.All, TimeOnly? from = null, TimeOnly? to = null) =>
            new(id, 1, "Offer " + id, percent, Day, Day, min, days, from, to);
        var price = RestaurantPrice.At(20, 2, [Offer(1, 10), Offer(2, 25), Offer(3, 50, min: 8), Offer(4, 60, days: 1), Offer(5, 70, from: At(12), to: At(15))], Day, At(18), 6);
        Assert.Equal((17m, 22m, 2), (price.PerPerson, price.Regular, price.Offer!.Id));
        Assert.Equal(5, RestaurantPrice.At(20, 2, [Offer(5, 70, from: At(12), to: At(15))], Day, At(12), 6).Offer!.Id);
        Assert.Null(RestaurantPrice.At(20, 2, [Offer(5, 70, from: At(12), to: At(15))], Day, At(15), 6).Offer);
        Assert.Null(RestaurantPrice.At(20, 2, [Offer(1, 10)], Day.AddDays(1), At(18), 6).Offer);
        Assert.Equal("Groups of 6 or more · Sun to Thu · arriving 12:00 to 15:00", OfferTerms.Text(6, 31, At(12), At(15)));
        Assert.Equal("Every group, every day", OfferTerms.Text(null, Weekdays.All, null, null));
    }

    [Fact]
    public async Task TheRestaurantSetsItsSeatsAndNobodyElseCan()
    {
        using var s = new PlanningScenario();
        var partner = await PartnerAsync(s, "restaurant");
        var activity = await PartnerAsync(s, "activity");
        var service = new PartnerSeatService(s.Db);

        Assert.Equal(RoomOutcome.Invalid, PartnerSeatService.Save(partner, new(41, 120)).Outcome);
        Assert.Equal(RoomResult.Ok, PartnerSeatService.Save(partner, new(20, 90)));
        Assert.Equal(RoomResult.NotFound, PartnerSeatService.Save(activity, new(20, 90)));
        Assert.Equal(RoomOutcome.Invalid, (await service.AddWindowAsync(partner, new([], At(18), At(20), 5), default)).Outcome);
        Assert.Equal(RoomOutcome.Invalid, (await service.AddWindowAsync(partner, new([9], At(18), At(20), 5), default)).Outcome);
        Assert.Equal(RoomResult.Ok, await service.AddWindowAsync(partner, new([5, 6], At(18), At(20), 5), default));
        await s.Db.SaveChangesAsync();
        Assert.Equal(RoomOutcome.Invalid, (await service.AddWindowAsync(partner, new([6], At(19), At(21), 5), default)).Outcome);

        var page = (await service.PageAsync(partner, default))!;
        var window = Assert.Single(page.Windows);
        Assert.Equal((96, 5), (window.Window.Days, window.Window.Seats));
        Assert.Equal((20, 90, 7), (page.GatherSeats, page.VisitMinutes, page.Week.Count));
        Assert.Null(await service.PageAsync(activity, default));
        Assert.Equal(RoomResult.NotFound, await service.RemoveWindowAsync(activity, window.Id, default));
        Assert.Equal(RoomResult.Ok, await service.RemoveWindowAsync(partner, window.Id, default));

        // Fewer seats in total than given to Gather: the smaller number counts.
        partner.TotalSeats = 12;
        await s.Db.SaveChangesAsync();
        Assert.Equal(12, (await SeatPlan.LoadAsync(s.Db, partner.Id, Day, default)).Seats);
    }

    [Fact]
    public async Task AnOfferCountsAfterItsConditionsWereSaved()
    {
        using var s = new PlanningScenario();
        var partner = await PartnerAsync(s, "restaurant");
        partner.MaxGroup = 20;
        var old = new Listing { PartnerId = partner.Id, Kind = "offer", GroupOffer = new GroupOffer
            { PartnerId = partner.Id, Title = "Old", Description = "Only for 10 people", PercentOff = 30, StartsOn = Day, EndsOn = Day } };
        s.Db.Listings.Add(old);
        await s.Db.SaveChangesAsync();
        Assert.False(await s.Db.GroupOffers.AnyAsync(RestaurantPrice.Counts));

        var listings = new ListingService(s.Db);
        HubOfferInput Form(int[]? days, TimeOnly? from = null, TimeOnly? to = null, short? min = 10) => new("Old", null, 30, null, Day, Day, min, days, from, to);
        Assert.Equal(RoomOutcome.Invalid, (await listings.OfferAsync(partner, old.Id, Form(null), default)).Outcome);
        Assert.Equal(RoomOutcome.Invalid, (await listings.OfferAsync(partner, old.Id, Form([5], At(12)), default)).Outcome);
        Assert.Equal(RoomOutcome.Invalid, (await listings.OfferAsync(partner, old.Id, Form([5], min: 21), default)).Outcome);
        Assert.Equal(RoomResult.Ok, await listings.OfferAsync(partner, old.Id, Form([5], At(12), At(15)), default));
        await s.Db.SaveChangesAsync();
        var terms = await s.Db.GroupOffers.Where(RestaurantPrice.Counts).Select(RestaurantPrice.Terms).SingleAsync();
        Assert.True(terms.AppliesTo(Day, At(12), 10));
        Assert.False(terms.AppliesTo(Day, At(12), 9));
    }

    private static async Task<Partner> PartnerAsync(PlanningScenario s, string type)
    {
        var partner = new Partner
        {
            OwnerId = Member, PartnerType = type, IsPublished = true, Name = "Sufra", TotalSeats = 40,
            Application = new PartnerApplication { UserId = Member, Status = "approved", PartnerType = type }
        };
        s.Db.Partners.Add(partner);
        await s.Db.SaveChangesAsync();
        return partner;
    }
}
