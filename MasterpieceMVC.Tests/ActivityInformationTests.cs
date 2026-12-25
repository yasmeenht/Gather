using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;
using static MasterpieceMVC.Tests.PlanningScenario;
using static MasterpieceMVC.Tests.SessionTests;

namespace MasterpieceMVC.Tests;

/// <summary>What an activity says about itself, who may join it, and the bookings a partner writes down.</summary>
public class ActivityInformationTests
{
    [Fact]
    public void AnActivityReplacesOnlyTheGroupsOfWordsItSpeaksAbout()
    {
        var words = WishCatalogue.ActivityWords(["Chill", "Indoor", "Creative", "Step-free access"], ["Intense"], "Pottery · Workshops");
        Assert.DoesNotContain("Chill", words);
        Assert.Equal(["Creative", "Indoor", "Intense", "Pottery", "Step-free access", "Workshops"], words.Order());
        var facts = OptionFacts.StatedByActivity(words, 12);
        Assert.Equal("12 and over", facts.Single(fact => fact.Label == "Minimum age").Value);
        Assert.Null(OptionFacts.StatedByActivity(words, 0).Single(fact => fact.Label == "Minimum age").Value);
    }

    private static HubActivityInput Input(params string[] traits) => new("Pottery", "Workshops", "Make a cup.", 12, 90, 1, 8, null, "scheduled", ["Bring water"], traits);

    [Fact]
    public async Task TheDialogKeepsOnlyWordsOfTheList()
    {
        using var s = new PlanningScenario();
        var (partner, session, _) = await SessionsAsync(s);
        s.Db.Tags.AddRange(WishCatalogue.All("activity").Select(word => new Tag { Kind = word.Kind, Name = word.Name, IsSystem = true }));
        await s.Db.SaveChangesAsync();
        var service = new ListingService(s.Db);

        Assert.Equal(RoomResult.Ok, await service.ActivityAsync(partner, session.ActivityId, Input("Creative", "Chill", ""), default));
        await s.Db.SaveChangesAsync();
        Assert.Equal(["Bring water", "Chill", "Creative"], await s.Db.ListingTags.Select(row => row.Tag.Name).OrderBy(name => name).ToListAsync());

        Assert.Equal(RoomResult.Ok, await service.ActivityAsync(partner, session.ActivityId, Input("Creative", "Intense"), default));
        await s.Db.SaveChangesAsync();
        Assert.Equal(["Bring water", "Creative", "Intense"], await s.Db.ListingTags.Select(row => row.Tag.Name).OrderBy(name => name).ToListAsync());

        Assert.Equal(RoomOutcome.Invalid, (await service.ActivityAsync(partner, session.ActivityId, Input("Chill", "Intense"), default)).Outcome);
        Assert.Equal(RoomOutcome.Invalid, (await service.ActivityAsync(partner, session.ActivityId, Input("The best"), default)).Outcome);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData((byte)12, true)]
    [InlineData((byte)11, false)]
    public async Task AnActivityForOlderPeopleIsNotOfferedToAYoungerGroup(byte? youngest, bool offered)
    {
        using var s = new PlanningScenario();
        var (partner, _, _) = await SessionsAsync(s);
        await s.SubmitAsync(Manager, Member, Third);
        s.Db.Cities.Add(new City { Id = 1, Name = "Amman" });
        s.Db.PartnerSubscriptions.Add(new PartnerSubscription { PartnerId = partner.Id, Status = "active", StartsOn = Day.AddYears(-20), EndsOn = Day.AddYears(5) });
        await s.Db.SaveChangesAsync();
        await s.Db.Partners.ExecuteUpdateAsync(set => set.SetProperty(row => row.CityId, 1).SetProperty(row => row.AcceptGroups, true).SetProperty(row => row.Status, "active"));
        await s.Db.Activities.ExecuteUpdateAsync(set => set.SetProperty(row => row.MinAge, (byte)12).SetProperty(row => row.Status, "active")
            .SetProperty(row => row.Price, 10m).SetProperty(row => row.DurationMinutes, (short)60));
        await s.Db.Rooms.ExecuteUpdateAsync(set => set.SetProperty(row => row.GatherType, "activity").SetProperty(row => row.YoungestAge, youngest));
        var found = await new CandidateService(s.Db).FindAsync(s.Room.Id);
        Assert.Equal(offered ? 1 : 0, found!.Candidates.Count);
        if (!offered) Assert.Contains("youngest age (11)", found.EmptyReason);
    }

