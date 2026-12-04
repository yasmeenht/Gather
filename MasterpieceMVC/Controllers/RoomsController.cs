using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>Gather rooms: list, create, open and invite.</summary>
[Authorize]
public class RoomsController : Controller
{
    [HttpGet("/pages/rooms/rooms.html")]
    public IActionResult Index() => View();

    [HttpGet("/pages/create/create.html")]
    public IActionResult Create() => View();

    [HttpGet("/pages/room/room.html")]
    public IActionResult Details() => View();

    [HttpGet("/pages/invite/invite.html")]
    public IActionResult Invite() => View();
}
