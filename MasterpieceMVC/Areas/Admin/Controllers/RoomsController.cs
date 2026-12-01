using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Room moderation.</summary>
public class RoomsController : AdminControllerBase
{
    [HttpGet("/pages/admin/rooms/rooms.html")]
    public IActionResult Index() => View();
}
