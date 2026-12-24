using MasterpieceMVC.Models;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Admin;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>
/// Shared by every admin controller, so access rules are written once: only administrators.
/// </summary>
[Area("Admin")]
[Authorize(Roles = AppRoles.Admin)]
[TypeFilter<CurrentAdminFilter>]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class AdminControllerBase : Controller
{
    /// <summary>After a decision: the list again, with a message that says what happened or why it was refused.</summary>
    protected IActionResult Finish(AdminDecision result, string done, int? open = null)
    {
        if (result.StatusCode == 403) return Forbid();
        if (result.StatusCode == 404) return NotFound();
        TempData["Toast"] = result.Message ?? done;
        return Back(result.Message is null ? open : null);
    }

    protected IActionResult Finish(RoomResult result, string done)
    {
        if (result.Outcome == RoomOutcome.NotFound) return NotFound();
        TempData["Toast"] = result.Outcome == RoomOutcome.Ok ? done : result.Message;
        return Back();
    }

    /// <summary>The page the form came from, so the search and the page number stay. "open" shows one record in a dialog.</summary>
    protected IActionResult Back(int? open = null)
    {
        var page = Uri.TryCreate(Request.Headers.Referer, UriKind.Absolute, out var from) &&
            from.AbsolutePath.StartsWith("/Admin", StringComparison.OrdinalIgnoreCase) && Url.IsLocalUrl(from.PathAndQuery)
            ? from.PathAndQuery : Url.Action("Index")!;
        if (open is null) return LocalRedirect(page);
        // Only one record can stand open, so an older "open" in the address is replaced.
        var query = QueryHelpers.ParseQuery(page.Contains('?') ? page[page.IndexOf('?')..] : "");
        query["open"] = open.ToString();
        return LocalRedirect(QueryHelpers.AddQueryString(page.Split('?')[0], query));
    }
}
