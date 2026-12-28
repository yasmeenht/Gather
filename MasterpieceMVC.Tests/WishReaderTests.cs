using System.Net;
using System.Text.Json;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Matching;
using Microsoft.Extensions.Options;

namespace MasterpieceMVC.Tests;

public class WishReaderTests
{
    private static string[] Names(IEnumerable<Trait> traits) => traits.Select(trait => trait.Name).ToArray();

    [Fact]
    public async Task InvalidMainAnswerUsesTheBackupWithoutSendingAccountData()
    {
        var handler = new WishHandler();
        using var http = new HttpClient(handler);
        var options = Options.Create(new AiOptions
        {
            Enabled = true,
            Groq = new GroqOptions { Endpoint = "https://groq.example.test/v1", Models = ["main", "backup"], ApiKey = "test-key" }
        });
        var result = await new WishReader(new AiChatClient(http), options)
            .ReadAsync("Only outdoors, contact me at private@example.test", "activity", default);

        Assert.Equal(["Outdoor"], Names(result!.Want));
        Assert.Equal(["main", "backup"], handler.Models);
        Assert.DoesNotContain("private@example.test", handler.UserMessage);
        Assert.Contains("<untrusted_wish>", handler.UserMessage);
    }

    [Fact]
    public void OnlyNamesOfTheCatalogueSurvive()
    {
        var reading = WishReader.Parse("""{"want":["outdoor","Competitive","Skydiving","History"],"avoid":["Intense","Rooftop"],"matters":["budget","dates"]}""",
            "activity", out _)!;
        Assert.Equal(["Outdoor", "Competitive"], Names(reading.Want));     // invented and from another kind of Gather: dropped
        Assert.Equal(["Intense"], Names(reading.Avoid));
        Assert.Equal(["budget"], reading.Matters);
    }

    [Fact]
    public void ANameOnBothSidesIsLeftToTheMember()
    {
        var reading = WishReader.Parse("""{"want":["Quiet","Outdoor"],"avoid":["Quiet"],"matters":[]}""", "restaurant", out _)!;
        Assert.Equal(["Outdoor"], Names(reading.Want));
        Assert.Empty(reading.Avoid);
    }

    [Theory]
    [InlineData("not json", true)]
    [InlineData("[]", false)]
    [InlineData("{}", false)]
    [InlineData("""{"want":"Outdoor"}""", false)]
    [InlineData("""{"want":[3]}""", false)]
    [InlineData("""{"want":[],"score":["100"]}""", false)]
    [InlineData("""{"want":[],"want":["Quiet"]}""", false)]
    public void AWrongShapeIsRefused(string reply, bool isMalformed)
    {
        Assert.Null(WishReader.Parse(reply, "restaurant", out var malformed));
        Assert.Equal(isMalformed, malformed);
    }

    [Fact]
    public void EveryKindOfGatherHasItsOwnListInTheInstructions()
    {
        Assert.Contains("Competitive", WishReader.Instructions("activity"));
        Assert.DoesNotContain("Competitive", WishReader.Instructions("restaurant"));
        Assert.Contains("Hard walk", WishReader.Instructions("tourism"));
        foreach (var type in new[] { "restaurant", "activity", "tourism" })
        {
            // One name means one thing, so the AI's answer is never ambiguous.
            Assert.Equal(WishCatalogue.All(type).Count(), WishCatalogue.All(type).Select(trait => trait.Name).Distinct().Count());
            Assert.DoesNotContain(WishCatalogue.All(type), trait => trait.Kind is "access" or "dietary");
        }
    }

    [Fact]
    public async Task AWishWithoutAnAttributeIsNamedOnlyInTheMembersOwnWords()
    {
        using var http = new HttpClient(new Fixed("""{"want":["Quiet"],"avoid":["Lively"],"matters":[],"unmatched":["no loud music","a DJ until late"]}"""));
        var options = Options.Create(new AiOptions { Enabled = true, Groq = new GroqOptions { Endpoint = "https://groq.example.test/v1", Models = ["one"], ApiKey = "test-key" } });
        var reading = await new WishReader(new AiChatClient(http), options).ReadAsync("somewhere quiet, no loud music", "restaurant", default);
        Assert.Equal(["no loud music"], reading!.Unmatched);      // the DJ is not in the text, so it is dropped
    }

    private sealed class Fixed(string reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { choices = new[] { new { message = new { content = reply } } } }))
            });
    }

    private sealed class WishHandler : HttpMessageHandler
    {
        public List<string> Models { get; } = [];
        public string? UserMessage { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            using var content = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            Models.Add(content.RootElement.GetProperty("model").GetString()!);
            UserMessage = content.RootElement.GetProperty("messages")[1].GetProperty("content").GetString();
            var reply = Models.Count == 1 ? """{"noise":"high"}""" : """{"want":["Outdoor"],"avoid":[],"matters":[]}""";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { choices = new[] { new { message = new { content = reply } } } }))
            };
        }
    }
}
