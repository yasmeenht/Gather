using MasterpieceMVC.Models.ViewModels.Requests;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers.Api;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ConversationsApiController(ConversationService conversations) : ControllerBase
{
    [HttpGet("/api/rooms/{roomId:int}/threads")]
    [HttpGet("/api/rooms/threads")]
    public async Task<IActionResult> Threads(int? roomId, CancellationToken token) =>
        await conversations.ThreadsAsync(roomId, User.UserId(), token) is { } threads ? Ok(threads) : NotFound();

    [HttpGet("/api/requests/{requestId:int}/messages")]
    public async Task<IActionResult> Messages(int requestId, CancellationToken token) =>
        await conversations.OpenAsync(requestId, User.UserId(), token) is { } thread ? Ok(thread) : NotFound();

    [HttpPost("/api/requests/{requestId:int}/messages")]
    public async Task<IActionResult> Send(int requestId, MessageInput input, CancellationToken token)
    {
        var result = await conversations.SendAsync(requestId, User.UserId(), input.Body, token);
        return result.Outcome switch
        {
            RoomOutcome.Ok => NoContent(),
            RoomOutcome.NotFound => NotFound(),
            _ => Problem(statusCode: 400, detail: result.Message)
        };
    }
}
