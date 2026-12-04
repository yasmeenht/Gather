using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers.Api;

/// <summary>Room data for the page scripts, in the rooms.json shape.</summary>
[ApiController]
[Authorize]
[Route("api/rooms")]
public class RoomsApiController(RoomQueryService rooms) : ControllerBase
{
    /// <summary>The signed-in user's rooms (joined or invited), people and latest notifications.</summary>
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<RoomsPayloadDto> Get(CancellationToken cancellationToken) =>
        rooms.GetForUserAsync(User.UserId(), User.FullName(), cancellationToken);
}
