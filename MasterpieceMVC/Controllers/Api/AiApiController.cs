using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Matching;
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
public class AiApiController(PlanBriefService briefs, CompromiseService compromise, PlanSentenceReader sentences) : ControllerBase
{
    /// <summary>C10: the final-plan brief and share message. Joined members of a locked room only (404 otherwise).</summary>
    [HttpGet("rooms/{id:int}/plan-brief")]
    public async Task<ActionResult<PlanBriefDto>> PlanBrief(int id, CancellationToken token) =>
        await briefs.BriefAsync(id, User.UserId(), token) is { } brief ? brief : NotFound();

    /// <summary>C09: compromise options when the group is stuck. Manager only (404 non-members, 403 other members).</summary>
    [HttpGet("rooms/{id:int}/compromise")]
    public async Task<ActionResult<CompromiseDto>> Compromise(int id, CancellationToken token)
    {
        var (access, result) = await compromise.ForManagerAsync(id, User.UserId(), token);
        return access switch
        {
            CompromiseService.Access.NotFound => NotFound(),
            CompromiseService.Access.Forbidden => Forbid(),
            _ => result!
        };
    }

    /// <summary>C07: a plan sentence → Create form fields. Prefill only; it never creates a room.</summary>
    [HttpPost("plan-sentence")]
    public async Task<ActionResult<PlanSentenceDto>> PlanSentence(PlanSentenceInput input, CancellationToken token) =>
        await sentences.ReadAsync(input.Text ?? "", User.UserId(), token);
}
