using MasterpieceMVC.Data;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Models.ViewModels.Shared;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Partners;

/// <summary>
/// The scheduled times of an activity partner. HubService.WriteAsync locks the partner, runs one of these changes and saves it,
/// so a session, its bookings, the requests and the messages to the groups change together or not at all.
/// </summary>
public sealed class SessionService(GatherDbContext db)
{
    public async Task<RoomResult> SaveAsync(Partner partner, int? id, HubSessionInput input, CancellationToken token)
    {
        if (partner.PartnerType != "activity") return RoomResult.NotFound;
        if (!await ListingService.Current(db, partner).AnyAsync(row => row.Id == input.ActivityId && row.Kind == "activity", token))
            return RoomResult.NotFound;
        if (input.Date < PartnerVisibility.AmmanToday() || input.Date > DateOnly.MaxValue.AddDays(-49))
            return RoomResult.Invalid("Choose a valid session date on or after today.");
        if (id.HasValue) return await ChangeAsync(partner, id.Value, input, token);

        for (var week = 0; week < input.Repeat; week++)
            db.ActivitySessions.Add(new ActivitySession
            {
                ActivityId = input.ActivityId, SessionDate = input.Date.AddDays(week * 7),
                StartTime = input.Time, Capacity = input.Capacity
            });
        return RoomResult.Ok;
    }

    private async Task<RoomResult> ChangeAsync(Partner partner, int id, HubSessionInput input, CancellationToken token)
    {
        var session = await Mine(partner).Include(row => row.Activity).SingleOrDefaultAsync(row => row.Id == id, token);
        if (session is null) return RoomResult.NotFound;
        if (input.Capacity < session.SeatsBooked) return RoomResult.Invalid("Capacity cannot be less than booked seats.");

        var otherActivity = session.ActivityId != input.ActivityId;
        var otherTime = session.SessionDate != input.Date || session.StartTime != input.Time;
        if (session.SeatsBooked > 0 && (otherActivity || otherTime))
            return RoomResult.Conflict("People already booked this session, so its activity, date and time stay. Cancel it and suggest another session instead.");
        if (otherActivity && await db.PartnerRequests.AnyAsync(row => row.SessionId == id, token))
            return RoomResult.Conflict("Groups asked for this session, so it cannot become another activity.");

        if (otherTime)
        {
            var reason = $"{session.Activity.Name} moved from {When(session)} to {PageText.ShortDay(input.Date)} · {PartnerText.Clock(input.Time)}.";
            await TellGroupsAsync(partner, session, "Activity session moved", reason + " Please check that the new time suits you.", token);
        }
        session.ActivityId = input.ActivityId;
        session.SessionDate = input.Date;
        session.StartTime = input.Time;
        session.Capacity = input.Capacity;
        return RoomResult.Ok;
    }

    public Task<short?> BookedSeatsAsync(Partner partner, int sessionId, CancellationToken token) =>
        Mine(partner).Where(row => row.Id == sessionId).Select(row => (short?)row.SeatsBooked).SingleOrDefaultAsync(token);

    /// <summary>What the cancel dialog says before anything happens. Null for a session that cannot be cancelled.</summary>
    public async Task<SessionCancelDialog?> CancelDialogAsync(Partner partner, int id, CancellationToken token)
    {
        var session = await Mine(partner).AsNoTracking().Include(row => row.Activity).SingleOrDefaultAsync(row => row.Id == id, token);
        if (session is null || session.Status != "open" || HasStarted(session)) return null;

        var groups = await RequestsOf(id).Select(row => row.RoomId).Union(PlansWith(id).Select(row => row.RoomId)).CountAsync(token);
        // Every booked seat that no Gather request holds came by phone or at the door.
        var walkIns = session.SeatsBooked - await db.SessionBookings.Where(row => row.SessionId == id && row.RequestId != null && row.ReleasedAt == null)
            .SumAsync(row => (int)row.Seats, token);
        var others = await Mine(partner).AsNoTracking().Where(row => row.Id != id && row.Status == "open" &&
                row.SessionDate >= PartnerVisibility.AmmanToday() && row.SeatsBooked < row.Capacity)
            .OrderByDescending(row => row.ActivityId == session.ActivityId).ThenBy(row => row.SessionDate).ThenBy(row => row.StartTime)
            .Select(row => new { row.Id, row.Activity.Name, row.SessionDate, row.StartTime, Left = row.Capacity - row.SeatsBooked }).Take(40).ToListAsync(token);
        return new(id, session.Activity.Name, When(session), groups, walkIns, others.Select(row => new SessionChoice(row.Id,
            $"{row.Name} · {PageText.ShortDay(row.SessionDate)} · {PartnerText.Clock(row.StartTime)} · {row.Left} left")).ToList());
    }

