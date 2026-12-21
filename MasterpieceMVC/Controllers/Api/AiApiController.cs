using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers.Api;

/// <summary>AI writing features. C# builds and checks every fact; the AI only words them, with a template fallback.</summary>
[ApiController]
[Authorize]
[TypeFilter<ParticipantFilter>]
[Route("api/ai")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AiApiController(PlanBriefService briefs) : ControllerBase
{
    /// <summary>C10: the final-plan brief and share message. Joined members of a locked room only (404 otherwise).</summary>
    [HttpGet("rooms/{id:int}/plan-brief")]
    public async Task<ActionResult<PlanBriefDto>> PlanBrief(int id, CancellationToken token) =>
        await briefs.BriefAsync(id, User.UserId(), token) is { } brief ? brief : NotFound();
}
