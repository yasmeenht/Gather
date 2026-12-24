using MasterpieceMVC.Data;
using MasterpieceMVC.Models;
using MasterpieceMVC.Services.Accounts;

using MasterpieceMVC.Services.Admin;

namespace MasterpieceMVC.Middleware;

/// <summary>Runs after authentication. Static assets and account recovery remain available.</summary>
public sealed class MaintenanceMiddleware(RequestDelegate next)
{
    /// <summary>Signing in and recovering an account stay possible. The old addresses only redirect to the new ones.</summary>
    private static readonly string[] OpenPages =
    [
        "/Account/Login", "/Account/Logout", "/Account/Forgot", "/Account/Reset",
        "/pages/login/login.html", "/pages/forgot/forgot.html", "/pages/reset/reset.html"
    ];

    public async Task InvokeAsync(HttpContext context, GatherDbContext db)
    {
        var path = context.Request.Path;
        if (OpenPages.Any(page => path.Equals(new PathString(page))) ||
            path.StartsWithSegments("/error") ||
            !await SiteSettingsService.MaintenanceAsync(db, context.RequestAborted))
        {
            await next(context);
            return;
        }

        var user = context.User;
        if (user.Identity?.IsAuthenticated == true && user.IsInRole(AppRoles.Admin) &&
            int.TryParse(user.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var actor) &&
            await AccountRoles.IsActiveAdministratorAsync(db, actor, context.RequestAborted))
        {
            await next(context);
            return;
        }

        const string message = "Gather is temporarily down for maintenance. Please try again later.";
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.RetryAfter = "300";
        if (path.StartsWithSegments("/api") || path.StartsWithSegments("/admin/api"))
            await Results.Problem(statusCode: 503, detail: message).ExecuteAsync(context);
        // Pages: no body, so UseStatusCodePagesWithReExecute shows the designed /error/503 maintenance page.
        else if (context.Features.Get<Microsoft.AspNetCore.Diagnostics.IStatusCodePagesFeature>() is null)
            await context.Response.WriteAsync(message, context.RequestAborted);
    }
}