    [Fact]
    public async Task TheAgeIsFixedOnceTheTop3IsFound()
    {
        using var s = new PlanningScenario();
        await s.Db.Rooms.ExecuteUpdateAsync(set => set.SetProperty(row => row.GatherType, "activity"));
        Assert.Equal(RoomResult.Ok, await s.Membership.SetYoungestAgeAsync(s.Room.Id, Manager, 8));
        Assert.Equal(RoomOutcome.Forbidden, (await s.Membership.SetYoungestAgeAsync(s.Room.Id, Member, 8)).Outcome);
        var (partner, session, _) = await SessionsAsync(s);
        s.Db.Recommendations.Add(new Recommendation { RoomId = s.Room.Id, PartnerId = partner.Id, SessionId = session.Id, Rank = 1 });
        await s.Db.SaveChangesAsync();
        Assert.Equal(RoomOutcome.Conflict, (await s.Membership.SetYoungestAgeAsync(s.Room.Id, Manager, 4)).Outcome);
    }

    [Fact]
    public async Task BookingsByHandCanBeCorrectedAndCancelledButGroupsCannot()
    {
        using var s = new PlanningScenario();
        var (partner, session, _) = await SessionsAsync(s);
        var request = await RequestAsync(s, partner, session, RequestStatus.Confirmed);
        s.Db.SessionBookings.Add(new SessionBooking { SessionId = session.Id, RequestId = request.Id, Seats = 3 });
        session.SeatsBooked = 5;   // two seats without a name
        await s.Db.SaveChangesAsync();
        var service = new SessionService(s.Db);
        Assert.Equal(RoomResult.Ok, await service.BookAsync(partner, session.Id, new("Omar", 2), default));
        await s.Db.SaveChangesAsync();
        var dialog = (await service.BookingsAsync(partner, session.Id, default))!;
        Assert.Equal(((short)7, 2, true), (dialog.Booked, dialog.Unnamed, dialog.CanChange));
        var walkIn = dialog.Rows.Single(row => row.RequestId is null).Id;
        var group = dialog.Rows.Single(row => row.RequestId is not null).Id;

        Assert.Equal(RoomOutcome.Conflict, (await service.ChangeBookingAsync(partner, walkIn, new("Omar", 4), default)).Outcome);
        Assert.Equal(RoomResult.Ok, await service.ChangeBookingAsync(partner, walkIn, new("Omar K.", 3), default));
        Assert.Equal(8, session.SeatsBooked);
        Assert.Equal(RoomOutcome.Conflict, (await service.CancelBookingAsync(partner, group, default)).Outcome);
        Assert.Equal(RoomResult.Ok, await service.CancelBookingAsync(partner, walkIn, default));
        await s.Db.SaveChangesAsync();
        Assert.Equal(5, session.SeatsBooked);
        Assert.Equal(RoomOutcome.Conflict, (await service.CancelBookingAsync(partner, walkIn, default)).Outcome);

        Assert.Equal(RoomOutcome.Conflict, (await service.FreeUnnamedSeatsAsync(partner, session.Id, 3, default)).Outcome);
        Assert.Equal(RoomResult.Ok, await service.FreeUnnamedSeatsAsync(partner, session.Id, 2, default));
        Assert.Equal(3, session.SeatsBooked);
        Assert.Equal(RoomOutcome.NotFound, (await service.CancelBookingAsync(new Partner { Id = 999, PartnerType = "activity" }, walkIn, default)).Outcome);
        Assert.Null(await service.BookingsAsync(new Partner { Id = 999, PartnerType = "activity" }, session.Id, default));
    }
}
