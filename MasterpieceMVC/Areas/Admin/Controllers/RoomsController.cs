using MasterpieceMVC.Models.ViewModels.Admin;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Admin;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Planning rooms: only facts about them, never messages or preferences.</summary>
public class RoomsController(AdminRoomService rooms) : AdminControllerBase
{
    private const int PageSize = 8;

    [HttpGet]
    public async Task<IActionResult> Index(string? q, string? status, DateOnly? from, CancellationToken token, int page = 1) =>
        View(new RoomsPage(q, status, from, await rooms.ListAsync(q, status, from, page, PageSize, token)));

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken token) =>
        await rooms.FindAsync(id, token) is { } room ? PartialView("_Details", room) : NotFound();

    [HttpGet]
    public async Task<IActionResult> Status(int id, string status, CancellationToken token) =>
        await rooms.FindAsync(id, token) is { } room
            ? PartialView("_Confirm", new ConfirmDialog("Moderate room", $"Set {room.Name} to {status}?", status == "Suspended" ? 1 : 0))
            : NotFound();

    [HttpPost]
    public async Task<IActionResult> Status(int id, string status, string? reason, CancellationToken token) =>
        Finish(await rooms.ModerateAsync(id, new(status, reason), User.UserId(), token), "Room updated");
}
