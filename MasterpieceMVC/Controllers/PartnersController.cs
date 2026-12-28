using System.Security.Claims;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.ViewModels.Account;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Admin;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>The partner landing page, the application, the subscription and the public organiser profiles.</summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class PartnersController(PartnerApplicationService applications, SubscriptionService subscriptions, SiteSettingsService settings,
    EventProfileService events, ViewCounter views) : Controller
{
    public const string WorkspaceUrl = "/Workspace";

    /// <summary>The landing page. An applicant sees the application instead. The parameters come from old addresses.</summary>
    [HttpGet]
    public async Task<IActionResult> Index(bool workspace, int? request, int? organizer, bool apply, CancellationToken token)
    {
        if (workspace) return RedirectToAction("Index", "Workspace", new { request });
        if (organizer.HasValue) return RedirectToAction(nameof(Organizer), new { id = organizer });
        if (apply) return RedirectToAction(nameof(Choose));
        if (await MineAsync(token) is not null) return RedirectToAction(nameof(Status));
        return View();
    }

    [HttpGet]
    public IActionResult Login()
    {
        // Everyone signs in on the same page; the account decides what opens next.
        return User.Identity?.IsAuthenticated == true ? LocalRedirect(WorkspaceUrl)
            : RedirectToAction("Login", "Account", new { returnUrl = WorkspaceUrl });
    }

    // ---------- the application ----------

    /// <summary>Open to everyone: a visitor first sees what they can apply for.</summary>
    [HttpGet, TypeFilter(typeof(NotAdministratorFilter))]
    public async Task<IActionResult> Choose(CancellationToken token) =>
        await MineAsync(token) is null ? View() : RedirectToAction(nameof(Status));

    [Authorize, HttpGet]
    public async Task<IActionResult> Status(CancellationToken token)
    {
        var application = await MineAsync(token);
        return application is null ? RedirectToAction(nameof(Index))
            : View(new ApplicationStatusViewModel(PartnerTypeCatalog.Find(application.TypeId)!, application));
    }

    /// <summary>
    /// The form. A visitor makes or opens an account in its first step (PartnerAccountController); sending it needs that account.
    /// It is filled in again when an earlier application of the same type was not approved.
    /// </summary>
    [HttpGet, TypeFilter(typeof(NotAdministratorFilter))]
    public async Task<IActionResult> Apply(string? type, CancellationToken token)
    {
        if (PartnerTypeCatalog.Find(type) is not { } info) return RedirectToAction(nameof(Choose));
        var earlier = await MineAsync(token);
        if (earlier?.Status is "pending" or "approved") return RedirectToAction(nameof(Status));

        var form = earlier?.TypeId != info.Id ? await applications.StartAsync(Me, info.Id, token) : new PartnerApplicationForm
        {
            TypeId = info.Id, Owner = earlier.Owner, Business = earlier.Business, Email = earlier.Email, Phone = earlier.Phone,
            Whatsapp = earlier.Whatsapp, CityId = earlier.CityId, Area = earlier.Area, StreetAddress = earlier.StreetAddress,
            MapLocation = earlier.MapLocation, Choices = ApplicationAnswers.Read(earlier.Details),
            Authority = earlier.Proof.GetValueOrDefault("authority")?.Text, Portfolio = earlier.Proof.GetValueOrDefault("portfolio")?.Text
        };
        return View(await ApplyModelAsync(info, form, earlier, token));
    }

    [Authorize, HttpPost, TypeFilter(typeof(NotAdministratorFilter))]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<IActionResult> Apply([Bind(Prefix = "Form")] PartnerApplicationForm form, CancellationToken token)
    {
        if (PartnerTypeCatalog.Find(form.TypeId) is not { } type) return RedirectToAction(nameof(Choose));
        form.Answers = ApplicationAnswers.Write(type, form.Choices);
        form.MapLocation = Helpers.MapLocation.Link(form.MapLocation);

        var result = !ModelState.IsValid ? RoomResult.Invalid(ModelState.Values.SelectMany(value => value.Errors).First().ErrorMessage)
            : form.Answers.Length > 4000 ? RoomResult.Invalid("Use fewer or shorter answers.")
            : await applications.SubmitAsync(User.UserId(), form, Request.Form.Files, token);
        if (result.Outcome == RoomOutcome.Ok) return RedirectToAction(nameof(Status));

        TempData["Toast"] = result.Message;
        return View(await ApplyModelAsync(type, form, await MineAsync(token), token));
    }

    /// <summary>A document of an application: only for the applicant and for administrators.</summary>
    [Authorize, HttpGet]
    public async Task<IActionResult> Proof(int id, CancellationToken token)
    {
        var proof = await applications.DownloadAsync(id, User.UserId(), User.IsInRole(AppRoles.Admin), token);
        if (proof is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return PhysicalFile(proof.Path, proof.ContentType, proof.Name);
    }

    // ---------- the subscription ----------

    [HttpGet]
    public async Task<IActionResult> Subscription(int? partner, CancellationToken token)
    {
        if (User.Identity?.IsAuthenticated != true) return RedirectToAction(nameof(Login));
        partner ??= await subscriptions.FirstPartnerAsync(User.UserId(), token);
        if (partner is null) return RedirectToAction(nameof(Index));
        return await subscriptions.MineAsync(partner.Value, User.UserId(), token) is { } mine
            ? View(new SubscriptionViewModel(partner.Value, mine)) : NotFound();
    }

    [Authorize, HttpPost]
    public async Task<IActionResult> Subscription(int partner, string? plan, string? paymentReference, CancellationToken token)
    {
        var result = await subscriptions.RequestAsync(partner, User.UserId(), plan, paymentReference, token);
        if (result.Outcome == RoomOutcome.NotFound) return NotFound();
        if (result.Outcome == RoomOutcome.Ok) return RedirectToAction(nameof(Subscription), new { partner });

        return await subscriptions.MineAsync(partner, User.UserId(), token) is { } mine
            ? View(new SubscriptionViewModel(partner, mine, plan, paymentReference, result.Message)) : NotFound();
    }

    // ---------- public organiser profiles ----------

    /// <summary>One organiser, one tab at a time, in a dialog. Opened by its address, the landing page stands behind it.</summary>
    [HttpGet]
    public async Task<IActionResult> Organizer(int id, string? tab, bool directory, CancellationToken token)
    {
        var inDialog = Request.Headers.XRequestedWith == "XMLHttpRequest";
        if (await events.PublicAsync(id, token) is not { } profile)
        {
            const string message = "This organizer profile is unavailable.";
            if (inDialog) return NotFound(message);
            TempData["Toast"] = message;
            return RedirectToAction(nameof(Index));
        }

        await views.CountAsync(id, User.Identity?.IsAuthenticated == true ? User.UserId() : null, HttpContext.Visitor(), false, token);
        var model = new OrganizerProfileViewModel(profile, OrganizerProfileViewModel.TabOrFirst(tab), directory);
        if (inDialog) return PartialView("_Organizer", model);
        ViewData["Organizer"] = model;
        return View(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Organizers(string? area, string? occasion, int? size, CancellationToken token) =>
        PartialView("_Organizers", new OrganizerDirectoryViewModel(await events.DirectoryAsync(token), area, occasion, size));

    private int? Me => User.Identity?.IsAuthenticated == true ? User.UserId() : null;

    private async Task<PartnerApplicationDto?> MineAsync(CancellationToken token) =>
        User.Identity?.IsAuthenticated == true ? await applications.MineAsync(User.UserId(), token) : null;

    private async Task<ApplyViewModel> ApplyModelAsync(PartnerTypeInfo type, PartnerApplicationForm form, PartnerApplicationDto? earlier,
        CancellationToken token) => new()
    {
        Type = type, Form = form, NeedsAccount = Me is null, SignedInAs = Me is null ? null : User.FindFirstValue(ClaimTypes.Email) ?? User.Identity!.Name,
        SignupsOpen = Me is not null || await settings.SignupsOpenAsync(), Cities = await applications.CitiesAsync(token),
        Proofs = earlier?.TypeId == type.Id ? earlier.Proof : new Dictionary<string, PartnerProofDto>()
    };
}
