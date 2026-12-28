using MasterpieceMVC.Services.Accounts;
using System.Net;
using System.Net.Mail;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Email;
using MasterpieceMVC.Services.Admin;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Rooms;

public enum RoomOutcome { Ok, NotFound, Forbidden, Invalid, Conflict, Throttled }

/// <summary>What a room action did: Ok, or why not, with a message the page can show.</summary>
public sealed record RoomResult(RoomOutcome Outcome, string? Message = null)
{
    public static readonly RoomResult Ok = new(RoomOutcome.Ok);
    public static readonly RoomResult NotFound = new(RoomOutcome.NotFound);
    public static RoomResult Forbidden(string message = "Only the room manager can do that.") => new(RoomOutcome.Forbidden, message);
    public static RoomResult Invalid(string message) => new(RoomOutcome.Invalid, message);
    public static RoomResult Conflict(string message) => new(RoomOutcome.Conflict, message);
}

/// <summary>
/// The rules for membership, invitations and room settings. The caller passes the signed-in user's id
/// (always from the cookie); non-members get NotFound, members who aren't the manager get Forbidden.
/// </summary>
public class RoomService(GatherDbContext db, RoomQueryService query, IEmailSender email, ILogger<RoomService> logger, MailQuota? quota = null, JitsiMeetings? jitsi = null)
{
    private static readonly TimeZoneInfo Amman = TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman");
    private static readonly string[] OpenStages = ["setup", "prefs"];

    private const string AlreadyIn = "That person is already in this room.";
    private const string SuspendedMessage = "This room is suspended while an admin reviews it, so it can’t be changed right now.";
    private const string InviteAgain = "Ask the manager to invite you again.";
    private const string ClosedMessage = "This room has moved past joining. Ask the manager to start a new Gather.";
    private const string ChangedMessage = "Someone else changed this room. Reload and try again.";

    private static readonly RoomResult NotPersonal =
        RoomResult.Forbidden("Gathers are planned with a personal account, not with an administrator or business account.");

    public async Task<RoomResult> CreateAsync(Room room, int userId)
    {
        if (!await AccountRoles.MayPlanAsync(db, userId)) return NotPersonal;

        // One host at a time: a double click, or the same form in two tabs, waits here and then finds the first Gather.
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.SqlQuery<int>($"SELECT id AS [Value] FROM users WITH (UPDLOCK, ROWLOCK) WHERE id = {userId}").ToListAsync();
        if (await SameNameAsync(userId, room.Name) is { } first)
        {
            if (first.CreatedAt < DateTime.UtcNow.AddMinutes(-2) || first.GatherType != room.GatherType || first.StartDate != room.StartDate || first.EndDate != room.EndDate)
                return RoomResult.Conflict(NameTaken(first.Name));
            room.Id = first.Id;   // the same form was sent twice: both open the one Gather
            return RoomResult.Ok;
        }

        room.CreatedBy = userId;
        room.RoomMembers.Add(new RoomMember
        {
            UserId = userId, Role = "manager", Status = "joined", JoinedAt = DateTime.UtcNow
        });
        db.Rooms.Add(room);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return RoomResult.Ok;
    }

    /// <summary>The open Gathers of one host have different names, so a list or a notification never shows two that look the same. A finished name is free again.</summary>
    private Task<Room?> SameNameAsync(int hostId, string name, int except = 0) => SameNameAsync(db, hostId, name, except);

