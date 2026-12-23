using Microsoft.Extensions.Caching.Memory;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MasterpieceMVC.Services.Ai;

/// <summary>
/// One chat call to Groq's OpenAI-style API. Returns the reply text, or a short error.
/// Never logs the key or the prompt (its HTTP loggers are removed in Program.cs).
/// </summary>
public sealed class AiChatClient(HttpClient http, IMemoryCache? cache = null)
{
    internal void Record(AiFeature feature, bool backup, AiOutcome outcome) =>
        AiDiagnostics.Record(cache, feature, backup, outcome);

    internal async Task<(string? Text, string? Error, int? Status)> CompleteAsync(
        GroqOptions groq, string model, string system, string user, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(groq.Endpoint, UriKind.Absolute, out var endpoint) ||
            endpoint.Scheme != Uri.UriSchemeHttps || string.IsNullOrWhiteSpace(model))
            return (null, "invalid endpoint or model setting", null);

        var uri = new Uri(endpoint.AbsoluteUri.TrimEnd('/') + "/chat/completions");
        using var request = new HttpRequestMessage(HttpMethod.Post, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", groq.ApiKey);
        request.Content = JsonContent.Create(new ChatRequest(model,
            [new("system", system), new("user", user)], 0.2, groq.JsonMode ? new("json_object") : null));

        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        int status = (int)response.StatusCode;
        if (!response.IsSuccessStatusCode)
            return (null, $"HTTP {status}", status);

        try
        {
            var reply = await response.Content.ReadFromJsonAsync<ChatResponse>(cancellationToken);
            var content = StripFence(reply?.Choices?.FirstOrDefault()?.Message?.Content);
            return string.IsNullOrWhiteSpace(content) ? (null, "empty reply", status) : (content, null, status);
        }
        catch (JsonException)
        {
            return (null, "invalid chat response", status);
        }
    }

    private static string? StripFence(string? content)
    {
        var text = content?.Trim();
        if (text is null || !text.StartsWith("```json", StringComparison.Ordinal) ||
            !text.EndsWith("```", StringComparison.Ordinal))
            return text;

        var newline = text.IndexOf('\n');
        return newline < 0 ? text : text[(newline + 1)..^3].Trim();
    }

    private sealed record ChatRequest(string Model, ChatMessage[] Messages, double Temperature,
        [property: JsonPropertyName("response_format"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        ResponseFormat? Format);
    private sealed record ChatMessage(string Role, string Content);
    private sealed record ResponseFormat(string Type);
    private sealed record ChatResponse(ChatChoice?[]? Choices);
    private sealed record ChatChoice(ChatMessage? Message);
}
