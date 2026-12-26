using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>
/// The workspace of the signed-in partner: one page per tab, and one form action per change.
/// This file holds the profile, the gallery, the setup and publishing. WorkspaceController.Listings.cs holds what the
/// partner offers, WorkspaceController.Requests.cs the requests of groups and the event organiser's pages.
/// </summary>
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public partial class WorkspaceController(HubService hub, ListingService listings, SessionService sessions, EventProfileService events, RequestService requests,
    Services.Events.EventBriefService briefs, Services.Events.StudioService studio, Services.Events.EventCoverage coverage, ConversationService conversations, PartnerApplicationService applications, PortalService portal,
    RequestListService lists, PartnerCalendarService calendar, PartnerSeatService seats, NotificationService notifications) : Controller
{
    private const int PhotoRequestLimit = HubService.PhotoLimit + 65536;

    [HttpGet]
    public async Task<IActionResult> Index(int? request, CancellationToken token)
    {
        if (await hub.MineAsync(User.UserId(), token) is not { } partner) return RedirectToAction("Index", "Partners");
        if (request.HasValue) return RedirectToAction(nameof(Requests), new { open = request });
        return RedirectToAction(nameof(Overview));
    }

    /// <summary>What needs an answer, what is coming and what is missing. It has its own queries instead of the whole workspace.</summary>
    [HttpGet]
    public async Task<IActionResult> Overview(CancellationToken token)
    {
        if (await hub.MineAsync(User.UserId(), token) is not { } partner) return RedirectToAction("Index", "Partners");
        if (partner.PartnerType != "events" && partner.Status == "active" && partner.SetupStep != 5 && partner.SetupDoneAt is null)
            return RedirectToAction(nameof(Setup));
        return View(await portal.OverviewAsync(partner, User.FullName(), token));
    }

    /// <summary>What the recorded requests, views and sessions say. period: weeks, quarter or year.</summary>
    [HttpGet]
    public async Task<IActionResult> Insights(string? period, [FromServices] InsightsService insights, CancellationToken token) =>
        await hub.MineAsync(User.UserId(), token) is { } partner ? View(await insights.BuildAsync(partner, period, token)) : RedirectToAction("Index", "Partners");

    // ---------- profile ----------

    [HttpGet]
    public Task<IActionResult> Profile(CancellationToken token) => ShowAsync(nameof(Profile), token);

    [HttpGet]
    public Task<IActionResult> Preview(CancellationToken token) => ShowAsync(nameof(Preview), token);

    [HttpPost]
    public Task<IActionResult> Profile(HubProfileInput input, CancellationToken token) =>
        SaveAsync(partner => hub.ProfileAsync(partner, WithMap(partner, input), token), null, token);

    [HttpPost]
    public Task<IActionResult> Capacity(HubCapacityInput input, CancellationToken token) =>
        SaveAsync(partner => Task.FromResult(HubService.Capacity(partner, input)), null, token);

    [HttpPost]
    public Task<IActionResult> Hours(HubHoursInput input, CancellationToken token) =>
        SaveAsync(partner => hub.HoursAsync(partner, input, token), null, token);

    /// <summary>One group of checkboxes, for example all cuisines. Without a ticked box Names is missing.</summary>
    [HttpPost]
    public Task<IActionResult> Tags(string kind, string[]? names, CancellationToken token) =>
        SaveAsync(partner => hub.TagsAsync(partner, new HubTagsInput(kind, names ?? []), token), null, token);

    [HttpGet]
    public Task<IActionResult> ExtraTags(CancellationToken token) =>
        DialogAsync("_ExtraTags", model => string.Join(", ", model.Tags["detail"]), token);

    [HttpPost]
    public Task<IActionResult> ExtraTags(string? value, CancellationToken token) => Tags("detail", CommaList(value), token);

    [HttpGet]
    public Task<IActionResult> Language(CancellationToken token) => DialogAsync("_Language", model => model.Type, token);

    [HttpPost]
    public async Task<IActionResult> Language(string? value, CancellationToken token)
    {
        if (await ModelAsync(token) is not { } model) return NotFound();
        return await Tags("language", [.. model.Tags["language"].Append((value ?? "").Trim()).Distinct()], token);
    }

    /// <summary>A draft tagline and story from the partner's notes. It saves nothing; listing-draft.js puts it in the fields.</summary>
    [HttpPost]
    public async Task<IActionResult> Draft(string? highlights, [FromServices] ListingDraftWriter writer, CancellationToken token) =>
        await hub.MineAsync(User.UserId(), token) is { } partner &&
        await writer.DraftAsync(partner.Id, User.UserId(), new(highlights), token) is { } draft ? PartialView("_Draft", draft) : NotFound();

    // ---------- gallery ----------

    [HttpGet]
    public Task<IActionResult> Gallery(CancellationToken token) => ShowAsync(nameof(Gallery), token);

    [HttpGet]
    public Task<IActionResult> Photo(int? id, CancellationToken token) =>
        DialogAsync("_Photo", model => id is null ? new WorkspacePhoto(0, null, "table", "sunset", "", false)
            : model.Gallery.FirstOrDefault(photo => photo.Id == id), token);

    [HttpPost, RequestSizeLimit(PhotoRequestLimit)]
    public Task<IActionResult> Photo(int? id, HubPhotoInput input, CancellationToken token) =>
        SaveAsync(partner => hub.PhotoAsync(partner, id, input, token), id is null ? "Photo added." : "Photo updated.", token);

    [HttpPost]
    public Task<IActionResult> CoverPhoto(int id, CancellationToken token) =>
        SaveAsync(partner => hub.PhotoActionAsync(partner, id, true, token), "New cover photo set.", token);

    [HttpPost]
    public Task<IActionResult> RemovePhoto(int id, CancellationToken token) =>
        SaveAsync(partner => hub.PhotoActionAsync(partner, id, false, token), "Photo removed.", token);

    // ---------- notices and publishing ----------

    [HttpPost]
    public Task<IActionResult> DismissNotice(int id, CancellationToken token) =>
        SaveAsync(partner => hub.ReadNoticeAsync(partner, id, token), null, token);

    [HttpGet]
    public Task<IActionResult> PublishChecklist(CancellationToken token) => DialogAsync("_PublishChecklist", model => model.Missing, token);

    [HttpPost]
    public async Task<IActionResult> Publish(CancellationToken token)
    {
        if (await hub.MineAsync(User.UserId(), token) is not { } partner) return NotFound();
        var result = await hub.WriteAsync(partner.Id, User.UserId(), row => hub.PublishAsync(row, token), token, HubService.PublishGateMessage);
        if (result is { Outcome: RoomOutcome.Forbidden, Message: HubService.PublishGateMessage })
        {
            TempData["ToastLink"] = HubService.SubscriptionUrl(partner.Id);
            TempData["PublishRefused"] = true;
        }
        return Finish(result, $"{partner.Name} was published.");
    }

    [HttpPost]
    public async Task<IActionResult> Unpublish(CancellationToken token) =>
        await hub.MineAsync(User.UserId(), token) is { } partner
            ? Finish(await hub.PauseAsync(partner.Id, User.UserId(), token), "Unpublished. You are back to draft.") : NotFound();

    // ---------- setup ----------

    /// <summary>The five setup steps. A finished setup can be looked through again with review=true; then the address holds the step.</summary>
    [HttpGet]
    public async Task<IActionResult> Setup(bool review, int step, int? categoryId, CancellationToken token)
    {
        if (await ModelAsync(token) is not { } model) return RedirectToAction("Index", "Partners");
        if (model.Events is not null || model.ReadOnly || model.SetupDone && !review) return RedirectToAction(nameof(Index));
        model.Reviewing = model.SetupDone;
        model.Step = Math.Clamp(model.Reviewing ? step : model.Partner.SetupStep, 0, 4);
        model.Tab = SetupSteps.For(model.Type.Id)[model.Step].Section;
        model.CategoryId = categoryId;
        model.SetupError = TempData["SetupError"] as string;
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Setup(int step, string direction, bool review, CancellationToken token)
    {
        if (await ModelAsync(token) is not { } model) return NotFound();
        step = Math.Clamp(step, 0, 4);
        var next = direction == "back" ? Math.Max(0, step - 1) : step + 1;
        if (direction != "back")
        {
            // The last step looks at every earlier step once more.
            var stepsToCheck = step == 4 ? Enumerable.Range(0, 4) : [step];
            foreach (var number in stepsToCheck)
            {
                if (model.SetupProblem(number) is not { } problem) continue;
                TempData["SetupError"] = problem;
                next = number;
                break;
            }
        }

        if (review && model.SetupDone) return next == 5 ? FinishedSetup(model) : RedirectToAction(nameof(Setup), new { review, step = next });
        var result = await hub.WriteAsync(model.Partner.Id, User.UserId(), partner =>
        {
            partner.SetupStep = (byte)next;
            return Task.FromResult(RoomResult.Ok);
        }, token);
        if (result.Outcome != RoomOutcome.Ok) return Finish(result);
        return next == 5 ? FinishedSetup(model) : RedirectToAction(nameof(Setup));
    }

    // A finished setup is still a draft, and the Publish button is on the preview.
    private RedirectToActionResult FinishedSetup(WorkspaceViewModel model) =>
        RedirectToAction(model.Partner.IsPublished ? nameof(Profile) : nameof(Preview));

    // ---------- shared by every action ----------

    private async Task<WorkspaceViewModel?> ModelAsync(CancellationToken token, WorkspaceParts parts = WorkspaceParts.All) =>
        await hub.MineAsync(User.UserId(), token) is { } partner ? await hub.WorkspaceAsync(partner, token, parts) : null;

    private static WorkspaceParts PartsOf(string tab) => tab switch
    {
        nameof(Profile) or nameof(About) or nameof(Availability) or nameof(EventRules) => WorkspaceParts.Basics,
        nameof(Gallery) => WorkspaceParts.Gallery,
        nameof(Preview) => WorkspaceParts.All,
        _ => WorkspaceParts.Listings
    };

    /// <summary>One tab. A new partner first finishes the setup.</summary>
    private async Task<IActionResult> ShowAsync(string tab, CancellationToken token, Action<WorkspaceViewModel>? options = null)
    {
        if (await ModelAsync(token, PartsOf(tab)) is not { } model) return RedirectToAction("Index", "Partners");
        if (model.Events is null && !model.ReadOnly && !model.SetupDone) return RedirectToAction(nameof(Setup));
        if (tab != nameof(Preview) && PortalService.Sections(model.Type.Id).All(section => !section.Has(tab))) return RedirectToAction(nameof(Index));
        model.Tab = tab;
        model.PublishRefused = TempData["PublishRefused"] is true;
        options?.Invoke(model);
        return View(tab, model);
    }

    /// <summary>A dialog: a partial view with the item it is about. An item of someone else is not found.</summary>
    private async Task<IActionResult> DialogAsync(string view, Func<WorkspaceViewModel, object?> item, CancellationToken token) =>
        await ModelAsync(token) is { } model && item(model) is { } value ? PartialView(view, value) : NotFound();

    /// <summary>Checks the form, saves one change of the owner's partner and shows the page again.</summary>
    private async Task<IActionResult> SaveAsync(Func<Partner, Task<RoomResult>> change, string? done, CancellationToken token)
    {
        if (!ModelState.IsValid) return Refuse(ModelState.Values.SelectMany(value => value.Errors).First().ErrorMessage);
        return await hub.MineAsync(User.UserId(), token) is { } partner
            ? Finish(await hub.WriteAsync(partner.Id, User.UserId(), change, token), done) : NotFound();
    }

    private IActionResult Finish(RoomResult result, string? done = null)
    {
        if (result.Outcome == RoomOutcome.NotFound) return NotFound();
        if (result.Outcome != RoomOutcome.Ok) return Refuse(result.Message!);
        TempData["Toast"] = done;
        return Back();
    }

    /// <summary>Nothing was saved: the page shows why and keeps the open dialog with what was typed.</summary>
    private IActionResult Refuse(string problem)
    {
        TempData["Toast"] = problem;
        TempData["KeepDialog"] = true;
        return Back();
    }

    /// <summary>Back to the workspace page the form was on, with its filters. The same form can stand on a tab and in the setup.</summary>
    private IActionResult Back() =>
        Uri.TryCreate(Request.Headers.Referer, UriKind.Absolute, out var page) &&
        page.AbsolutePath.StartsWith(PartnersController.WorkspaceUrl, StringComparison.OrdinalIgnoreCase) && Url.IsLocalUrl(page.PathAndQuery)
            ? LocalRedirect(page.PathAndQuery) : RedirectToAction(nameof(Index));

    private static string[] CommaList(string? text) =>
        (text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToArray();

    // A changed map link gets new coordinates. A link that is not on Google Maps keeps the last saved place.
    private static HubProfileInput WithMap(Partner partner, HubProfileInput input)
    {
        var typed = input.MapLocation?.Trim() ?? "";
        var link = MapLocation.Link(typed);
        if (typed == (partner.MapUrl ?? "") || link.Length == 0)
            return input with { MapLocation = partner.MapUrl, Latitude = partner.Latitude, Longitude = partner.Longitude };
        var point = MapLocation.Coordinates(link);
        return input with { MapLocation = link, Latitude = point?.Latitude, Longitude = point?.Longitude };
    }
}