    /// <summary>Cancels a session, frees its seats, ends its requests and tells every group. A plan that used it stays as it was.</summary>
    public async Task<RoomResult> CancelAsync(Partner partner, int id, string? reason, int? replacementId, CancellationToken token)
    {
        if (partner.PartnerType != "activity") return RoomResult.NotFound;
        var session = await Mine(partner).Include(row => row.Activity).SingleOrDefaultAsync(row => row.Id == id, token);
        if (session is null) return RoomResult.NotFound;
        if (session.Status != "open") return RoomResult.Conflict("This session is already cancelled.");
        if (HasStarted(session)) return RoomResult.Conflict("A session that has started cannot be cancelled.");

        reason = HubService.Clean(reason);
        if (reason?.Length > 500) return RoomResult.Invalid("Use at most 500 characters for the reason.");
        var affected = session.SeatsBooked > 0 || await RequestsOf(id).AnyAsync(token) || await PlansWith(id).AnyAsync(token);
        if (affected && reason is null) return RoomResult.Invalid("Tell the groups why you are cancelling.");

        ActivitySession? replacement = null;
        if (replacementId.HasValue)
        {
            replacement = await Mine(partner).Include(row => row.Activity).SingleOrDefaultAsync(row => row.Id == replacementId && row.Id != id, token);
            if (replacement is null || replacement.Status != "open" || HasStarted(replacement))
                return RoomResult.Invalid("Suggest one of your open sessions that has not started.");
        }

        session.Status = "cancelled";
        session.CancelledAt = DateTime.UtcNow;
        session.CancelReason = reason;
        session.ReplacementSessionId = replacement?.Id;

        var words = $"{session.Activity.Name} on {When(session)} is cancelled." + (reason is null ? "" : " " + reason) +
            (replacement is null ? "" : $" They suggest {replacement.Activity.Name} on {When(replacement)}.");
        await TellGroupsAsync(partner, session, "Activity session cancelled", words, token);

        var bookings = await db.SessionBookings.Where(row => row.SessionId == id && row.ReleasedAt == null).ToListAsync(token);
        foreach (var booking in bookings) booking.ReleasedAt = session.CancelledAt;
        session.SeatsBooked = 0;
        return RoomResult.Ok;
    }

    public async Task<RoomResult> ReopenAsync(Partner partner, int id, CancellationToken token)
    {
        if (partner.PartnerType != "activity") return RoomResult.NotFound;
        var session = await Mine(partner).SingleOrDefaultAsync(row => row.Id == id, token);
        if (session is null) return RoomResult.NotFound;
        if (session.Status != "cancelled") return RoomResult.Conflict("This session is already open.");
        if (HasStarted(session)) return RoomResult.Invalid("A past session cannot be reopened.");
        // These people were told it is cancelled. Opening it again would make that message wrong.
        if (await IsUsedAsync(id, token))
            return RoomResult.Conflict("People were told this session is cancelled. Add a new session instead.");
        session.Status = "open";
        session.CancelledAt = null;
        session.CancelReason = null;
        session.ReplacementSessionId = null;
        return RoomResult.Ok;
    }

    /// <summary>Only a session nobody ever used disappears. Every other one is part of somebody's history.</summary>
    public async Task<RoomResult> DeleteAsync(Partner partner, int id, CancellationToken token)
    {
        if (partner.PartnerType != "activity") return RoomResult.NotFound;
        var session = await Mine(partner).SingleOrDefaultAsync(row => row.Id == id, token);
        if (session is null) return RoomResult.NotFound;
        if (session.SeatsBooked > 0 || await IsUsedAsync(id, token) || await db.ActivitySessions.AnyAsync(row => row.ReplacementSessionId == id, token))
            return RoomResult.Conflict(session.Status == "open" && !HasStarted(session)
                ? "Groups already use this session. Cancel it instead, so they are told." : "This session belongs to a group’s history, so it stays in your records.");
        db.ActivitySessions.Remove(session);
        return RoomResult.Ok;
    }

