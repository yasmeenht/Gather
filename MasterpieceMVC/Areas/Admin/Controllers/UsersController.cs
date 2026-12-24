using MasterpieceMVC.Models.ViewModels.Admin;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Admin;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Member accounts.</summary>
public class UsersController(AdminUserService users) : AdminControllerBase
{
    private const int PageSize = 8;

    [HttpGet]
    public async Task<IActionResult> Index(string? q, string? status, CancellationToken token, int page = 1) =>
        View(new UsersPage(q, status, await users.ListAsync(q, status, page, PageSize, token)));

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken token) =>
        await users.FindAsync(id, token) is { } details ? PartialView("_Details", details) : NotFound();

    [HttpGet]
    public async Task<IActionResult> Status(int id, string status, CancellationToken token) =>
        await users.FindAsync(id, token) is { } details
            ? PartialView("_Confirm", new ConfirmDialog("Change account status", $"Set {details.User.Name}'s account to {status}?",
                status == "Active" ? 0 : 3)) : NotFound();

    [HttpPost]
    public async Task<IActionResult> Status(int id, string status, string? reason, CancellationToken token) =>
        Finish(await users.ChangeStatusAsync(id, User.UserId(), new(status, reason), token), "Account updated");
}
