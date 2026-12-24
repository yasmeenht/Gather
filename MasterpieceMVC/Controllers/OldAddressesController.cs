using MasterpieceMVC.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace MasterpieceMVC.Controllers;

/// <summary>Old ".html" addresses in emails and bookmarks lead to the new pages for good (301).</summary>
public class OldAddressesController : Controller
{
    [HttpGet("/pages/dashboard/dashboard.html")]
    public IActionResult Dashboard() => To("/Dashboard");

    [HttpGet("/pages/rooms/rooms.html")]
    public IActionResult Rooms() => To("/Rooms");

    [HttpGet("/pages/create/create.html")]
    public IActionResult Create() => To("/Rooms/Create");

    /// <summary>The room, or its join link: "?join=CODE".</summary>
    [HttpGet("/pages/room/room.html")]
    public IActionResult Room(string? join) =>
        string.IsNullOrEmpty(join) ? ToRoom("/Rooms/Details") : RedirectPermanent(PageLinks.Join(join));

    [HttpGet("/pages/invite/invite.html")]
    public IActionResult Invite() => ToRoom("/Rooms/Invite");

    /// <summary>All conversations, or those of one room.</summary>
    [HttpGet("/pages/messages/messages.html")]
    public IActionResult Messages() => Request.Query.ContainsKey("room") ? ToRoom("/Messages/Index") : To("/Messages");

    [HttpGet("/pages/preferences/preferences.html")]
    public IActionResult Preferences() => ToRoom("/Preferences/Index");

    [HttpGet("/pages/combine/combine.html")]
    public IActionResult Combine() => ToRoom("/Preferences/Combine");

    [HttpGet("/pages/recommendations/recommendations.html")]
    public IActionResult Recommendations() => ToRoom("/Recommendations/Index");

    [HttpGet("/pages/vote/vote.html")]
    public IActionResult Voting() => ToRoom("/Voting/Index");

    [HttpGet("/pages/final/final.html")]
    public IActionResult FinalPlan() => ToRoom("/FinalPlan/Index");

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
