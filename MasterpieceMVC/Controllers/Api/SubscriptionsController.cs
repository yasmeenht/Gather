using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers.Api;

[ApiController]
[Authorize]
[Route("api/partners/{partnerId:int}/subscription")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class SubscriptionsController(SubscriptionService subscriptions) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Mine(int partnerId, CancellationToken token) =>
        await subscriptions.MineAsync(partnerId, User.UserId(), token) is { } result ? Ok(result) : NotFound();

    [HttpPost]
    public async Task<IActionResult> RequestSubscription(int partnerId, [FromBody] SubscriptionRequest request, CancellationToken token)
    {
        var result = await subscriptions.RequestAsync(partnerId, User.UserId(), request.PlanCode, request.Reference, token);
        return result.Outcome switch
        {
            RoomOutcome.Ok => NoContent(),
            RoomOutcome.NotFound => NotFound(),
            RoomOutcome.Forbidden => Problem(statusCode: 403, detail: result.Message),
            RoomOutcome.Conflict => Problem(statusCode: 409, detail: result.Message),
            _ => Problem(statusCode: 400, detail: result.Message)
        };
    }

    public sealed record SubscriptionRequest(string? PlanCode, string? Reference);
}