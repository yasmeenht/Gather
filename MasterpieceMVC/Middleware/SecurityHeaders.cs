using MasterpieceMVC.Services.Rooms;

namespace MasterpieceMVC.Middleware;

/// <summary>
/// Tells the browser what a Gather page may load. Text typed by a person can then never run as a script,
/// even if one page forgot to encode it. Inline styles stay allowed: many views set a colour or a width.
/// </summary>
internal static class SecurityHeaders
{
    public static void UseGatherHeaders(this WebApplication app)
    {
        var calls = app.Services.GetRequiredService<JitsiMeetings>().Origin;
        var (content, permissions) = (Content(calls, app.Environment.IsDevelopment()), Permissions(calls));
        app.Use((context, next) =>
        {
            // On starting, so the error pages get the headers too.
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.ContentSecurityPolicy = content;
                headers.XContentTypeOptions = "nosniff";
                headers["Permissions-Policy"] = permissions;
                // A page may already ask for a stricter rule (the password reset link).
                headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
                return Task.CompletedTask;
            });
            return next(context);
        });
    }

    /// <summary>The only other sites are the stock photos and, when it is configured, the Jitsi server of the video calls.</summary>
    internal static string Content(Uri? calls, bool development) =>
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; font-src 'self'; " +
        "img-src 'self' data: blob: https://images.unsplash.com; " +
        $"frame-src {Site(calls) ?? "'none'"}; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'self'" +
        // Visual Studio refreshes the page through a second local port.
        (development ? "; connect-src 'self' http://localhost:* ws://localhost:* wss://localhost:*" : "");

    internal static string Permissions(Uri? calls)
    {
        var who = Site(calls) is { } site ? $"(self \"{site}\")" : "()";
        return $"camera={who}, microphone={who}, display-capture={who}, geolocation=(self), payment=()";
    }

    private static string? Site(Uri? uri) => uri?.GetLeftPart(UriPartial.Authority);
}
