using MasterpieceMVC.Models.ViewModels.Messages;
using MasterpieceMVC.Models.ViewModels.Requests;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>Conversations between a group and a partner.</summary>
[Authorize]
[TypeFilter<ParticipantFilter>]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class MessagesController(ConversationService conversations) : Controller
{
    /// <summary>All my conversations, or those of one room. "request" is the open one; the newest is the default.</summary>
    [HttpGet]
    public async Task<IActionResult> Index(int? id, int? request, CancellationToken token)
    {
        if (request is { } studio && await conversations.HasStudioAsync(studio, token)) return RedirectToAction("Index", "Studio", new { id = studio });
        var model = await BuildAsync(id, request, token);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Reply(int? id, int request, MessageInput input, CancellationToken token)
    {
        if (ModelState.IsValid)
        {
            var result = await conversations.SendAsync(request, User.UserId(), input.Body, token);
            if (result.Outcome == RoomOutcome.NotFound) return NotFound();
            if (result.Outcome == RoomOutcome.Ok) return RedirectToAction(nameof(Index), new { id, request });
            ModelState.AddModelError("", result.Message!);
        }

        var model = await BuildAsync(id, request, token);
        if (model is null) return NotFound();
        model.Reply = input.Body;
        return View("Index", model);
    }

    private async Task<MessagesViewModel?> BuildAsync(int? roomId, int? requestId, CancellationToken token)
    {
        var threads = await conversations.ThreadsAsync(roomId, User.UserId(), token);
        if (threads is null) return null;

        var current = threads.FirstOrDefault(thread => thread.Id == requestId) ?? threads.FirstOrDefault();
        return new MessagesViewModel
        {
            RoomId = roomId,
            Threads = threads,
            Current = current,
            Conversation = current is null ? null : await conversations.OpenAsync(current.Id, User.UserId(), token)
        };
    }
}
