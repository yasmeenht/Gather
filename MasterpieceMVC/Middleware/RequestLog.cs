using System.Diagnostics;
using System.Security.Claims;

namespace MasterpieceMVC.Middleware;

/// <summary>
/// One log line for each request that failed or was slow, with the same reference the person sees on the error page.
/// It writes the pattern of the address ("Rooms/Join/{id}"), never the address itself: that can hold a room code or a reset link.
/// </summary>
public sealed class RequestLog(RequestDelegate next, ILogger<RequestLog> logger, IConfiguration configuration)
{
    private readonly TimeSpan slow = TimeSpan.FromMilliseconds(configuration.GetValue("Logging:SlowRequestMs", 2000));

    public async Task InvokeAsync(HttpContext context)
    {
        var start = Stopwatch.GetTimestamp();
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The visitor closed the page. Nothing went wrong.
            throw;
        }
        catch (Exception error)
        {
            logger.LogError(error, "Request failed. Reference={Reference} {Method} {Route} user={UserId} after {Elapsed} ms",
                context.TraceIdentifier, context.Request.Method, Route(context), UserId(context), Milliseconds(start));
            throw;
        }

        // A live studio connection stays open on purpose.
        if (Stopwatch.GetElapsedTime(start) < slow || context.WebSockets.IsWebSocketRequest || context.Request.Path.StartsWithSegments("/live")) return;
        logger.LogWarning("Slow request. Reference={Reference} {Method} {Route} user={UserId} status={Status} after {Elapsed} ms",
            context.TraceIdentifier, context.Request.Method, Route(context), UserId(context), context.Response.StatusCode, Milliseconds(start));
    }

    private static string Route(HttpContext context)
    {
        var pattern = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;
        var values = context.Request.RouteValues;
        return values.TryGetValue("action", out var action) ? $"{values["area"]}/{values["controller"]}/{action}".TrimStart('/') : pattern ?? "(no page)";
    }

    private static string UserId(HttpContext context) => context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "-";
    private static long Milliseconds(long start) => (long)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
}
