using System.Net;
using System.Text.Json;
using MasterpieceMVC.Services.Ai;
using Microsoft.Extensions.Options;

namespace MasterpieceMVC.Tests;

public class WishReaderTests
{
    [Fact]
    public async Task InvalidMainLabelsUseTheBackupWithoutSendingAccountData()
    {
        var handler = new WishHandler();
        using var http = new HttpClient(handler);
        var options = Options.Create(new AiOptions
        {
            Enabled = true,
            Groq = new GroqOptions { Endpoint = "https://groq.example.test/v1", Models = ["main", "backup"], ApiKey = "test-key" }
        });
        var result = await new WishReader(new AiChatClient(http), options)
            .ReadAsync("Only outdoors, contact me at private@example.test", default);

        Assert.NotNull(result);
        Assert.Equal("high", result["setting"]);
        Assert.Equal(new[] { "main", "backup" }, handler.Models);
        Assert.DoesNotContain("private@example.test", handler.UserMessage);
        Assert.Contains("<untrusted_wish>", handler.UserMessage);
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
            var reply = Models.Count == 1 ? """{"noise":"high"}""" : """{"setting":"high"}""";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { choices = new[] { new { message = new { content = reply } } } }))
            };
        }
    }
}
