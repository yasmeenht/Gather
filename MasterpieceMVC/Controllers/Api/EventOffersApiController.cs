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
public sealed class EventOffersApiController(EventOfferService offers) : ControllerBase
{
    [HttpPost("/api/rooms/{roomId:int}/brief")]
    public async Task<IActionResult> Brief(int roomId, CancellationToken token) =>
        Answer(await offers.SendBriefAsync(roomId, User.UserId(), token));

    [HttpGet("/api/rooms/{roomId:int}/offers")]
    public async Task<IActionResult> Offers(int roomId, CancellationToken token) =>
        await offers.GetAsync(roomId, User.UserId(), token) is { } result ? Ok(result) : NotFound();

    [HttpPost("/api/hub/{partnerId:int}/requests/{id:int}/offer")]
    public async Task<IActionResult> Offer(int partnerId, int id, EventOfferInput input, CancellationToken token) =>
        Answer(await offers.SaveOfferAsync(partnerId, id, User.UserId(), input, token));

    [HttpPost("/api/rooms/{roomId:int}/offers/{requestId:int}/accept")]
    public async Task<IActionResult> Accept(int roomId, int requestId, [FromQuery] int? version, CancellationToken token) =>
        Answer(await offers.AcceptAsync(roomId, requestId, User.UserId(), token, version));

    [HttpPost("/api/rooms/{roomId:int}/offers/{requestId:int}/change")]
    public async Task<IActionResult> Change(int roomId, int requestId, EventOfferChangeInput input, CancellationToken token) =>
        Answer(await offers.RequestChangeAsync(roomId, requestId, User.UserId(), input, token));

    [HttpGet("/api/hub/{partnerId:int}/service-cities")]
    public async Task<IActionResult> ServiceCities(int partnerId, CancellationToken token) =>
        await offers.GetCoverageAsync(partnerId, User.UserId(), token) is { } ids ? Ok(new { cityIds = ids }) : NotFound();

    [HttpPut("/api/hub/{partnerId:int}/service-cities")]
    public async Task<IActionResult> SaveServiceCities(int partnerId, ServiceCitiesInput input, CancellationToken token) =>
        Answer(await offers.SaveCoverageAsync(partnerId, User.UserId(), input.CityIds, token));

    public sealed record ServiceCitiesInput(IReadOnlyList<int>? CityIds);

    private IActionResult Answer(RoomResult result) => result.Outcome switch
    {
        RoomOutcome.Ok => NoContent(),
        RoomOutcome.NotFound => NotFound(),
        RoomOutcome.Forbidden => Problem(statusCode: 403, detail: result.Message),
        RoomOutcome.Conflict => Problem(statusCode: 409, detail: result.Message),
        _ => Problem(statusCode: 400, detail: result.Message)
    };
}
