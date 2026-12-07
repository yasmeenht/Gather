using MasterpieceMVC.Data;
using MasterpieceMVC.Models.ViewModels.Account;
using MasterpieceMVC.Services.Accounts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Controllers;

/// <summary>The partner landing page and the signed-in owner's workspace.</summary>
public class PartnersController(GatherDbContext db) : Controller
{
    public const string WorkspaceUrl = "/pages/partners/partners.html?workspace=true";

    [HttpGet("/pages/partners/partners.html")]
    public async Task<IActionResult> Index(bool workspace, CancellationToken token)
    {
        if (workspace)
        {
            if (User.Identity?.IsAuthenticated != true)
                return RedirectToAction("Login", "Account", new { returnUrl = WorkspaceUrl });
            if (!await db.Partners.AnyAsync(row => row.OwnerId == User.UserId(), token))
                return RedirectToAction(nameof(Index));
        }
        return View();
    }

    [HttpGet("/pages/partners/subscription.html")]
    public async Task<IActionResult> Subscription(int? partner, CancellationToken token)
    {
        if (User.Identity?.IsAuthenticated != true)
            return RedirectToAction(nameof(Login));
        var owned = db.Partners.Where(row => row.OwnerId == User.UserId());
        var id = await owned.Where(row => partner == null || row.Id == partner)
            .OrderBy(row => row.Id).Select(row => (int?)row.Id).FirstOrDefaultAsync(token);
        if (id is null)
            return partner.HasValue ? NotFound() : RedirectToAction(nameof(Index));

        return View(id.Value);
    }

    [HttpGet("/pages/partners/login.html")]
    public IActionResult Login()
    {
        if (User.Identity?.IsAuthenticated == true) return LocalRedirect(WorkspaceUrl);
        ViewData["ReturnUrl"] = WorkspaceUrl;
        return View(new LoginViewModel());
    }
}
