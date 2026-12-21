using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Partners;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>Q8: drafts use existing tags only, never save, and fall back to an empty form.</summary>
public class ListingDraftTests
{
    private static readonly string[] Allowed = ["Grill", "Levantine", "Vegan", "Outdoor"];

    [Fact]
    public void UnknownTagsAreDroppedNotCreated()
    {
        var draft = ListingDraftWriter.Accept("""
            {"tagline":"Grill nights on the terrace","description":"A family grill with room for big groups.",
             "tags":["grill","Rooftop bar","Vegan","Vegan","Best in Jordan"]}
            """, Allowed)!;
        Assert.Equal(["Grill", "Vegan"], draft.Tags);
        Assert.Equal("ai", draft.Source);
    }

    [Theory]
    [InlineData("""{"tagline":"","description":"Nice place.","tags":[]}""")]
    [InlineData("""{"tagline":"Call +962 7 9999 1234","description":"Nice place.","tags":[]}""")]
    [InlineData("""{"tagline":"Great grill","description":"Book at https://example.test now.","tags":[]}""")]
    [InlineData("""["not an object"]""")]
    public void UnsafeOrBrokenDraftsAreRejected(string reply) => Assert.Null(ListingDraftWriter.Accept(reply, Allowed));

    [Fact]
    public void DemoMatchesOnlyTagsThePartnerWrote() =>
        Assert.Equal(["Grill", "Vegan"], ListingDraftWriter.MatchTags("family grill, vegan options, rooftop", Allowed));

    [Fact]
    public async Task OwnerOnly_AiOffGivesAnEmptyForm_DemoGivesTagsOnly()
    {
        using var s = new PlanningScenario();
        var partner = new Partner
        {
            OwnerId = Member, PartnerType = "restaurant", Name = "Sufra", Status = "active", City = new City { Name = "Amman" },
            Application = new PartnerApplication { Status = "approved" }
        };
        if (!await s.Db.Tags.AnyAsync(t => t.Name == "Levantine"))
            s.Db.Tags.Add(new Tag { Kind = "cuisine", Name = "Levantine", IsSystem = true });
        s.Db.Tags.Add(new Tag { Kind = "cuisine", Name = "Partner made", IsSystem = false });
        s.Db.Partners.Add(partner);
        await s.Db.SaveChangesAsync();
        var before = await s.Db.Tags.CountAsync();

        var off = Writer(s, new AiOptions());
        Assert.Null(await off.DraftAsync(partner.Id, Manager, new ListingDraftInput("grill"), default));
        var empty = await off.DraftAsync(partner.Id, Member, new ListingDraftInput("grill"), default);
        Assert.NotNull(empty);
        Assert.Equal(("", "", "none"), (empty.Tagline, empty.Description, empty.Source));
        Assert.Empty(empty.Tags);

        var demo = await Writer(s, new AiOptions { UseFake = true }).DraftAsync(partner.Id, Member, new ListingDraftInput("Levantine grill, partner made sauces"), default);
        Assert.Equal("demo", demo!.Source);
        Assert.Contains("Levantine", demo.Tags);
        Assert.Equal("", demo.Description);
        Assert.DoesNotContain("Partner made", demo.Tags);
        Assert.Equal(before, await s.Db.Tags.CountAsync());
    }

    private static ListingDraftWriter Writer(PlanningScenario s, AiOptions config) =>
        new(s.Db, new AiTextClient(new AiChatClient(new HttpClient()), Options.Create(config)), Options.Create(config),
            new AiQuota(new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions())));
}