    public async Task<RoomResult> BookAsync(Partner partner, int id, HubBookingInput input, CancellationToken token)
    {
        if (partner.PartnerType != "activity") return RoomResult.NotFound;
        var session = await Mine(partner).SingleOrDefaultAsync(row => row.Id == id, token);
        if (session is null) return RoomResult.NotFound;
        if (session.Status != "open" || session.SessionDate < PartnerVisibility.AmmanToday() || input.Seats > session.Capacity - session.SeatsBooked)
            return RoomResult.Conflict("This session does not have enough available seats.");
        session.SeatsBooked += input.Seats;
        db.SessionBookings.Add(new SessionBooking { SessionId = id, GuestName = input.Name.Trim(), Seats = input.Seats });
        return RoomResult.Ok;
    }

    /// <summary>Who holds the seats of one session: groups from Gather, and people the partner wrote down.</summary>
    public async Task<SessionBookingsDialog?> BookingsAsync(Partner partner, int id, CancellationToken token)
    {
        var session = await Mine(partner).AsNoTracking().Include(row => row.Activity).SingleOrDefaultAsync(row => row.Id == id, token);
        if (session is null) return null;
        var rows = await db.SessionBookings.AsNoTracking().Where(row => row.SessionId == id).OrderBy(row => row.CreatedAt).ThenBy(row => row.Id)
            .Select(row => new BookedSeats(row.Id, row.RequestId, row.RequestId == null ? row.GuestName ?? "Walk-in" : row.Request!.Room.Name,
                row.Seats, row.CreatedAt, row.ReleasedAt)).ToListAsync(token);
        var held = rows.Where(row => row.ReleasedAt == null).Sum(row => row.Seats);
        return new(id, session.Activity.Name, When(session), session.Capacity, session.SeatsBooked, Math.Max(0, session.SeatsBooked - held),
            session.Status == "open" && session.SessionDate >= PartnerVisibility.AmmanToday(), rows);
    }

    /// <summary>Corrects a booking the partner wrote down. The seats of a Gather group change only through its request.</summary>
    public async Task<RoomResult> ChangeBookingAsync(Partner partner, int bookingId, HubBookingInput input, CancellationToken token)
    {
        var (booking, session, fail) = await WalkInAsync(partner, bookingId, token);
        if (fail is not null) return fail;
        if (input.Seats - booking!.Seats > session!.Capacity - session.SeatsBooked)
            return RoomResult.Conflict("This session does not have enough available seats.");
        session.SeatsBooked += (short)(input.Seats - booking.Seats);
        booking.GuestName = input.Name.Trim();
        booking.Seats = input.Seats;
        return RoomResult.Ok;
    }

    /// <summary>Frees the seats and keeps the line as a cancelled booking.</summary>
    public async Task<RoomResult> CancelBookingAsync(Partner partner, int bookingId, CancellationToken token)
    {
        var (booking, session, fail) = await WalkInAsync(partner, bookingId, token);
        if (fail is not null) return fail;
        session!.SeatsBooked = (short)Math.Max(0, session.SeatsBooked - booking!.Seats);
        booking.ReleasedAt = DateTime.UtcNow;
        return RoomResult.Ok;
    }

    /// <summary>Sessions from before bookings had names can hold seats nobody is written down for. The partner may free some of them.</summary>
    public async Task<RoomResult> FreeUnnamedSeatsAsync(Partner partner, int id, short seats, CancellationToken token)
    {
        if (partner.PartnerType != "activity") return RoomResult.NotFound;
        var session = await Mine(partner).SingleOrDefaultAsync(row => row.Id == id, token);
        if (session is null) return RoomResult.NotFound;
        if (Closed(session)) return RoomResult.Conflict(ClosedMessage);
        var held = await db.SessionBookings.Where(row => row.SessionId == id && row.ReleasedAt == null).SumAsync(row => (int)row.Seats, token);
        if (seats < 1 || seats > session.SeatsBooked - held) return RoomResult.Conflict("There are not that many seats without a name.");
        session.SeatsBooked -= seats;
        return RoomResult.Ok;
    }

