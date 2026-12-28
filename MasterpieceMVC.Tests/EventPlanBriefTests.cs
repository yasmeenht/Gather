using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

public class EventPlanBriefTests
{
    [Fact]
    public void EventShareNeverNamesAPriceAndKeepsACompleteLink()
    {
        var facts = new PlanFacts(100, "Event", "Venue", null, Day, null, null, null,
            "https://example.test/" + new string('x', 800), "https://example.test/plan", IsEvent: true);
        var template = PlanBriefService.Template(facts);
        Assert.DoesNotContain("JD", template.Share + string.Join(" ", template.Lines));
        Assert.DoesNotContain("rice", template.Share);
        Assert.EndsWith(facts.PlanLink, template.Share);
        Assert.DoesNotContain("Map:", template.Share);
        Assert.Null(PlanBriefService.Accept("""{"share":"{place} on {date} {map}"}""", facts));
        var ai = PlanBriefService.Accept("""{"share":"{place} on {date}"}""", facts);
        Assert.EndsWith(facts.PlanLink, ai!.Share);
        Assert.Contains("DTEND;VALUE=DATE:20300511", PlanBriefService.Calendar(facts, DateTime.UtcNow));
    }

    [Fact]
    public async Task OnlyOneVersionedAcceptedEventOfferSuppliesTheBrief()
    {
        using var s = new PlanningScenario(pending: true);
        await s.Db.Rooms.ExecuteUpdateAsync(u => u.SetProperty(r => r.Stage, "final").SetProperty(r => r.GatherType, "other"));
        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var http = new HttpClient();
        var service = new PlanBriefService(s.Db, s.Rooms, new AiTextClient(new AiChatClient(http),
            Options.Create(new AiOptions())), Links, cache);
        PartnerRequest Offer(int owner) => new()
        {
            RoomId = s.Room.Id, RequestedBy = Manager, RequestedDate = Day, OfferDate = Day, OfferTotal = 300,
            Intent = "reservation", Status = "confirmed", GroupSize = 3,
            Partner = new Partner { OwnerId = owner, Name = "Organiser", Area = "First", PartnerType = "events",
                Application = new PartnerApplication { UserId = owner, PartnerType = "events", Status = "approved" } }
        };
        var row = Offer(await SecondPerson.AddUserAsync(s.Db));
        s.Db.Add(row);
        await s.Db.SaveChangesAsync();
        Assert.Null(await service.FactsAsync(s.Room.Id, Member));
        row.OfferVersion = 1;
        await s.Db.SaveChangesAsync();
        Assert.Null(await service.FactsAsync(s.Room.Id, Third));
        Assert.Null(await service.FactsAsync(s.Room.Id, 999));
        // The place is the place of the event, not the organiser's shop.
        await s.Db.Rooms.ExecuteUpdateAsync(u => u.SetProperty(r => r.Area, "First"));
        Assert.Contains("First", (await service.BriefAsync(s.Room.Id, Member))!.Share);
        await s.Db.Rooms.ExecuteUpdateAsync(u => u.SetProperty(r => r.Area, "Second"));
        Assert.Contains("Second", (await service.BriefAsync(s.Room.Id, Member))!.Share);
    }
}
