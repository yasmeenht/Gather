using System.Text.RegularExpressions;
using MasterpieceMVC.Data;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Rooms;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Email;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Controllers;

/// <summary>Gather rooms: list, create, open, join and invite.</summary>
[Authorize]
[TypeFilter<ParticipantFilter>]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class RoomsController(GatherDbContext db, RoomQueryService roomQuery, RoomService roomService,
    RoomsPageService page, PublicLinks links) : RoomPageController
{
    // ---------- list ----------

    [HttpGet]
    public async Task<IActionResult> Index(string? filter, CancellationToken token, int show = RoomsPageService.RoomsPerPage) =>
        View(await page.ListAsync(User.UserId(), User.FullName(), filter, token, show));

    // ---------- create ----------

    /// <summary>type is set when someone comes from a card, for example "Plan a trip".</summary>
    [HttpGet]
    public IActionResult Create(string? type)
    {
        var today = PartnerVisibility.AmmanToday();
        return View(new CreateRoomViewModel
        {
            GatherType = CreateRoomOptions.IsType(type) ? type! : "restaurant",
            StartDate = today,
            EndDate = today.AddDays(7)
        });
    }

    /// <summary>"Describe your plan": reads one sentence and shows the form again with what it found. Nothing is saved.</summary>
    [HttpPost]
    public async Task<IActionResult> Describe(CreateRoomViewModel model, string? sentence, [FromServices] PlanSentenceReader reader, CancellationToken token)
    {
        // Half a form is fine here. Without this line the page would show the posted values instead of the new ones.
        ModelState.Clear();
        if (string.IsNullOrWhiteSpace(sentence))
        {
            ViewData["DescribeMessage"] = "Write a sentence first.";
        }
        else
        {
            var read = await reader.ReadAsync(sentence, User.UserId(), token);
            ViewData["DescribeMessage"] = CreateRoomOptions.Fill(model, read);
        }
        return View(nameof(Create), model);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateRoomViewModel model)
    {
        var userId = User.UserId();
        int? cityId = null;
        int? occasionId = null;

        // Trips keep Region (null = anywhere) and need no city. Every other type needs a real city.
        if (model.GatherType == "tourism")
        {
            model.City = null;
        }
        else
        {
            model.Region = null;
            cityId = await db.Cities.Where(city => city.Name == model.City).Select(city => (int?)city.Id).FirstOrDefaultAsync();
            if (cityId is null) ModelState.AddModelError(nameof(model.City), "Choose a city from the list.");
        }

        if (model.GatherType == "other")
        {
            occasionId = await db.Tags.Where(tag => tag.Kind == "occasion" && tag.Name == model.Occasion)
                .Select(tag => (int?)tag.Id).FirstOrDefaultAsync();
            if (occasionId is null) ModelState.AddModelError(nameof(model.Occasion), "Choose an occasion from the list.");
        }
        else
        {
            // Not an event: these must stay empty (CK_rooms_event_brief).
            model.Occasion = null;
            model.EventBudget = null;
            model.GuestCount = null;
            model.EventTime = null;
            model.PlanningStage = null;
            model.Support = null;
        }

        // The page opens again on its first step with everything the person typed.
        if (!ModelState.IsValid) return View(model);

        var room = new Room
        {
            JoinCode = JoinCode.New(),
            Name = model.Name.Trim(),
            GatherType = model.GatherType,
            Note = string.IsNullOrWhiteSpace(model.Note) ? null : model.Note.Trim(),
            CoverColor = model.CoverColor,
            CityId = cityId,
            Region = model.Region,
            Area = string.IsNullOrWhiteSpace(model.Area) ? null : model.Area.Trim(),
            StartDate = model.StartDate!.Value,
            EndDate = model.EndDate!.Value,
            Stage = "setup",
            WantsGuide = model.GatherType == "tourism",
            YoungestAge = model.GatherType == "activity" ? model.YoungestAge : null,
            OccasionId = occasionId,
            EventBudget = model.EventBudget,
            GuestCount = model.GuestCount,
            EventTime = model.EventTime,
            PlanningStage = model.PlanningStage,
            Support = model.Support
        };

        var created = await roomService.CreateAsync(room, userId);
        if (created.Outcome == RoomOutcome.Conflict)
        {
            ModelState.AddModelError(nameof(model.Name), created.Message!);
            return View(model);
        }
        if (created.Outcome != RoomOutcome.Ok) return Forbid();

        // Post/Redirect/Get: F5 on the Invite page won't create a second room.
        // An event has no group to invite yet: its customer first chooses who organises it.
        return room.GatherType == "other" ? RedirectToAction("Index", "EventOffers", new { id = room.Id }) : RedirectToAction(nameof(Invite), new { id = room.Id });
    }

    // ---------- one room ----------

    [HttpGet]
    public async Task<IActionResult> Details(int? id, CancellationToken token)
    {
        if (id is null) return RedirectToAction(nameof(Index));

        var item = await FindAsync(id.Value, token);
        if (item is PendingRoomDto invitation) return View("Invitation", page.Invitation(invitation));
        if (item is not RoomDto room)
        {
            // The same friendly 404 whether the room never existed or the invitation no longer works.
            Response.StatusCode = StatusCodes.Status404NotFound;
            return View("Unavailable");
        }
        if (room.AdminStatus == "Suspended") return View("Suspended");

        var model = await page.DetailsAsync(room, User.UserId(), token);
        if (room.JoinCode is not null) model.JoinLink = JoinLink(room.JoinCode);
        return View(model);
    }

    /// <summary>The page behind the room's join link.</summary>
    [HttpGet]
    public async Task<IActionResult> Join(string? code, CancellationToken token)
    {
        if (string.IsNullOrEmpty(code)) return RedirectToAction(nameof(Index));

        var preview = await roomQuery.GetInvitationPreviewAsync(code, User.UserId(), token);
        if (preview is null) return View("InvitationGone");

        var item = await FindAsync(int.Parse(preview.Id), token);
        // Already in this room: open it instead of the invitation.
        if (item is RoomDto) return RedirectToAction(nameof(Details), new { id = preview.Id });

        var model = item is PendingRoomDto invitation ? page.Invitation(invitation) : page.Invitation(preview);
        model.JoinCode = code;
        return View("Invitation", model);
    }

    [HttpPost, ActionName("Join")]
    public async Task<IActionResult> JoinRoom(string code, CancellationToken token)
    {
        var preview = await roomQuery.GetInvitationPreviewAsync(code ?? "", User.UserId(), token);
        if (preview is null) return View("InvitationGone");
        return AfterJoining(int.Parse(preview.Id), await roomService.JoinAsync(code!, User.UserId()));
    }

    /// <summary>Accept my own invitation.</summary>
    [HttpPost]
    public async Task<IActionResult> Accept(int id) =>
        AfterJoining(id, await roomService.AcceptAsync(id, User.UserId()));

    [HttpPost]
    public async Task<IActionResult> Decline(int id)
    {
        var result = await roomService.DeclineAsync(id, User.UserId());
        return Finish(result, result.Outcome == RoomOutcome.Ok
            ? RedirectToAction(nameof(Index))
            : RedirectToAction(nameof(Details), new { id }));
    }

    /// <summary>An event guest answers "going" or "not_going", on the room page or on the final plan.</summary>
    [HttpPost]
    public async Task<IActionResult> Rsvp(int id, EventRsvpRequest answer, string? returnTo, CancellationToken token)
    {
        if (!ModelState.IsValid) return BadRequest();
        var result = await roomService.RsvpAsync(id, User.UserId(), answer.Response, token);
        TempData["RsvpMessage"] = result.Outcome == RoomOutcome.Ok ? "RSVP saved." : result.Message;
        if (result.Outcome is RoomOutcome.Invalid or RoomOutcome.Conflict) result = RoomResult.Ok;
        return Finish(result, returnTo == "final"
            ? Redirect(PageLinks.FinalPlan(id.ToString()))
            : RedirectToAction(nameof(Details), new { id }));
    }

    /// <summary>Reminds one member. "sent" holds the members already reminded on this page.</summary>
    [HttpPost]
    public async Task<IActionResult> Remind(int id, int memberId, int[] sent, CancellationToken token)
    {
        var result = await roomService.RemindAsync(id, memberId, User.UserId(), token);
        if (result.Outcome == RoomOutcome.Ok)
        {
            ShowToast("Reminder sent");
            sent = [.. sent, memberId];
        }
        TempData["Reminded"] = sent;
        return Finish(result, RedirectToAction(nameof(Details), new { id }));
    }

    // ---------- after a cancelled plan ----------

    /// <summary>The page where the manager checks the dates before the group plans again.</summary>
    [HttpGet]
    public async Task<IActionResult> PlanAgain(int id, [FromServices] ReplanService replan, CancellationToken token)
    {
        if (await FindAsync(id, token) is not RoomDto room) return NotFound();
        if (!PlanPageService.IsManager(room)) return StatusCode(StatusCodes.Status403Forbidden);
        return await replan.FormAsync(id, User.UserId(), token) is { } form ? View(form) : RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> PlanAgain(int id, ReplanViewModel input, [FromServices] ReplanService replan, CancellationToken token)
    {
        var isEvent = (await replan.FormAsync(id, User.UserId(), token))?.GatherType == "other";
        var (result, created) = await replan.StartAsync(id, User.UserId(), input, token);
        if (result.Outcome == RoomOutcome.Invalid && await replan.FormAsync(id, User.UserId(), token) is { } form)
        {
            // Show the same page with what the manager typed.
            (form.Name, form.StartDate, form.EndDate, form.YoungestAge) = (input.Name, input.StartDate, input.EndDate, input.YoungestAge);
            ModelState.Clear();
            ModelState.AddModelError("", result.Message!);
            return View(form);
        }
        if (created is not null) ShowToast("You can plan again");
        if (created is not null && isEvent) return RedirectToAction("Index", "EventOffers", new { id = created });
        return Finish(result, RedirectToAction(nameof(Details), new { id = created ?? id }));
    }

    /// <summary>The manager says how old the youngest person is, until the top 3 is found.</summary>
    [HttpPost]
    public async Task<IActionResult> YoungestAge(int id, byte? age)
    {
        var result = ModelState.IsValid ? await roomService.SetYoungestAgeAsync(id, User.UserId(), age) : RoomResult.Invalid("Enter an age from 0 to 99.");
        if (result.Outcome == RoomOutcome.Ok) ShowToast("Saved");
        return Finish(result, RedirectToAction(nameof(Details), new { id }));
    }

    // ---------- online meeting ----------

    /// <summary>The "Schedule a meeting" dialog.</summary>
    [HttpGet]
    public async Task<IActionResult> Meeting(int id, CancellationToken token)
    {
        if (await FindAsync(id, token) is not RoomDto room) return NotFound();
        if (!PlanPageService.IsManager(room)) return StatusCode(StatusCodes.Status403Forbidden);

        var meeting = room.Meet;
        var amman = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "UTC", "Asia/Amman");
        var usesJitsi = meeting.CanScheduleJitsi && (meeting.Managed || !meeting.On);
        return PartialView("_Meeting", new MeetingViewModel
        {
            RoomId = id,
            Date = meeting.DateIso is null ? DateOnly.FromDateTime(amman) : DateOnly.Parse(meeting.DateIso),
            Time = TimeOnly.Parse(meeting.Time24 ?? "20:30"),
            Provider = usesJitsi ? "jitsi" : "external",
            Link = meeting.Managed || meeting.Link?.Contains("meet.gather.app") == true ? "" : meeting.Link,
            Version = room.Version,
            CanUseJitsi = meeting.CanScheduleJitsi,
            Exists = meeting.On
        });
    }

    [HttpPost]
    public async Task<IActionResult> Meeting(int id, MeetingViewModel model, CancellationToken token)
    {
        if (await FindAsync(id, token) is not RoomDto room) return NotFound();
        if (!PlanPageService.IsManager(room)) return StatusCode(StatusCodes.Status403Forbidden);

        model.RoomId = id;
        if (!ModelState.IsValid) return PartialView("_Meeting", model);

        var at = model.Date!.Value.ToDateTime(model.Time!.Value);
        var result = model.Provider == "jitsi"
            ? await roomService.ScheduleJitsiAsync(id, User.UserId(), new JitsiMeetingRequest(at, model.Version))
            : await roomService.SetMeetingAsync(id, User.UserId(), new MeetingRequest(at, model.Link!.Trim(), model.Version));
        return AfterMeetingChange(id, model, result, "Meeting saved to the room");
    }

    [HttpPost]
    public async Task<IActionResult> CancelMeeting(int id, MeetingViewModel model)
    {
        model.RoomId = id;
        ModelState.Clear();
        var result = await roomService.ClearMeetingAsync(id, User.UserId(), model.Version);
        return AfterMeetingChange(id, model, result, "Meeting canceled");
    }

    /// <summary>The dialog with the Jitsi call. A refusal is a short text the page shows as a message.</summary>
    [HttpGet]
    public async Task<IActionResult> Call(int id, CancellationToken token)
    {
        var (result, url) = await roomService.JoinJitsiAsync(id, User.UserId(), token);
        if (url is not null) return PartialView("_Call", url);
        if (result.Outcome == RoomOutcome.NotFound) return NotFound();
        Response.StatusCode = StatusCodes.Status400BadRequest;
        return Content(result.Message ?? "This Jitsi meeting is unavailable. Refresh the room or sign in again.");
    }

    // ---------- invite ----------

    [HttpGet]
    public async Task<IActionResult> Invite(int id, CancellationToken token)
    {
        if (await FindAsync(id, token) is not RoomDto room || room.Members.Any(member => member.Id == "me" && member.Guest))
            return NotFound();
        if (room.Type == "other" && room.Stage is not ("final" or "done")) return RedirectToAction("Index", "EventOffers", new { id });
        var joinLink = room.JoinCode is null ? "" : JoinLink(room.JoinCode);
        return View(await page.InviteAsync(room, User.UserId(), joinLink, token));
    }

    /// <summary>Invites a contact (the button next to a name), or the name or email the manager typed.</summary>
    [HttpPost]
    public async Task<IActionResult> Invite(int id, string? search, int? userId, CancellationToken token)
    {
        var contacts = await roomQuery.GetContactsAsync(id, User.UserId(), token);
        if (contacts is null) return NotFound();

        var text = (search ?? "").Trim();
        var matching = userId is not null
            ? contacts.Where(contact => contact.Id == "u" + userId).ToList()
            : contacts.Where(contact => contact.Name.Equals(text, StringComparison.OrdinalIgnoreCase)).ToList();

        if (userId is null && text == "") return AfterInvite(id, "Enter a name or email first.", failed: true);
        if (matching.Count > 1)
            return AfterInvite(id, "More than one user has that name. Choose a contact below or enter their email.", failed: true);
        if (matching.Count == 1)
        {
            var contact = matching[0];
            var room = (RoomDto?)await FindAsync(id, token);
            if (room!.Members.Any(member => member.Id == contact.Id))
                return AfterInvite(id, $"{contact.Name} is already in this room or invited.");
            var invited = await roomService.InviteUserAsync(id, User.UserId(), User.FirstName(), int.Parse(contact.Id[1..]),
                HttpContext.Connection.RemoteIpAddress, token);
            return AfterInvite(id, invited, $"{contact.Name} added as a pending invitation.");
        }

        if (!Regex.IsMatch(text, @"^[^\s@]+@[^\s@]+\.[^\s@]+$"))
            return AfterInvite(id, "Choose a matching contact below, or enter a valid email address.", failed: true);
        if (text.Length > 254) return AfterInvite(id, "That email address is too long.", failed: true);
        var result = await roomService.InviteEmailAsync(id, User.UserId(), User.FirstName(), text.ToLowerInvariant(),
            links.Invitation(id), HttpContext.Connection.RemoteIpAddress, token);
        return AfterInvite(id, result, "Invitation sent. It will be waiting when they sign in.");
    }

    [HttpPost]
    public async Task<IActionResult> CancelInvite(int id, int memberId) =>
        AfterInvite(id, await roomService.RevokeMemberAsync(id, User.UserId(), memberId, joinedMember: false), "Invitation cancelled.");

    [HttpPost]
    public async Task<IActionResult> RemoveMember(int id, int memberId) =>
        AfterInvite(id, await roomService.RevokeMemberAsync(id, User.UserId(), memberId, joinedMember: true), "Removed from this Gather.");

    [HttpPost]
    public async Task<IActionResult> ContinueWithoutPending(int id, CancellationToken token) =>
        AfterInvite(id, await roomService.ContinueWithoutPendingAsync(id, User.UserId(), token),
            "Pending invitations cancelled. The group can plan with everyone who joined.");

    // ---------- helpers ----------

    private Task<RoomListItem?> FindAsync(int id, CancellationToken token) =>
        page.FindAsync(id.ToString(), User.UserId(), User.FullName(), token);

    private string JoinLink(string code) => $"{Request.Scheme}://{Request.Host}{PageLinks.Join(code)}";

    /// <summary>The room moved on, or the invitation was cancelled while the page was open: a friendly page says so.</summary>
    private IActionResult AfterJoining(int id, RoomResult result)
    {
        if (result.Outcome is RoomOutcome.Invalid or RoomOutcome.NotFound) return View("InvitationGone");
        if (result.Outcome == RoomOutcome.Ok) TempData["JustJoined"] = true;
        return Finish(result, RedirectToAction(nameof(Details), new { id }));
    }

    private IActionResult AfterMeetingChange(int id, MeetingViewModel model, RoomResult result, string success)
    {
        if (result.Outcome is RoomOutcome.Invalid or RoomOutcome.Conflict)
        {
            ModelState.AddModelError("", result.Message ?? "Meeting could not be saved. Please try again.");
            return PartialView("_Meeting", model);
        }
        if (result.Outcome == RoomOutcome.Ok) ShowToast(success);
        return Finish(result, RedirectToAction(nameof(Details), new { id }));
    }

    private IActionResult AfterInvite(int id, RoomResult result, string success)
    {
        if (result.Outcome == RoomOutcome.NotFound) return NotFound();
        if (result.Outcome == RoomOutcome.Forbidden) return StatusCode(StatusCodes.Status403Forbidden);
        if (result.Outcome == RoomOutcome.Ok) return AfterInvite(id, success);
        // The limit protects people from too many emails. The room link still works.
        var message = result.Outcome == RoomOutcome.Throttled
            ? "You’ve reached the invitation limit for now, so this one was not sent. Try again in about an hour, or share the room link instead."
            : result.Message ?? "The invitation could not be saved. Please try again.";
        return AfterInvite(id, message, failed: true);
    }

    private RedirectToActionResult AfterInvite(int id, string message, bool failed = false)
    {
        TempData["InviteMessage"] = message;
        TempData["InviteFailed"] = failed;
        return RedirectToAction(nameof(Invite), new { id });
    }
}