    internal static Task<Room?> SameNameAsync(GatherDbContext db, int hostId, string name, int except = 0)
    {
        var wanted = name.Trim().ToLower();
        return db.Rooms.AsNoTracking().Where(row => row.CreatedBy == hostId && row.Id != except && row.Stage != "done" && row.Name.Trim().ToLower() == wanted)
            .OrderByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id).FirstOrDefaultAsync();
    }

    internal static string NameTaken(string name) => $"You already have a Gather called “{name}”. Give this one another name.";

    // ---------- joining ----------

    /// <summary>Join with the room's invite link. Reuses this user's (or this email's) row instead of adding a second one.</summary>
    public async Task<RoomResult> JoinAsync(string code, int userId)
    {
        code = (code ?? "").Trim().ToUpperInvariant();
        if (code.Length == 0) return RoomResult.NotFound;
        await using var transaction = await db.Database.BeginTransactionAsync();
        var room = (await db.Rooms.FromSql($"SELECT * FROM rooms WITH (UPDLOCK, ROWLOCK) WHERE join_code = {code}")
            .ToListAsync()).SingleOrDefault();
        if (room is null) return RoomResult.NotFound;
        if (room.Moderation != "active") return RoomResult.Invalid(SuspendedMessage);

        if (!await AccountRoles.MayPlanAsync(db, userId)) return NotPersonal;
        var myEmail = await ConfirmedEmailAsync(userId);
        var row = await db.RoomMembers
            .Where(m => m.RoomId == room.Id
                     && (m.UserId == userId || (myEmail != null && m.UserId == null && m.Email == myEmail)))
            .OrderByDescending(m => m.UserId == userId)
            .FirstOrDefaultAsync();

        if (room.GatherType != "other" && await db.Recommendations.AnyAsync(r => r.RoomId == room.Id))
            return RoomResult.Invalid(ClosedMessage);
        var existingInvite = room.Stage == "recs" && row?.Status == "invited";
        if (!existingInvite && await EnterProblemAsync(room) is { } closed) return closed;

        if (row?.Status == "joined") return RoomResult.Ok;
        if (row?.Status is "revoked" or "declined") return RoomResult.Invalid(InviteAgain);
        if (await SiteSettingsService.IsFullAsync(db, room.Id)) return RoomResult.Invalid("This Gather is full.");

        if (row is null)
        {
            // Opened the link without an invitation: InvitedBy stays null.
            row = new RoomMember { RoomId = room.Id, Role = JoinRole(room) };
            db.RoomMembers.Add(row);
        }

        if (IsGuestInvitationOpen(room)) row.Role = "guest";
        MarkJoined(row, userId);
        db.Entry(room).Property(r => r.Stage).IsModified = true;
        var result = await SaveAsync();
        if (result.Outcome == RoomOutcome.Ok) await transaction.CommitAsync();
        return result;
    }

    /// <summary>Accept my own invitation. An email invitation only for the user whose confirmed email matches.</summary>
    public async Task<RoomResult> AcceptAsync(int roomId, int userId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        var room = await RoomLock.TakeAsync(db, roomId);
        if (!await AccountRoles.MayPlanAsync(db, userId)) return NotPersonal;
        if (room is null) return RoomResult.NotFound;
        var access = await query.FindForMemberAsync(roomId, userId);
        if (access is null) return RoomResult.NotFound;
        if (room.Moderation != "active") return RoomResult.Invalid(SuspendedMessage);
        if (access.MyStatus == "joined") return RoomResult.Ok;
        if (room.GatherType != "other" && await db.Recommendations.AnyAsync(r => r.RoomId == roomId))
            return RoomResult.Invalid(ClosedMessage);
        // Older empty recommendation attempts may have left the room in recs.
        if (room.Stage != "recs" && await EnterProblemAsync(room) is { } closed) return closed;

        if (await SiteSettingsService.IsFullAsync(db, roomId)) return RoomResult.Invalid("This Gather is full.");
        var row = await db.RoomMembers.FirstAsync(m => m.RoomId == roomId && m.UserId == userId);
        if (row.Status != "invited") return RoomResult.NotFound;
        if (row.Email is not null)
        {
            var myEmail = await ConfirmedEmailAsync(userId);
            if (myEmail is null || !string.Equals(myEmail, row.Email, StringComparison.OrdinalIgnoreCase))
                return RoomResult.Forbidden("This invitation was sent to a different email address.");
        }

        if (IsGuestInvitationOpen(room)) row.Role = "guest";
        MarkJoined(row, userId);
        db.Entry(room).Property(r => r.Stage).IsModified = true;
        var result = await SaveAsync();
        if (result.Outcome == RoomOutcome.Ok) await transaction.CommitAsync();
        return result;
    }

    /// <summary>Say no to my own invitation.</summary>
    public async Task<RoomResult> DeclineAsync(int roomId, int userId)
    {
        var access = await query.FindForMemberAsync(roomId, userId);
        if (access is null) return RoomResult.NotFound;
        if (await IsSuspendedAsync(roomId)) return RoomResult.Invalid(SuspendedMessage);
        if (access.MyStatus != "invited") return RoomResult.Invalid("You’ve already joined this room.");

        var row = await db.RoomMembers.FirstAsync(m => m.RoomId == roomId && m.UserId == userId);
        var changed = await db.RoomMembers.Where(m => m.Id == row.Id && m.Status == "invited")
            .ExecuteUpdateAsync(update => update.SetProperty(m => m.Status, "declined"));
        return changed == 1 ? RoomResult.Ok : RoomResult.Conflict(ChangedMessage);
    }

    // ---------- inviting (manager only) ----------

    public async Task<RoomResult> ContinueWithoutPendingAsync(int roomId, int userId, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var room = await RoomLock.TakeAsync(db, roomId, token);
        if (room is null) return RoomResult.NotFound;
        var (_, fail) = await ManagedRoomAsync(roomId, userId);
        if (fail is not null) return fail;
        if (room.GatherType == "other" || room.Stage is not ("setup" or "prefs" or "recs"))
            return RoomResult.Invalid("Invitations cannot be resolved at this stage.");

        var revoked = await db.RoomMembers.Where(m => m.RoomId == roomId && m.Status == "invited")
            .ExecuteUpdateAsync(update => update.SetProperty(m => m.Status, "revoked"), token);
        if (revoked > 0)
        {
            // Advance the room version so a stale invitation write cannot undo this operation.
            db.Entry(room).Property(r => r.Stage).IsModified = true;
            await db.SaveChangesAsync(token);
        }
        await transaction.CommitAsync(token);
        return RoomResult.Ok;
    }


    /// <summary>
    /// Invite by email. When a user with that confirmed email exists, the row is linked to them and they get a notification.
    /// A development email is written either way.
    /// </summary>
    public async Task<RoomResult> InviteEmailAsync(int roomId, int userId, string actorFirstName, string address, string roomLink, IPAddress? remoteIp = null, CancellationToken token = default)
    {
        var (room, fail) = await ManagedRoomAsync(roomId, userId);
        if (fail is not null) return fail;
        if (await EnterProblemAsync(room!) is { } closed) return closed;

        var normalized = (address ?? "").Trim().ToLowerInvariant();
        if (!MailAddress.TryCreate(normalized, out var emailAddress) || emailAddress.Address != normalized)
            return RoomResult.Invalid("Enter one valid email address.");
        var upper = normalized.ToUpperInvariant();
        var target = await db.Users
            .Where(u => u.NormalizedEmail == upper && u.EmailConfirmed)
            .Select(u => new { u.Id })
            .FirstOrDefaultAsync();

        var row = await db.RoomMembers
            .Where(m => m.RoomId == roomId && (m.Email == normalized || (target != null && m.UserId == target.Id)))
            .FirstOrDefaultAsync();
        if (row is { Status: "joined" or "invited" }) return RoomResult.Invalid(AlreadyIn);
        if (quota is not null && !await quota.TakeAsync("Invitation", userId, normalized, remoteIp, token))
            return new(RoomOutcome.Throttled, "Invitation limit reached. Try again later.");

        if (row is null)
        {
            row = new RoomMember { RoomId = roomId, Role = JoinRole(room!) };
            db.RoomMembers.Add(row);
        }
        row.Role = JoinRole(room!);
        row.Email = normalized;
        row.UserId = target?.Id ?? row.UserId;
        Reinvite(row, userId);

        if (target is not null) Notify(target.Id, userId, actorFirstName, room!);

        db.Entry(room!).Property(r => r.Stage).IsModified = true;
        var saved = await SaveAsync();
        if (saved.Outcome != RoomOutcome.Ok) return saved;

        try
        {
            await email.SendAsync(normalized, $"{actorFirstName} invited you to a Gather",
                $"""
                <p>Hi,</p>
                <p><b>{WebUtility.HtmlEncode(actorFirstName)}</b> invited you to <b>{WebUtility.HtmlEncode(room!.Name)}</b> on Gather.</p>
                <p><a href="{WebUtility.HtmlEncode(roomLink)}">{WebUtility.HtmlEncode(roomLink)}</a></p>
                <p>New to Gather? Sign up with this email address and the invitation will be waiting for you.</p>
                """);
        }
        catch (Exception ex)
        {
            // The invitation is saved; only the email failed.
            logger.LogWarning(ex, "Room {RoomId}: invitation email could not be written", roomId);
        }
        return RoomResult.Ok;
    }

    /// <summary>Invite a contact: only someone who is already joined in another room with the manager.</summary>
    public async Task<RoomResult> InviteUserAsync(int roomId, int userId, string actorFirstName, int targetUserId, IPAddress? remoteIp = null, CancellationToken token = default)
    {
        var (room, fail) = await ManagedRoomAsync(roomId, userId);
        if (fail is not null) return fail;
        if (await EnterProblemAsync(room!) is { } closed) return closed;
        if (targetUserId == userId) return RoomResult.Invalid(AlreadyIn);

        var sharesARoom = await db.RoomMembers.AnyAsync(m =>
            m.UserId == targetUserId && m.Status == "joined" && m.RoomId != roomId
            && m.User!.Status == "active" && !db.Partners.Any(partner => partner.OwnerId == m.UserId)
            && m.Room.RoomMembers.Any(me => me.UserId == userId && me.Status == "joined"));
        if (!sharesARoom) return RoomResult.Invalid("You can only invite people you already share a room with. Use their email instead.");

        var row = await db.RoomMembers.FirstOrDefaultAsync(m => m.RoomId == roomId && m.UserId == targetUserId);
        if (row is { Status: "joined" or "invited" }) return RoomResult.Invalid(AlreadyIn);
        if (quota is not null && !await quota.TakeInvitationAsync(userId, targetUserId, remoteIp, token))
            return new(RoomOutcome.Throttled, "Invitation limit reached. Try again later.");
        if (row is null)
        {
            row = new RoomMember { RoomId = roomId, UserId = targetUserId, Role = JoinRole(room!) };
            db.RoomMembers.Add(row);
        }
        row.Role = JoinRole(room!);
        Reinvite(row, userId);
        Notify(targetUserId, userId, actorFirstName, room!);
        db.Entry(room!).Property(r => r.Stage).IsModified = true;
        return await SaveAsync();
    }

    /// <summary>Cancel a pending invitation (revoke) or take out a joined member (remove). Both end as "revoked".</summary>
    public async Task<RoomResult> RevokeMemberAsync(int roomId, int userId, int memberId, bool joinedMember)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (await RoomLock.TakeAsync(db, roomId) is null) return RoomResult.NotFound;
        var (room, fail) = await ManagedRoomAsync(roomId, userId);
        if (fail is not null) return fail;

        var row = await db.RoomMembers.FirstOrDefaultAsync(m => m.Id == memberId && m.RoomId == roomId);
        if (row is null) return RoomResult.NotFound;
        if (row.Role == "manager") return RoomResult.Invalid("You can’t remove yourself as the room manager.");

        // Removing a voter mid-round would change the electorate and could strand an open vote.
        if (joinedMember && room!.Stage == "vote")
            return RoomResult.Conflict("The voting group is locked until the final plan is set.");
        if (joinedMember && !await MayRemoveMembersAsync(room!))
            return RoomResult.Conflict(room!.GatherType == "other" ? "This event is over, so its guest list stays as it is."
                : "The top 3 was found for this group, so the group stays as it is.");
        if (joinedMember && row.Status != "joined") return RoomResult.Invalid("Only a joined member can be removed.");
        if (!joinedMember && row.Status != "invited") return RoomResult.Invalid("Only a pending invitation can be cancelled.");

        row.Status = "revoked";
        db.Entry(room!).Property(r => r.Stage).IsModified = true;
        var saved = await SaveAsync();
        if (saved.Outcome == RoomOutcome.Ok) await transaction.CommitAsync();
        return saved;
    }

    /// <summary>Someone can leave the group until the top 3 was found for it. The guests of an event can change until the event is over.</summary>
    private async Task<bool> MayRemoveMembersAsync(Room room) => room.GatherType == "other" ? room.Stage == "final"
        : room.Stage is "setup" or "prefs" or "recs" && !await db.Recommendations.AnyAsync(row => row.RoomId == room.Id);

    /// <summary>A new invite link; the old one stops working.</summary>
    public async Task<RoomResult> RotateCodeAsync(int roomId, int userId)
    {
        var (room, fail) = await ManagedRoomAsync(roomId, userId);
        if (fail is not null) return fail;
        room!.JoinCode = JoinCode.New();
        return await SaveAsync();
    }

    /// <summary>Send one bell reminder to a member who still owes an invitation response or preferences.</summary>
    public async Task<RoomResult> RemindAsync(int roomId, int memberId, int userId, CancellationToken token)
    {
        var (_, fail) = await ManagedRoomAsync(roomId, userId);
        if (fail is not null) return fail;

        // Serialize checks for duplicate reminders so two clicks cannot create two notifications.
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var room = (await db.Rooms.FromSql($"SELECT * FROM rooms WITH (UPDLOCK, ROWLOCK) WHERE id = {roomId}")
            .AsNoTracking().ToListAsync(token)).SingleOrDefault();
        if (room is null) return RoomResult.NotFound;
        if (room.Moderation != "active") return RoomResult.Invalid(SuspendedMessage);
        if (room.GatherType == "other" || room.Stage is not ("setup" or "prefs" or "recs"))
            return RoomResult.Invalid("Reminders are available while the room is gathering preferences.");

        var target = await db.RoomMembers.AsNoTracking().Where(m => m.Id == memberId && m.RoomId == roomId &&
                m.UserId != null && m.UserId != userId && m.User!.Status == "active")
            .Select(m => new { UserId = m.UserId!.Value, m.Status, Submitted = m.Preference != null && m.Preference.SubmittedAt != null })
            .SingleOrDefaultAsync(token);
        if (target is null) return RoomResult.NotFound;

        var invitation = target.Status == "invited";
        if (!invitation && (target.Status != "joined" || target.Submitted))
            return RoomResult.Invalid("This member is no longer waiting for a reminder.");

        var title = invitation ? "Respond to your Gather invitation" : "Add your Gather preferences";
        if (await db.Notifications.AnyAsync(n => n.RoomId == roomId && n.UserId == target.UserId &&
                n.Kind == "nudge" && n.Title == title && n.ReadAt == null, token))
            return RoomResult.Conflict("This member already has an unread reminder.");

        db.Notifications.Add(new Notification
        {
            UserId = target.UserId,
            ActorId = userId,
            Kind = "nudge",
            RoomId = roomId,
            Title = title,
            Detail = room.Name
        });
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return RoomResult.Ok;
    }

    // ---------- settings (manager only) ----------

    public async Task<RoomResult> EditAsync(int roomId, int userId, EditRoomRequest request)
    {
        // Serialize date changes with preference submissions and recommendation saves.
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (await RoomLock.TakeAsync(db, roomId) is null) return RoomResult.NotFound;
        var (room, fail) = await ManagedRoomAsync(roomId, userId);
        if (fail is not null) return fail;
        if (ExpectVersion(room!, request.Version) is { } stale) return stale;

        var start = request.StartDate!.Value;
        var end = request.EndDate!.Value;
        if (end < start) return RoomResult.Invalid("The end date can't be before the start date.");
        // A start date that has already passed may stay; a new one can't be in the past.
        if (start != room!.StartDate && start < TodayInAmman()) return RoomResult.Invalid("The start date can't be in the past.");

        if (start != room.StartDate || end != room.EndDate)
        {
            // Submitted slots cannot be edited to repair a change to the room window.
            if (await db.PreferenceSlots.AnyAsync(slot => slot.Preference.Member.RoomId == roomId &&
                slot.Preference.Member.Status == "joined" && slot.Preference.SubmittedAt != null &&
                (slot.AvailableOn < start || slot.AvailableOn > end)))
                return RoomResult.Conflict("Keep all submitted availability inside the Gather dates.");

            if (await db.Recommendations.AnyAsync(r => r.RoomId == roomId && r.IsFinal &&
                (r.PlannedDate < start || r.PlannedDate > end)))
                return RoomResult.Conflict("The dates must include the locked final plan.");

            if (room.GatherType == "other" && end != start) return RoomResult.Invalid("An event is on one day.");
            if (room.GatherType == "other" && start != room.StartDate &&
                await db.PartnerRequests.AnyAsync(r => r.RoomId == roomId && r.RequestedDate != start))
                return RoomResult.Conflict("The event date must match the brief already sent to partners.");
        }

        if (room.GatherType != "other" && request.Note is { Length: > 240 }) return RoomResult.Invalid("The note can be at most 240 characters.");
        var name = request.Name.Trim();
        if (name.Length == 0) return RoomResult.Invalid("Give your Gather a name.");
        if (!string.Equals(name, room.Name, StringComparison.OrdinalIgnoreCase) && await SameNameAsync(room.CreatedBy, name, roomId) is not null)
            return RoomResult.Invalid(NameTaken(name));

        room.Name = name;
        room.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        room.StartDate = start;
        room.EndDate = end;
        var result = await SaveAsync();
        if (result.Outcome == RoomOutcome.Ok) await transaction.CommitAsync();
        return result;
    }

    /// <summary>The top 3 is saved once, so the age can change only before it.</summary>
    public async Task<RoomResult> SetYoungestAgeAsync(int roomId, int userId, byte? age)
    {
        if (age > 99) return RoomResult.Invalid("Enter an age from 0 to 99.");
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (await RoomLock.TakeAsync(db, roomId) is null) return RoomResult.NotFound;
        var (room, fail) = await ManagedRoomAsync(roomId, userId);
        if (fail is not null) return fail;
        if (room!.GatherType != "activity") return RoomResult.Invalid("Only activities ask for an age.");
        if (await db.Recommendations.AnyAsync(row => row.RoomId == roomId))
            return RoomResult.Conflict("The top 3 is already found, so the age stays as it is.");
        room.YoungestAge = age;
        var result = await SaveAsync();
        if (result.Outcome == RoomOutcome.Ok) await transaction.CommitAsync();
        return result;
    }

    /// <summary>Set the optional online call. At is Amman time; it is stored in UTC.</summary>
    public async Task<RoomResult> SetMeetingAsync(int roomId, int userId, MeetingRequest request)
    {
        var (room, fail) = await ManagedRoomAsync(roomId, userId);
        if (fail is not null) return fail;
        if (ExpectVersion(room!, request.Version) is { } stale) return stale;

        if (!Uri.TryCreate(request.Link.Trim(), UriKind.Absolute, out var link) || link.Scheme != Uri.UriSchemeHttps || JitsiMeetings.IsManaged(link.AbsoluteUri))
            return RoomResult.Invalid("Enter a valid HTTPS link for your meeting.");

        return await SaveMeetingAsync(room!, userId, request.At, link.AbsoluteUri);
    }

    public async Task<RoomResult> ScheduleJitsiAsync(int roomId, int userId, JitsiMeetingRequest request)
    {
        var (room, fail) = await ManagedRoomAsync(roomId, userId);
        if (fail is not null) return fail;
        if (ExpectVersion(room!, request.Version) is { } stale) return stale;
        if (!await JitsiEnabledAsync()) return RoomResult.Invalid("The protected Jitsi server is unavailable.");
        if (room!.Stage == "done") return RoomResult.Invalid("This Gather has finished.");
        return await SaveMeetingAsync(room, userId, request.At, JitsiMeetings.CreateKey());
    }

    public async Task<(RoomResult Status, Uri? Url)> JoinJitsiAsync(int roomId, int userId, CancellationToken token)
    {
        var access = await query.FindForMemberAsync(roomId, userId, token);
        if (access?.MyStatus != "joined") return (RoomResult.NotFound, null);
        var room = await db.Rooms.AsNoTracking().Where(row => row.Id == roomId &&
                row.RoomMembers.Any(member => member.UserId == userId && member.Status == "joined"))
            .Select(row => new { row.Moderation, row.Stage, row.MeetingLink, row.MeetingAt }).SingleOrDefaultAsync(token);
        if (room is null || room.Moderation != "active" || !JitsiMeetings.IsManaged(room.MeetingLink))
            return (RoomResult.NotFound, null);
        if (room.Stage == "done" || room.MeetingAt is not DateTime starts || JitsiMeetings.JoinWindow(starts, DateTime.UtcNow) == "ended")
            return (RoomResult.Invalid("This meeting has ended."), null);
        if (JitsiMeetings.JoinWindow(starts, DateTime.UtcNow) == "early")
            return (RoomResult.Invalid("You can join from 15 minutes before the meeting starts."), null);
        if (!await JitsiEnabledAsync(token) || jitsi?.GetJoinUrl(room.MeetingLink) is not { } url)
            return (RoomResult.Invalid("The protected Jitsi server is unavailable."), null);
        return (RoomResult.Ok, url);
    }

    private async Task<bool> JitsiEnabledAsync(CancellationToken token = default) =>
        jitsi?.Ready == true && await db.SiteSettings.AnyAsync(row => row.SettingsId == 1 && row.MeetingsOn, token);

    private async Task<RoomResult> SaveMeetingAsync(Room room, int userId, DateTime? at, string link)
    {
        if (at is not DateTime time) return RoomResult.Invalid("Choose a date and time.");
        var local = DateTime.SpecifyKind(time, DateTimeKind.Unspecified);
        if (Amman.IsInvalidTime(local)) return RoomResult.Invalid("Choose a valid local time.");
        var utc = TimeZoneInfo.ConvertTimeToUtc(local, Amman);
        if (utc < DateTime.UtcNow) return RoomResult.Invalid("Choose a time that hasn’t passed yet.");
        room.MeetingAt = utc;
        room.MeetingLink = link;
        room.MeetingBy = userId;
        return await SaveAsync();
    }

    public async Task<RoomResult> ClearMeetingAsync(int roomId, int userId, string? version = null)
    {
        var (room, fail) = await ManagedRoomAsync(roomId, userId);
        if (fail is not null) return fail;
        if (ExpectVersion(room!, version) is { } stale) return stale;
        // CK_rooms_meeting: all three together, or none.
        room!.MeetingAt = null;
        room.MeetingLink = null;
        room.MeetingBy = null;
        return await SaveAsync();
    }

    // ---------- helpers ----------

    /// <summary>404 for non-members, 403 for members who aren't the manager, 400 when the room is suspended.</summary>
    private async Task<(Room? Room, RoomResult? Fail)> ManagedRoomAsync(int roomId, int userId)
    {
        var access = await query.FindForMemberAsync(roomId, userId);
        if (access is null) return (null, RoomResult.NotFound);
        if (!access.IsManager) return (null, RoomResult.Forbidden());

        var room = await db.Rooms.FirstAsync(r => r.Id == roomId);
        if (room.Moderation != "active") return (null, RoomResult.Invalid(SuspendedMessage));
        return (room, null);
    }

    /// <summary>
    /// Save only if the room is still the version the page loaded: EF adds "WHERE row_version = @old"
    /// to the UPDATE, and a changed room ends in DbUpdateConcurrencyException (409).
    /// </summary>
    private RoomResult? ExpectVersion(Room room, string? version)
    {
        if (string.IsNullOrEmpty(version)) return null;
        byte[] loaded;
        try { loaded = Convert.FromBase64String(version); }
        catch (FormatException) { return RoomResult.Conflict(ChangedMessage); }
        if (!loaded.AsSpan().SequenceEqual(room.RowVersion)) return RoomResult.Conflict(ChangedMessage);
        db.Entry(room).Property(r => r.RowVersion).OriginalValue = loaded;
        return null;
    }

    private async Task<RoomResult?> EnterProblemAsync(Room room)
    {
        if (room.Moderation != "active") return RoomResult.Invalid(SuspendedMessage);
        // An event is planned by its customer and an organiser. Guests come in when it stands, and not after it was cancelled.
        if (room.GatherType == "other")
        {
            if (OpenStages.Contains(room.Stage)) return RoomResult.Invalid("Guests can be invited once the event is confirmed.");
            if (room.Stage == "final" && !await db.PartnerRequests.AnyAsync(row => row.RoomId == room.Id && row.Status == RequestStatus.Confirmed))
                return RoomResult.Invalid("This event was cancelled.");
        }
        if (!OpenStages.Contains(room.Stage) && !IsGuestInvitationOpen(room)) return RoomResult.Invalid(ClosedMessage);
        return null;
    }

    private static bool IsGuestInvitationOpen(Room room) => room.GatherType == "other" && room.Stage == "final";

    private static string JoinRole(Room room) => IsGuestInvitationOpen(room) ? "guest" : "member";

    public async Task<RoomResult> RsvpAsync(int roomId, int userId, string response, CancellationToken token)
    {
        if (!await AccountRoles.MayPlanAsync(db, userId, token)) return NotPersonal;
        if (response is not ("going" or "not_going")) return RoomResult.Invalid("Choose Going or Can’t go.");
        var affected = await db.RoomMembers.Where(row => row.RoomId == roomId && row.UserId == userId &&
                row.Role == "guest" && row.Status == "joined" && row.Room.GatherType == "other" &&
                row.Room.Stage == "final" && row.Room.Moderation == "active")
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Rsvp, response), token);
        return affected == 1 ? RoomResult.Ok : RoomResult.NotFound;
    }

    private Task<bool> IsSuspendedAsync(int roomId) =>
        db.Rooms.AnyAsync(r => r.Id == roomId && r.Moderation != "active");

    /// <summary>The user's email, lower case, only when it is confirmed.</summary>
    private async Task<string?> ConfirmedEmailAsync(int userId)
    {
        var address = await db.Users
            .Where(u => u.Id == userId && u.EmailConfirmed)
            .Select(u => u.Email)
            .FirstOrDefaultAsync();
        return address?.Trim().ToLowerInvariant();
    }

    // CK_room_members_joined: joined needs joined_at and user_id, set together.
    private static void MarkJoined(RoomMember row, int userId)
    {
        row.UserId = userId;
        row.Status = "joined";
        row.JoinedAt = DateTime.UtcNow;
    }

    private static void Reinvite(RoomMember row, int managerId)
    {
        row.Status = "invited";
        row.InvitedBy = managerId;
        row.JoinedAt = null;
        row.Rsvp = null;
    }

    private void Notify(int recipientId, int actorId, string actorFirstName, Room room) =>
        db.Notifications.Add(new Notification
        {
            UserId = recipientId,
            ActorId = actorId,
            Kind = "room_invite",
            RoomId = room.Id,
            Title = $"{actorFirstName} invited you to a room",
            Detail = room.Name
        });

    private static DateOnly TodayInAmman() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Amman));

    private async Task<RoomResult> SaveAsync()
    {
        try
        {
            await db.SaveChangesAsync();
            return RoomResult.Ok;
        }
        catch (DbUpdateConcurrencyException)
        {
            return RoomResult.Conflict(ChangedMessage);
        }
        catch (DbUpdateException ex) when (IsMemberIndex(ex))
        {
            // Two requests raced past the checks above; the unique indexes had the last word.
            return RoomResult.Invalid(AlreadyIn);
        }
    }

    private static bool IsMemberIndex(DbUpdateException ex) =>
        ex.InnerException?.Message is { } message &&
        (message.Contains("UX_room_members_one_manager") ||
         message.Contains("UX_room_members_person_once") ||
         message.Contains("UX_room_members_email_once"));
}
