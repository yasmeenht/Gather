using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>The daily work of a partner: the request list, one request, the calendar and the notifications.</summary>
public partial class WorkspaceController
{
    /// <summary>open: old links and notifications ask for one request this way.</summary>
    [HttpGet]
    public async Task<IActionResult> Requests(RequestFilter filter, int? open, CancellationToken token)
    {
        if (open is int id) return RedirectToAction(nameof(Conversation), new { id });
        return await ReadyPartnerAsync(token) is { } partner ? View(await lists.ListAsync(partner, filter, token)) : NotReady();
    }

    /// <summary>One request: its facts, its history and the messages. The group's messages count as read from here on.</summary>
    [HttpGet]
    public async Task<IActionResult> Conversation(int id, CancellationToken token)
    {
        if (await ReadyPartnerAsync(token) is not { } partner) return NotReady();
        ViewData["PortalPage"] = nameof(Requests);
        return await lists.PageAsync(partner, id, token) is { } page ? View(page) : NotFound();
    }

    [HttpGet]
    public async Task<IActionResult> Calendar(string? month, DateOnly? day, CancellationToken token) =>
        await ReadyPartnerAsync(token) is { } partner ? View(await calendar.MonthAsync(partner, month, day, token)) : NotReady();

    [HttpPost]
    public async Task<IActionResult> BlockDays(DateOnly? from, DateOnly? until, string? note, CancellationToken token)
    {
        if (!ModelState.IsValid || from is not { } first) return Refuse("Choose the day you want to block.");
        if (await hub.MineAsync(User.UserId(), token) is not { } partner) return NotFound();
        var done = "";
        var result = await hub.WriteAsync(partner.Id, User.UserId(), async row =>
        {
            (var answer, done) = await calendar.BlockAsync(row.Id, first, until, note, token);
            return answer;
        }, token);
        return Finish(result, done);
    }

    [HttpPost]
    public Task<IActionResult> OpenDay(DateOnly day, CancellationToken token) =>
        SaveAsync(partner => calendar.OpenAsync(partner.Id, day, token), "The day is open again.", token);

    /// <summary>Pausing hides the partner from new suggestions. Requests that already arrived can still be answered.</summary>
    [HttpPost]
    public Task<IActionResult> TakeRequests(bool on, CancellationToken token) => SaveAsync(partner =>
    {
        partner.AcceptGroups = on;
        return Task.FromResult(RoomResult.Ok);
    }, on ? "You are taking new requests again." : "New requests are paused.", token);

    // ---------- seats of a restaurant ----------

    [HttpGet]
    public async Task<IActionResult> Seats(CancellationToken token)
    {
        if (await ReadyPartnerAsync(token) is not { } partner) return NotReady();
        return await seats.PageAsync(partner, token) is { } page ? View(page) : NotFound();
    }

    [HttpPost]
    public Task<IActionResult> Seats(HubSeatsInput input, CancellationToken token) =>
        SaveAsync(partner => Task.FromResult(PartnerSeatService.Save(partner, input)), "Seats saved. Confirmed groups keep theirs.", token);

    [HttpPost]
    public Task<IActionResult> AddSeatWindow(HubSeatWindowInput input, CancellationToken token) =>
        SaveAsync(partner => seats.AddWindowAsync(partner, input, token), "Special time added. Confirmed groups keep their seats.", token);

    [HttpPost]
    public Task<IActionResult> RemoveSeatWindow(int id, CancellationToken token) =>
        SaveAsync(partner => seats.RemoveWindowAsync(partner, id, token), "Special time removed.", token);

    [HttpGet]
    public async Task<IActionResult> Notices(CancellationToken token, int page = 1) =>
        await ReadyPartnerAsync(token) is { } partner ? View(await notifications.PartnerPageAsync(User.UserId(), partner.Id, page, token)) : NotReady();

    /// <summary>Reads one notification and opens what it is about; without an id it reads all of this partner's notifications.</summary>
    [HttpPost]
    public async Task<IActionResult> ReadNotice(int? id, CancellationToken token)
    {
        if (await hub.MineAsync(User.UserId(), token) is not { } partner) return NotFound();
        if (id is null)
        {
            await notifications.ReadAllOfPartnerAsync(User.UserId(), partner.Id, token);
            return RedirectToAction(nameof(Notices));
        }
        return await notifications.ReadAsync(User.UserId(), id, token) && await notifications.LinkAsync(User.UserId(), id.Value, token) is { } link
            ? LocalRedirect(link) : NotFound();
    }

    /// <summary>The partner of the signed-in owner, once the first setup is done.</summary>
    private async Task<Models.Entities.Partner?> ReadyPartnerAsync(CancellationToken token)
    {
        var partner = await hub.MineAsync(User.UserId(), token);
        needsSetup = partner is not null && partner.PartnerType != "events" && partner.Status == "active" && partner.SetupStep != 5 && partner.SetupDoneAt is null;
        return needsSetup ? null : partner;
    }

    private bool needsSetup;
    private RedirectToActionResult NotReady() => needsSetup ? RedirectToAction(nameof(Setup)) : RedirectToAction("Index", "Partners");
}
