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

public sealed class ParticipantFilter(GatherDbContext db) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        if (http.User.Identity?.IsAuthenticated != true) return; // [Authorize] handles sign-in.
        if (http.User.IsInRole(AppRoles.Admin) ||
            !int.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
            await AccountRoles.IsAdministratorAsync(db, id, http.RequestAborted))
            context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
    }
}