    private const string ClosedMessage = "The bookings of a past or cancelled session stay as they were.";

    private static bool Closed(ActivitySession session) => session.Status != "open" || session.SessionDate < PartnerVisibility.AmmanToday();

    private async Task<(SessionBooking? Booking, ActivitySession? Session, RoomResult? Fail)> WalkInAsync(Partner partner, int bookingId, CancellationToken token)
    {
        if (partner.PartnerType != "activity") return (null, null, RoomResult.NotFound);
        var booking = await db.SessionBookings.Include(row => row.Session)
            .SingleOrDefaultAsync(row => row.Id == bookingId && Mine(partner).Any(session => session.Id == row.SessionId), token);
        if (booking is null) return (null, null, RoomResult.NotFound);
        if (booking.RequestId is not null) return (null, null, RoomResult.Conflict("This group booked with Gather. Change it from their request."));
        if (booking.ReleasedAt is not null) return (null, null, RoomResult.Conflict("This booking is already cancelled."));
        return Closed(booking.Session) ? (null, null, RoomResult.Conflict(ClosedMessage)) : (booking, booking.Session, null);
    }

    /// <summary>Ends the live requests of this session and leaves one notice for every member of each group that asked for it or planned it.</summary>
    private async Task TellGroupsAsync(Partner partner, ActivitySession session, string title, string words, CancellationToken token)
    {
        // The same row lock as a confirmation or a withdrawal, so only one of them decides about a request.
        var requests = await db.PartnerRequests.FromSql($"SELECT * FROM partner_requests WITH (UPDLOCK) WHERE session_id = {session.Id}")
            .Where(row => RequestStatus.Live.Contains(row.Status)).ToListAsync(token);
        var now = DateTime.UtcNow;
        foreach (var request in requests)
        {
            request.MoveTo(request.Status == RequestStatus.Confirmed ? RequestStatus.Cancelled : RequestStatus.Declined, partner.OwnerId, "partner", now, words);
            db.RequestMessages.Add(new RequestMessage { RequestId = request.Id, SenderId = partner.OwnerId, Side = "partner", Body = words });
        }

        var planned = await PlansWith(session.Id).Select(row => row.RoomId).ToListAsync(token);
        var rooms = requests.Select(row => row.RoomId).Union(planned).ToList();
        var members = await db.RoomMembers.Where(row => rooms.Contains(row.RoomId) && row.Status == "joined" && row.UserId != null)
            .Select(row => new { row.RoomId, UserId = row.UserId!.Value }).Distinct().ToListAsync(token);
        foreach (var member in members)
            db.Notifications.Add(new Notification
            {
                UserId = member.UserId, ActorId = partner.OwnerId, Kind = "request_status", RoomId = member.RoomId,
                RequestId = requests.FirstOrDefault(row => row.RoomId == member.RoomId)?.Id, Title = title, Detail = $"{partner.Name} · {When(session)}"
            });
    }

    private IQueryable<ActivitySession> Mine(Partner partner) => db.ActivitySessions
        .Where(row => ListingService.Current(db, partner).Any(listing => listing.Id == row.ActivityId));

    private IQueryable<PartnerRequest> RequestsOf(int sessionId) =>
        db.PartnerRequests.Where(row => row.SessionId == sessionId && RequestStatus.Live.Contains(row.Status));

    /// <summary>Locked plans that have not happened yet.</summary>
    private IQueryable<Recommendation> PlansWith(int sessionId) =>
        db.Recommendations.Where(row => row.SessionId == sessionId && row.IsFinal && row.Room.Stage == "final");

    private async Task<bool> IsUsedAsync(int id, CancellationToken token) =>
        await db.SessionBookings.AnyAsync(row => row.SessionId == id, token) || await db.PartnerRequests.AnyAsync(row => row.SessionId == id, token) ||
        await db.Recommendations.AnyAsync(row => row.SessionId == id, token);

    private static bool HasStarted(ActivitySession session) => session.SessionDate.ToDateTime(session.StartTime) <= PartnerVisibility.AmmanNow();

    private static string When(ActivitySession session) => $"{PageText.ShortDay(session.SessionDate)} · {PartnerText.Clock(session.StartTime)}";
}
