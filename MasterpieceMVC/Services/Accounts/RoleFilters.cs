using System.Security.Claims;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace MasterpieceMVC.Services.Accounts;

// A role change may have happened since Identity issued the authentication cookie.
public sealed class CurrentAdminFilter(GatherDbContext db) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        if (http.User.Identity?.IsAuthenticated != true || !http.User.IsInRole(AppRoles.Admin) ||
            !int.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
            !await AccountRoles.IsActiveAdministratorAsync(db, id, http.RequestAborted))
            context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
    }
}

/// <summary>For the pages of a personal account: Gathers, answers, votes, albums and the profile.</summary>
public sealed class ParticipantFilter(GatherDbContext db) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        if (http.User.Identity?.IsAuthenticated != true) return; // [Authorize] handles sign-in.
        if (http.User.IsInRole(AppRoles.Admin) ||
            !int.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
            !await AccountRoles.MayPlanAsync(db, id, http.RequestAborted))
            context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
    }
}

/// <summary>For what members and businesses share, such as an Event Studio or an application: everyone except an administrator.</summary>
public sealed class NotAdministratorFilter(GatherDbContext db) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        if (http.User.Identity?.IsAuthenticated != true) return;
        if (http.User.IsInRole(AppRoles.Admin) ||
            !int.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
            await AccountRoles.IsAdministratorAsync(db, id, http.RequestAborted))
            context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
    }
}
