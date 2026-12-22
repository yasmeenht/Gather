using Microsoft.Extensions.Options;

namespace MasterpieceMVC.Services.Ai;

/// <summary>
/// One guarded AI question for the writing features (compromise wording, plan brief, listing draft).
/// C# builds the facts and checks every reply; a null answer means "use the template".
/// Main model, then backup, one attempt each, never throws for provider problems.
/// </summary>
public sealed class AiTextClient(AiChatClient chat, IOptions<AiOptions> options)
{
    /// <summary>True only when a real model may be called (enabled, not fake, key present).</summary>
    public bool Live
    {
        get
        {
            var config = options.Value;
            return config.Enabled && !config.UseFake && !string.IsNullOrWhiteSpace(config.Groq.ApiKey) &&
                config.Groq.AttemptModels().Length > 0;
        }
    }

    /// <param name="accept">Turns the raw reply into a checked value, or null to reject it.</param>
    public async Task<T?> AskAsync<T>(string system, string user, Func<string, T?> accept, CancellationToken token,
        AiFeature feature = AiFeature.Other)
        where T : class
    {
        if (!Live) return null;
        var config = options.Value;
        using var total = CancellationTokenSource.CreateLinkedTokenSource(token);
        total.CancelAfter(TimeSpan.FromSeconds(config.TotalSeconds));
        var models = config.Groq.AttemptModels();
        for (int i = 0; i < models.Length; i++)
        {
            if (total.IsCancellationRequested) break;
            using var attempt = CancellationTokenSource.CreateLinkedTokenSource(total.Token);
            attempt.CancelAfter(TimeSpan.FromSeconds(config.AttemptSeconds));
            AiOutcome failure;
            try
            {
                var reply = await chat.CompleteAsync(config.Groq, models[i], system, user, attempt.Token);
                attempt.Token.ThrowIfCancellationRequested();
                if (reply.Error is null && reply.Text is { } text && accept(text) is { } value)
                {
                    chat.Record(feature, i > 0, AiOutcome.Accepted);
                    return value;
                }
                failure = AiDiagnostics.Rejected(reply.Status);
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested) { failure = AiOutcome.Timeout; }
            catch (HttpRequestException) { failure = AiOutcome.Network; }
            catch (IOException) { failure = AiOutcome.Network; }
            catch (System.Text.Json.JsonException) { failure = AiOutcome.Invalid; }
            catch (InvalidOperationException) { failure = AiOutcome.Invalid; }
            chat.Record(feature, i > 0, failure);
        }
        token.ThrowIfCancellationRequested();
        return null;
    }
}
