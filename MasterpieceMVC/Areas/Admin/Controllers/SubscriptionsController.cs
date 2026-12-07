using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Areas.Admin.Controllers;

[Route("admin/api/subscriptions")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class SubscriptionsController(SubscriptionService subscriptions) : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken token) => Ok(await subscriptions.ListAsync(token));

    [HttpPost("{id:int}/activate")]
    public async Task<IActionResult> Activate(int id, CancellationToken token)
    {
        try
        {
            return Answer(await subscriptions.ActivateAsync(id, User.UserId(), token));
        }
        catch (NotImplementedException)
        {
            return Problem(statusCode: 501, detail: "Subscription activation is not implemented yet.");
        }
    }

    [HttpPost("{id:int}/reject")]
    public async Task<IActionResult> Reject(int id, [FromBody] Rejection? request, CancellationToken token) =>
        Answer(await subscriptions.RejectAsync(id, User.UserId(), request?.Reason, token));

    private IActionResult Answer(RoomResult result) => result.Outcome switch
    {
        RoomOutcome.Ok => NoContent(),
        RoomOutcome.NotFound => NotFound(),
        RoomOutcome.Conflict => Problem(statusCode: 409, detail: result.Message),
        _ => Problem(statusCode: 400, detail: result.Message)
    };

    public sealed record Rejection(string? Reason);
}