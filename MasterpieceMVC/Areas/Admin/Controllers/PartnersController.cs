using MasterpieceMVC.Models.ViewModels.Admin;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Admin;
using MasterpieceMVC.Services.Partners;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Partner applications, the directory of partners with their listings, and subscriptions.</summary>
public class PartnersController(PartnerApplicationService applications, AdminPartnerModeration moderation,
    SubscriptionService subscriptions) : AdminControllerBase
{
    /// <summary>open: the partner whose dialog stands open, after a decision about that partner.</summary>
    [HttpGet]
    public async Task<IActionResult> Index(PartnersFilter filter, int? open, CancellationToken token)
    {
        if (await moderation.ListAsync(User.UserId(), token) is not { } partners) return Forbid();
        var page = new PartnersPage(filter, await applications.ListAsync(token), partners, await subscriptions.ListAsync(token));
        if (open is { } id) page.Open = await FindPartnerAsync(id, token);
        return View(page);
    }

    // ---------- applications ----------

    [HttpGet]
    public async Task<IActionResult> Application(int id, CancellationToken token) =>
        await applications.DetailsAsync(id, token) is { } application ? PartialView("_Application", application) : NotFound();

    [HttpGet]
    public IActionResult Approve(int id) => PartialView("_Confirm",
        new ConfirmDialog("Approve partner", "Approve this application and open the owner workspace?"));

    [HttpPost, ActionName("Approve")]
    public async Task<IActionResult> SaveApprove(int id, CancellationToken token) =>
        Finish(await applications.DecideAsync(id, User.UserId(), true, null, token), "Partner approved");

    [HttpGet]
    public IActionResult Reject(int id) => PartialView("_Reason",
        new ReasonDialog("Reject application", "The partner will see this reason. Use 3 to 300 characters."));

    [HttpPost]
    public async Task<IActionResult> Reject(int id, string? reason, CancellationToken token) =>
        Finish(await applications.DecideAsync(id, User.UserId(), false, reason, token), "Application rejected");

    // ---------- directory ----------

    [HttpGet]
    public async Task<IActionResult> Partner(int id, CancellationToken token) =>
        await FindPartnerAsync(id, token) is { } partner ? PartialView("_Partner", partner) : NotFound("This partner is no longer in the list.");

    /// <summary>status: "suspended" or "active".</summary>
    [HttpGet]
    public IActionResult Status(int id, string status) => PartialView("_Reason", status == "suspended"
        ? new ReasonDialog("Suspend partner", "The listing is taken off Gather and the workspace becomes read-only. The owner will see this reason.")
        : new ReasonDialog("Restore partner", "The owner can work again and must publish the listing again. The owner will see this message."));

    [HttpPost]
    public async Task<IActionResult> Status(int id, string status, string? reason, CancellationToken token) =>
        Finish(await moderation.SetStatusAsync(User.UserId(), id, new(status, reason), token),
            status == "suspended" ? "Partner suspended" : "Partner restored", open: id);

    /// <summary>id is the partner.</summary>
    [HttpGet]
    public IActionResult HideListing(int id, int listing) => PartialView("_Reason",
        new ReasonDialog("Hide listing", "Groups will no longer see it, and the owner will see this reason."));

    [HttpPost]
    public async Task<IActionResult> HideListing(int id, int listing, string? reason, CancellationToken token) =>
        Finish(await moderation.HideListingAsync(User.UserId(), id, listing, reason, token), "Listing hidden", open: id);

    [HttpGet]
    public IActionResult RestoreListing(int id, int listing) => PartialView("_Reason", new ReasonDialog("Restore listing",
        "The owner will see this reason. The listing is public only if the partner is published and eligible."));

    [HttpPost]
    public async Task<IActionResult> RestoreListing(int id, int listing, string? reason, CancellationToken token) =>
        Finish(await moderation.RestoreListingAsync(User.UserId(), id, listing, reason, token), "Listing restored", open: id);

    private async Task<PartnerDetails?> FindPartnerAsync(int id, CancellationToken token)
    {
        var partner = (await moderation.ListAsync(User.UserId(), token))?.FirstOrDefault(row => row.Id == id);
        if (partner is null) return null;
        var application = (await applications.ListAsync(token)).FirstOrDefault(row => row.PartnerId == id);
        return new(partner, application?.Id, await moderation.ListingsAsync(User.UserId(), id, token) ?? []);
    }

    // ---------- subscriptions ----------

    [HttpGet]
    public async Task<IActionResult> Subscription(int id, CancellationToken token) =>
        (await subscriptions.ListAsync(token)).FirstOrDefault(row => row.Id == id) is { } subscription
            ? PartialView("_Subscription", subscription) : NotFound();

    [HttpGet]
    public IActionResult Activate(int id) => PartialView("_Confirm", new ConfirmDialog("Activate subscription",
        "Activate only after you have checked the payment reference. The free month needs no payment."));

    [HttpPost, ActionName("Activate")]
    public async Task<IActionResult> SaveActivate(int id, CancellationToken token) =>
        Finish(await subscriptions.ActivateAsync(id, User.UserId(), token), "Subscription activated");

    [HttpGet]
    public IActionResult RejectSubscription(int id) => PartialView("_Reason",
        new ReasonDialog("Reject subscription", "The partner will see this reason."));

    [HttpPost]
    public async Task<IActionResult> RejectSubscription(int id, string? reason, CancellationToken token) =>
        Finish(await subscriptions.RejectAsync(id, User.UserId(), reason, token), "Request rejected");
}
