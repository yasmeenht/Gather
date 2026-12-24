using MasterpieceMVC.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace MasterpieceMVC.Controllers;

/// <summary>Old ".html" addresses in emails and bookmarks lead to the new pages for good (301).</summary>
public class OldAddressesController : Controller
{
    [HttpGet("/pages/dashboard/dashboard.html")]
    public IActionResult Dashboard() => To("/Dashboard");

    [HttpGet("/pages/combine/combine.html")]
    public IActionResult Combine() => ToRoom("/Preferences/Combine");

    [HttpGet("/pages/recommendations/recommendations.html")]
    public IActionResult Recommendations() => ToRoom("/Recommendations/Index");

    [HttpGet("/pages/vote/vote.html")]
    public IActionResult Voting() => ToRoom("/Voting/Index");

    /// <summary>"?room=5" becomes "/5". A missing or wrong number leads to the rooms list.</summary>
    private IActionResult ToRoom(string page) =>
        int.TryParse(Request.Query["room"], out var id) ? To($"{page}/{id}", "room") : Redirect(PageLinks.Rooms);

    /// <summary>Keeps every other value of the old address, for example a returnUrl.</summary>
    private IActionResult To(string page, string? used = null)
    {
        var rest = Request.Query.Where(pair => pair.Key != used);
        return RedirectPermanent(QueryHelpers.AddQueryString(page, rest));
    }
}
