using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.ViewModels.Requests;
using MasterpieceMVC.Models.ViewModels.Rooms;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Email;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MasterpieceMVC.Controllers.Api;

/// <summary>Room data projected for the signed-in viewer.</summary>
[ApiController]
[Authorize]
// Admins manage rooms from the admin area; they never take part in one (D5).
[TypeFilter<ParticipantFilter>]
[Route("api/rooms")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class RoomsApiController(RoomQueryService rooms, RoomService roomService, PreferenceService preferences,
    RecommendationService recommendations, VotingService voting, FinalPlanService finalPlans, RequestService requests,
    PublicLinks links) : ControllerBase
{
    /// <summary>The signed-in user's rooms (joined or invited), people and latest notifications.</summary>
    [HttpGet]
    public Task<RoomsPayloadDto> Get(CancellationToken cancellationToken) =>
        rooms.GetForUserAsync(User.UserId(), User.FullName(), cancellationToken);

    /// <summary>
    /// What the join link shows before joining. No emails, no user ids.
    /// 204 when the code matches no room (an old link is expected, not an error).
    /// </summary>
    [HttpGet("invitation")]
    public async Task<ActionResult<JoinLinkDto>> Invitation([FromQuery] string? code, CancellationToken cancellationToken) =>
        await rooms.GetInvitationPreviewAsync(code ?? "", User.UserId(), cancellationToken) is { } preview
            ? preview
            : NoContent();

    /// <summary>Joined members of my other rooms, for the Invite page.</summary>
    [HttpGet("{id:int}/contacts")]
    public async Task<ActionResult<IReadOnlyList<PersonDto>>> Contacts(int id, CancellationToken cancellationToken) =>
        await rooms.GetContactsAsync(id, User.UserId(), cancellationToken) is { } contacts
            ? Ok(contacts)
            : NotFoundProblem();

    [HttpPost("join")]
    public async Task<IActionResult> Join(JoinRoomRequest request, CancellationToken token)
    {
        var userId = User.UserId();
        if (await rooms.GetInvitationPreviewAsync(request.Code, userId, token) is null)
            return NotFoundProblem();
        return Answer(await roomService.JoinAsync(request.Code, userId));
    }

    [HttpPost("{id:int}/accept")]
    public async Task<IActionResult> Accept(int id) =>
        Answer(await roomService.AcceptAsync(id, User.UserId()));

    [HttpPost("{id:int}/decline")]
    public async Task<IActionResult> Decline(int id) =>
        Answer(await roomService.DeclineAsync(id, User.UserId()));

    [HttpPost("{id:int}/rsvp")]
    public async Task<IActionResult> Rsvp(int id, EventRsvpRequest request, CancellationToken token) =>
        Answer(await roomService.RsvpAsync(id, User.UserId(), request.Response, token));

    [HttpPost("{id:int}/continue-without-pending")]
    public async Task<IActionResult> ContinueWithoutPending(int id, CancellationToken token) =>
        Answer(await roomService.ContinueWithoutPendingAsync(id, User.UserId(), token));

    [HttpPost("{id:int}/invite-email")]
    public async Task<IActionResult> InviteEmail(int id, InviteEmailRequest request) =>
        Answer(await roomService.InviteEmailAsync(id, User.UserId(), User.FirstName(), request.Email,
            links.Invitation(id), HttpContext.Connection.RemoteIpAddress, HttpContext.RequestAborted));

    [HttpPost("{id:int}/invite-user")]
    public async Task<IActionResult> InviteUser(int id, InviteUserRequest request) =>
        Answer(await roomService.InviteUserAsync(id, User.UserId(), User.FirstName(), request.UserId,
            HttpContext.Connection.RemoteIpAddress, HttpContext.RequestAborted));

    [HttpPost("{id:int}/members/{memberId:int}/remind")]
    public async Task<IActionResult> Remind(int id, int memberId, CancellationToken token) =>
        Answer(await roomService.RemindAsync(id, memberId, User.UserId(), token));

    [HttpPost("{id:int}/members/{memberId:int}/revoke")]
    public async Task<IActionResult> Revoke(int id, int memberId) =>
        Answer(await roomService.RevokeMemberAsync(id, User.UserId(), memberId, joinedMember: false));

    [HttpPost("{id:int}/members/{memberId:int}/remove")]
    public async Task<IActionResult> Remove(int id, int memberId) =>
        Answer(await roomService.RevokeMemberAsync(id, User.UserId(), memberId, joinedMember: true));

    [HttpPost("{id:int}/rotate-code")]
    public async Task<IActionResult> RotateCode(int id) =>
        Answer(await roomService.RotateCodeAsync(id, User.UserId()));

    [HttpPost("{id:int}/edit")]
    public async Task<IActionResult> Edit(int id, EditRoomRequest request) =>
        Answer(await roomService.EditAsync(id, User.UserId(), request));

    [HttpPost("{id:int}/meeting")]
    public async Task<IActionResult> Meeting(int id, MeetingRequest request) =>
        Answer(await roomService.SetMeetingAsync(id, User.UserId(), request));

    [HttpPost("{id:int}/meeting/jitsi")]
    public async Task<IActionResult> ScheduleJitsi(int id, JitsiMeetingRequest request) =>
        Answer(await roomService.ScheduleJitsiAsync(id, User.UserId(), request));

    [HttpGet("{id:int}/meeting/jitsi")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> JoinJitsi(int id, CancellationToken token)
    {
        var (status, url) = await roomService.JoinJitsiAsync(id, User.UserId(), token);
        return url is null ? Answer(status) : Ok(new { url = url.AbsoluteUri });
    }

    [HttpPost("{id:int}/meeting/clear")]
    public async Task<IActionResult> ClearMeeting(int id, RoomVersionRequest? request) =>
        Answer(await roomService.ClearMeetingAsync(id, User.UserId(), request?.Version));

    /// <summary>The questions for this room's type, my saved answers and how many have submitted.</summary>
    [HttpGet("{id:int}/preferences")]
    public async Task<ActionResult<PreferencesPayloadDto>> Preferences(int id, CancellationToken cancellationToken) =>
        await preferences.GetAsync(id, User.UserId(), cancellationToken) is { } payload
            ? payload
            : NotFoundProblem();

    /// <summary>Save my own preferences (draft, or submitted when Submit is true). Always the signed-in member.</summary>
    [HttpPut("{id:int}/preferences")]
    public async Task<IActionResult> SavePreferences(int id, PreferencesViewModel model, CancellationToken cancellationToken) =>
        Answer(await preferences.SaveAsync(id, User.UserId(), model, cancellationToken));

    /// <summary>The room's saved top 3 (the same three on every reload). Joined members only.</summary>
    [HttpGet("{id:int}/recommendations")]
    public async Task<ActionResult<RecommendationsPayloadDto>> Recommendations(int id, CancellationToken cancellationToken) =>
        await recommendations.GetAsync(id, User.UserId(), cancellationToken) is { } payload
            ? payload
            : NotFoundProblem();

    /// <summary>
    /// Manager action: { generate: true }. A saved shortlist is never replaced.
    /// </summary>
    [HttpPost("{id:int}/recommendations")]
    public async Task<IActionResult> GenerateRecommendations(
        int id, GenerateRecommendationsRequest? request, CancellationToken cancellationToken)
    {
        var (payload, fail) = await recommendations.GenerateAsync(id, User.UserId(), request, cancellationToken);
        return payload is not null ? Ok(payload) : Answer(fail ?? RoomResult.NotFound);
    }

    /// <summary>The latest voting round. Sealed while open: who voted and my own choice only.</summary>
    [HttpGet("{id:int}/voting")]
    public async Task<ActionResult<VotingStatusDto>> Voting(int id, CancellationToken cancellationToken) =>
        await voting.GetAsync(id, User.UserId(), cancellationToken) is { } status
            ? status
            : NotFoundProblem();

    [HttpPost("{id:int}/voting/open")]
    public async Task<IActionResult> OpenVoting(int id, CancellationToken cancellationToken) =>
        Answer(await voting.OpenAsync(id, User.UserId(), User.FirstName(), cancellationToken));

    /// <summary>My vote. The voter is always the signed-in member, never an id from the body.</summary>
    [HttpPost("{id:int}/voting/cast")]
    public async Task<IActionResult> CastVote(int id, CastVoteRequest request, CancellationToken cancellationToken) =>
        Answer(await voting.CastAsync(id, User.UserId(), request.RecommendationId, cancellationToken, request.Round));

    [HttpPost("{id:int}/voting/revote")]
    public async Task<IActionResult> Revote(int id, CancellationToken cancellationToken) =>
        Answer(await voting.RevoteAsync(id, User.UserId(), cancellationToken));

    [HttpPost("{id:int}/voting/reset")]
    public async Task<IActionResult> ResetVoting(int id, CancellationToken cancellationToken) =>
        Answer(await voting.ResetAsync(id, User.UserId(), cancellationToken));

    [HttpPost("{id:int}/voting/recover-unavailable")]
    public async Task<IActionResult> RecoverUnavailable(int id, CancellationToken token) =>
        Answer(await voting.ResetAsync(id, User.UserId(), token, recoverUnavailable: true));

    [HttpGet("{roomId:int}/requests")]
    public async Task<IActionResult> Reservations(int roomId, CancellationToken token) =>
        await requests.ForRoomAsync(roomId, User.UserId(), token) is { } result ? Ok(result) : NotFoundProblem();

    [HttpPost("{roomId:int}/requests/{requestId:int}/withdraw")]
    public async Task<IActionResult> WithdrawReservation(int roomId, int requestId, CancellationToken token) =>
        Answer(await requests.WithdrawAsync(roomId, requestId, User.UserId(), token));

    [HttpPost("{roomId:int}/requests")]
    public async Task<IActionResult> Reserve(int roomId, ReservationInput input, CancellationToken token) =>
        Answer(await requests.CreateAsync(roomId, User.UserId(), input, token));

    [HttpPost("{id:int}/final/lock")]
    public async Task<IActionResult> LockPlan(int id, LockPlanRequest request, CancellationToken cancellationToken) =>
        Answer(await finalPlans.LockAsync(id, User.UserId(), request, cancellationToken));

    [HttpPost("{id:int}/final/complete")]
    public async Task<IActionResult> CompletePlan(int id, CancellationToken cancellationToken) =>
        Answer(await finalPlans.CompleteAsync(id, User.UserId(), cancellationToken));

    /// <summary>204 when it worked; otherwise a problem answer whose detail the page shows.</summary>
    private IActionResult Answer(RoomResult result) => result.Outcome switch
    {
        RoomOutcome.Ok => NoContent(),
        RoomOutcome.NotFound => NotFoundProblem(),
        RoomOutcome.Forbidden => Problem(statusCode: StatusCodes.Status403Forbidden, detail: result.Message),
        RoomOutcome.Throttled => Problem(statusCode: StatusCodes.Status429TooManyRequests, detail: result.Message),
        RoomOutcome.Conflict => Problem(statusCode: StatusCodes.Status409Conflict, detail: result.Message),
        _ => Problem(statusCode: StatusCodes.Status400BadRequest, detail: result.Message)
    };

    // A body keeps the error page middleware from swapping in the HTML 404 page.
    private ObjectResult NotFoundProblem() =>
        Problem(statusCode: StatusCodes.Status404NotFound, detail: "We couldn’t find that room.");
}
