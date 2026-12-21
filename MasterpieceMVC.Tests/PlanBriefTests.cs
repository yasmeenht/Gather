using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>C10: numbers in the brief and the calendar always come from C#.</summary>
public class PlanBriefTests
{
    private static readonly PlanFacts Facts = new(21, "Friday, dinner; all", "Sufra", "Rainbow St", new DateOnly(2030, 5, 10),
        new TimeOnly(19, 30), 120, 12.5m, [("Vegan", 2)], "https://maps.example.test/?q=Sufra",
        "https://gather.example.test/pages/final/final.html?room=21");

    [Fact]
    public void ShareChecksTheWholeMessageForPrivateContent()
    {
        var reply = System.Text.Json.JsonSerializer.Serialize(new
        {
            lines = new[] { "At {place}", "On {date}", "See you there" },
            share = "{place} on {date} " + new string('a', 150) + " contact owner@example.test"
        });
        Assert.Null(PlanBriefService.Accept(reply, Facts));
    }

    [Theory]
    [InlineData("\r")]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void CalendarKeepsLineBreaksInsideTheField(string separator)
    {
        var facts = Facts with { RoomName = "Dinner" + separator + "Second line" };
        var calendar = PlanBriefService.Calendar(facts, DateTime.UtcNow);
        Assert.Contains(@"SUMMARY:Dinner\nSecond line: Sufra", calendar);
        Assert.DoesNotContain('\r', calendar.Replace("\r\n", ""));
    }

    [Fact]
    public void AiReplyIsFilledWithOurFacts()
    {
        var brief = PlanBriefService.Accept("""
            {"lines":["Dinner at {place}","{date} at {time}","About {price} each"],
             "share":"We're going to {place} on {date}! Map: {map}"}
            """, Facts)!;
        Assert.Equal("ai", brief.Source);
        Assert.Equal(["Dinner at Sufra", "Friday, May 10 at 7:30 PM", "About 12.5 JD each"], brief.Lines);
        Assert.StartsWith("We're going to Sufra on Friday, May 10! Map: https://maps.example.test/?q=Sufra", brief.Share);
        Assert.EndsWith("Details: " + Facts.PlanLink, brief.Share);
    }

    [Theory]
    [InlineData("""{"lines":["At {place}","On {date}","Only 5 JD each"],"share":"{place} on {date}"}""")]     // invented number
    [InlineData("""{"lines":["At {place}","On {date}","Bring {cash}"],"share":"{place} on {date}"}""")]       // unknown placeholder
    [InlineData("""{"lines":["At {place}","On {date}"],"share":"{place} on {date}"}""")]                      // too few lines
    [InlineData("""{"lines":["At {place}","On {date}","See you"],"share":"See you there"}""")]                // share without facts
    [InlineData("""{"lines":["At {place}","On {date}","Email lina@example.test"],"share":"{place} on {date}"}""")]
    [InlineData("""{"lines":["At {place}","On {date}","Book: https://x.test"],"share":"{place} on {date}"}""")]
    public void BadRepliesAreRejected(string reply) => Assert.Null(PlanBriefService.Accept(reply, Facts));

    [Fact]
    public void PriceIsNotAvailableWhenThePlaceHasNone()
    {
        var free = Facts with { PricePerPerson = null };
        Assert.Null(PlanBriefService.Accept("""{"lines":["{place}","{date}","{price}"],"share":"{place} {date}"}""", free));
        var template = PlanBriefService.Template(free);
        Assert.DoesNotContain(template.Lines, line => line.Contains("JD"));
        Assert.Equal("template", template.Source);
    }

    [Fact]
    public void TemplateListsDietCountsWithoutNames()
    {
        var brief = PlanBriefService.Template(Facts);
        Assert.Contains("Diet notes: Vegan (2 people)", brief.Lines);
        Assert.Contains("About 12.5 JD per person", brief.Lines);
        Assert.True(brief.Share.Length <= 600);
    }

    [Fact]
    public void CalendarUsesAmmanLocalTimeAndEscapesText()
    {
        var ics = PlanBriefService.Calendar(Facts, new DateTime(2030, 5, 1, 8, 0, 0, DateTimeKind.Utc));
        Assert.StartsWith("BEGIN:VCALENDAR\r\nVERSION:2.0\r\n", ics);
        Assert.Contains("DTSTART;TZID=Asia/Amman:20300510T193000\r\n", ics);
        Assert.Contains("DTEND;TZID=Asia/Amman:20300510T213000\r\n", ics);
        Assert.Contains("SUMMARY:Friday\\, dinner\\; all: Sufra\r\n", ics);
        Assert.Contains("DTSTAMP:20300501T080000Z", ics);
        Assert.EndsWith("END:VCALENDAR\r\n", ics);
        Assert.All(ics.Split("\r\n"), line => Assert.True(System.Text.Encoding.UTF8.GetByteCount(line) <= 75));
        var allDay = PlanBriefService.Calendar(Facts with { Time = null }, DateTime.UtcNow);
        Assert.Contains("DTSTART;VALUE=DATE:20300510\r\n", allDay);
    }

    [Fact]
    public async Task OnlyJoinedMembersOfALockedRoomGetFacts()
    {
        using var s = new PlanningScenario(pending: true);
        await s.SubmitAsync(Manager, Member);
        await s.As(Manager).ContinueWithoutPending(s.Room.Id, default);
        await s.Recommendations.GenerateAsync(s.Room.Id, Manager, new GenerateRecommendationsRequest(Generate: true));
        var service = Service(s);
        Assert.Null(await service.FactsAsync(s.Room.Id, Manager));            // not locked yet

        var plan = await s.Db.Recommendations.OrderBy(r => r.Rank).FirstAsync(r => r.RoomId == s.Room.Id);
        plan.IsFinal = true;
        plan.PlannedDate = Day;
        plan.PlannedTime = new TimeOnly(18, 0);
        var room = await s.Db.Rooms.FirstAsync(r => r.Id == s.Room.Id);
        room.Stage = "final";
        await s.Db.SaveChangesAsync();
        s.Db.ChangeTracker.Clear();

        var facts = await service.FactsAsync(s.Room.Id, Member);
        Assert.NotNull(facts);
        Assert.Equal(Day, facts!.Date);
        Assert.Null(await service.FactsAsync(s.Room.Id, Third));             // invitation revoked: not a member
        var brief = await service.BriefAsync(s.Room.Id, Manager);
        Assert.Equal("template", brief!.Source);                            // AI off in tests: no call
    }

    private static PlanBriefService Service(PlanningScenario s) => new(s.Db, s.Rooms,
        new AiTextClient(new AiChatClient(new HttpClient()), Options.Create(new AiOptions { Enabled = false })),
        Links, new MemoryCache(new MemoryCacheOptions()));
}
