using MasterpieceMVC.Services.Partners;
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
public class AiApiController(PlanBriefService briefs, CompromiseService compromise, PlanSentenceReader sentences,
    WishReader wishes, AiQuota quota) : ControllerBase
{
    /// <summary>C10: the final-plan brief and share message. Joined members of a locked room only (404 otherwise).</summary>
    [HttpGet("rooms/{id:int}/plan-brief")]
    public async Task<ActionResult<PlanBriefDto>> PlanBrief(int id, CancellationToken token) =>
        await briefs.BriefAsync(id, User.UserId(), token) is { } brief ? brief : NotFound();

    /// <summary>C09: compromise options when the group is stuck. Manager only (404 non-members, 403 other members).</summary>
    [HttpGet("rooms/{id:int}/compromise")]
    public async Task<ActionResult<CompromiseDto>> Compromise(int id, CancellationToken token)
    {
        if (!quota.TryTake(User.UserId(), "compromise", AiQuota.CompromisePerHour)) return TooMany();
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

    /// <summary>Q1: how the AI reads a wish, before the member submits. Labels are null when AI is off, fails or the hourly limit is reached.</summary>
    [HttpPost("wish-preview")]
    public async Task<ActionResult<WishPreviewDto>> WishPreview(PlanSentenceInput input, CancellationToken token)
    {
        var text = (input.Text ?? "").Trim();
        if (text.Length is 0 or > 300 || !quota.TryTake(User.UserId(), "wish-preview", AiQuota.WishPreviewPerHour))
            return new WishPreviewDto(null);
        return new WishPreviewDto(await wishes.ReadAsync(text, token));
    }

    /// <summary>Q3: a short story of a completed gathering. Joined members only (404 otherwise).</summary>
    [HttpGet("albums/{id:int}/recap")]
    public async Task<ActionResult<MemoryRecapDto>> Recap(int id, [FromServices] MemoryRecapWriter recaps, CancellationToken token) =>
        await recaps.RecapAsync(id, User.UserId(), token) is { } recap ? recap : NotFound();

    /// <summary>Q4: fairness of the saved options. Manager only (404 non-members, 403 members). No names.</summary>
    [HttpGet("rooms/{id:int}/fairness")]
    public async Task<ActionResult<FairnessDto>> Fairness(int id, [FromServices] FairnessService fairness, CancellationToken token)
    {
        if (!quota.TryTake(User.UserId(), "fairness", AiQuota.FairnessPerHour)) return TooMany();
        var (access, result) = await fairness.ForManagerAsync(id, User.UserId(), token);
        return access switch
        {
            CompromiseService.Access.NotFound => NotFound(),
            CompromiseService.Access.Forbidden => Forbid(),
            _ => result!
        };
    }

    /// <summary>Over the hourly limit: 429 with a message the panels can show. The pages hide the panel.</summary>
    private ObjectResult TooMany() =>
        Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many requests",
            detail: "This panel was opened many times in the last hour. Try again later.");

    /// <summary>Q10 describe-it search is deferred from release (product decision, checkpoint 8): the endpoint answers 404.
    /// The service and its tests are kept; set this to true to bring it back together with the Town box.</summary>
    public const bool DescribeSearchEnabled = false;

    [HttpPost("describe-search")]
    public async Task<ActionResult<DescribeSearchDto>> DescribeSearch(DescribeSearchInput input,
        [FromServices] MasterpieceMVC.Services.Partners.DescribeSearch search, CancellationToken token) =>
        DescribeSearchEnabled ? await search.SearchAsync(input.Text ?? "", User.UserId(), token) : NotFound();
}

/// <summary>Q1 answer: part → high, medium or dont_care, already checked by WishLabels.Parse.</summary>
public sealed record WishPreviewDto(IReadOnlyDictionary<string, string>? Labels);
