using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Ai;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>Q3: facts from C#, names never sent to the AI, members of a done room only.</summary>
public class MemoryRecapTests
{
    private static readonly RecapFacts Facts = new(7, "Dinner club", "Sufra", new DateOnly(2030, 5, 10), ["Lina", "Omar", "Sara"], 4, ["golden hour"]);

    [Fact]
    public void TemplateUsesTheFacts() =>
        Assert.Equal("Sufra on May 10, 2030 with Lina, Omar and Sara. 4 photos kept in this album, including “golden hour”.",
            MemoryRecapWriter.Template(Facts).Story);

    [Fact]
    public void AiPlaceholdersAreFilledByUs()
    {
        var recap = MemoryRecapWriter.Accept("""{"story":"{names} met at {place} on {date}. {captions} says it all."}""", Facts)!;
        Assert.Equal("Lina, Omar and Sara met at Sufra on May 10, 2030. “golden hour” says it all.", recap.Story);
    }

    [Theory]
    [InlineData("""{"story":"Lina and Omar met at {place}."}""")]               // no {names}: it named people itself
    [InlineData("""{"story":"{names} met at {place} at 7 pm."}""")]             // invented number
    [InlineData("""{"story":"{names} at {place}. Book at https://x.test"}""")]
    [InlineData("""{"story":"{names} at {place} with {secret}."}""")]
    public void BadStoriesAreRejected(string reply) => Assert.Null(MemoryRecapWriter.Accept(reply, Facts));

    [Fact]
    public async Task OnlyJoinedMembersOfADoneRoom()
    {
        using var s = new PlanningScenario();
        var album = new Album { RoomId = s.Room.Id, Title = "Test" };
        s.Db.Albums.Add(album);
        await s.Db.SaveChangesAsync();
        var writer = new MemoryRecapWriter(s.Db,
            new AiTextClient(new AiChatClient(new HttpClient()), Options.Create(new AiOptions())), new MemoryCache(new MemoryCacheOptions()));
        Assert.Null(await writer.RecapAsync(album.Id, Manager));                 // not done yet

        var room = s.Db.Rooms.Single(r => r.Id == s.Room.Id);
        room.Stage = "done";
        room.CompletedAt = new DateTime(2030, 5, 10, 18, 0, 0, DateTimeKind.Utc);
        await s.Db.SaveChangesAsync();
        Assert.Equal("template", (await writer.RecapAsync(album.Id, Manager))!.Source);
        Assert.Null(await writer.RecapAsync(album.Id, 999));
    }
}
