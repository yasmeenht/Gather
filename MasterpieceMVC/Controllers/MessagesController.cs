using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Requests;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers;

/// <summary>Conversations between a group and a partner.</summary>
[Authorize]
public class MessagesController(ConversationService conversations) : Controller
{
    [HttpGet("/pages/messages/messages.html")]
    public async Task<IActionResult> Index(int? room, CancellationToken token) =>
        room.HasValue && !await conversations.IsJoinedAsync(room.Value, User.UserId(), token) ? NotFound() : View();
}
