using MasterpieceMVC.Models.ViewModels.Messages;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Requests;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>The bell in the top bar. Everybody sees only their own notifications.</summary>
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class NotificationsController(NotificationService notifications) : Controller
{
    /// <summary>The small panel under the bell.</summary>
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken token) => PartialView("_Panel", await LatestAsync(token));

    /// <summary>The larger list the rooms page shows in a dialog.</summary>
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken token) => PartialView("_List", await LatestAsync(token));

    /// <summary>Marks one notification as read, or all of them when there is no id.</summary>
    [HttpPost]
    public async Task<IActionResult> Read(int? id, CancellationToken token) =>
        await notifications.ReadAsync(User.UserId(), id, token) ? NoContent() : NotFound();

    private async Task<NotificationsViewModel> LatestAsync(CancellationToken token) =>
        new(await notifications.ListAsync(User.UserId(), token), await notifications.CountAsync(User.UserId(), token));
}
