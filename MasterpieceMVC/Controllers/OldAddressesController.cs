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

    [HttpGet("/index.html")]
    [HttpGet("/pages/home/home.html")]
    public IActionResult Home() => To("/");

    [HttpGet("/pages/home/classic.html")]
    public IActionResult Classic() => To("/Home/Classic");

    [HttpGet("/pages/how/how.html")]
    public IActionResult How() => To("/Home/How");

    [HttpGet("/pages/features/features.html")]
    public IActionResult Features() => To("/Home/Features");

    [HttpGet("/pages/town/town.html")]
    public IActionResult Town() => To("/Home/Town");

    [HttpGet("/pages/login/login.html")]
    public IActionResult Login() => To("/Account/Login");

    [HttpGet("/pages/register/register.html")]
    public IActionResult Register() => To("/Account/Register");

    [HttpGet("/pages/verify/verify.html")]
    public IActionResult Verify() => To("/Account/Verify");

    [HttpGet("/pages/forgot/forgot.html")]
    public IActionResult Forgot() => To("/Account/Forgot");

    [HttpGet("/pages/reset/reset.html")]
    public IActionResult Reset() => To("/Account/Reset");

    [HttpGet("/pages/subscription/subscription.html")]
    public IActionResult Pricing() => To("/Pricing");

    [HttpGet("/pages/profile/profile.html")]
    public IActionResult Profile() => To("/Profile");

    [HttpGet("/pages/archive/archive.html")]
    public IActionResult Archive() => To("/Memories/Archive");

    /// <summary>The gallery of a room ("?room=5", "?archive=a-5") or of an album ("?archive=5", "?id=5").</summary>
    [HttpGet("/pages/gallery/gallery.html")]
    public IActionResult Gallery(string? room, string? archive, string? id)
    {
        if (archive?.StartsWith("a-") == true) room = archive[2..];
        if (int.TryParse(room, out var roomId)) return RedirectPermanent("/Memories/Gallery/" + roomId);
        return int.TryParse(archive ?? id, out var album) ? RedirectPermanent("/Memories/Gallery?album=" + album) : RedirectPermanent("/Memories/Archive");
    }

    [HttpGet("/final-plan/{id:int}/calendar.ics")]
    public IActionResult Calendar(int id) => RedirectPermanent("/FinalPlan/Calendar/" + id);

    [HttpGet("/pages/partners/partners.html")]
    public IActionResult Partners() => To("/Partners");

    [HttpGet("/pages/partners/login.html")]
    public IActionResult PartnerLogin() => To("/Partners/Login");

    [HttpGet("/pages/partners/subscription.html")]
    public IActionResult PartnerSubscription() => To("/Partners/Subscription");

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
