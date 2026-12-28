namespace MasterpieceMVC.Middleware;

/// <summary>
/// People click a second link before the first page is ready. The browser then leaves the first request, and every database
/// read of that page would end in a TaskCanceledException. A page takes a fraction of a second, so it may finish instead.
/// Long work, such as an AI answer, still stops a few seconds after the visitor has gone.
/// </summary>
public sealed class FinishStartedPages(RequestDelegate next, TimeSpan? grace = null)
{
    private readonly TimeSpan grace = grace ?? TimeSpan.FromSeconds(8);

    public async Task InvokeAsync(HttpContext context)
    {
        // A live studio connection lasts as long as the page is open, so it must notice at once.
        if (context.Request.Path.StartsWithSegments("/live"))
        {
            await next(context);
            return;
        }

        var visitorLeft = context.RequestAborted;
        using var stop = new CancellationTokenSource();
        using var waiting = visitorLeft.Register(() => stop.CancelAfter(grace));
        context.RequestAborted = stop.Token;
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (visitorLeft.IsCancellationRequested)
        {
            // Nobody reads the answer any more, so this is not an error of the application.
            if (!context.Response.HasStarted) context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
        }
        finally
        {
            context.RequestAborted = visitorLeft;
        }
    }
}
