using MasterpieceMVC.Services.Accounts;
using System.Globalization;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Dtos.Requests;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Requests;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Rooms;
using MasterpieceMVC.Services.Tours;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Requests;

public enum ReservationAction { Start, Confirm, Decline, Cancel }

public sealed class RequestService(GatherDbContext db)
{
    private const string WithdrawalNotice = "Reservation request withdrawn";

    private const string SeatConflict = "Someone booked at the same time. Please check the seats again.";
    private const string AlreadySent = "You already sent this partner a request.";
    private const string InvalidMove = "This request can't change that way.";

    public async Task<RoomResult> CreateAsync(int roomId, int userId, ReservationInput input, CancellationToken token)
    {
        if (await AccountRoles.IsAdministratorAsync(db, userId, token)) return RoomResult.NotFound;
        var room = await db.RoomMembers.AsNoTracking()
            .Where(member => member.RoomId == roomId && member.UserId == userId && member.Status == "joined")
            .Select(member => new { member.Role, member.Room.Stage, member.Room.Moderation, member.Room.GatherType, member.Room.Name })
            .SingleOrDefaultAsync(token);
        if (room is null || room.GatherType == "other") return RoomResult.NotFound;
        if (room.Role != "manager") return RoomResult.Forbidden("Only the room manager can send a request.");
        if (room.Moderation != "active") return RoomResult.Invalid("This room is suspended.");
        if (room.Stage != "final") return RoomResult.Invalid("Lock the plan before sending a request.");

        var now = PartnerVisibility.AmmanNow();
        var today = DateOnly.FromDateTime(now);
        var partner = await PartnerVisibility.PublicDirectory(db.Partners.AsNoTracking(), today)
            .Where(row => row.Id == input.PartnerId && row.PartnerType != "events")
            .Select(row => new { row.Id, row.OwnerId, row.PartnerType, row.Name, row.MinGroup, row.MaxGroup, row.TotalSeats, row.AcceptGroups })
            .SingleOrDefaultAsync(token);
        if (partner is null) return RoomResult.NotFound;
        if (!partner.AcceptGroups) return RoomResult.Conflict($"{partner.Name} is not taking new requests right now.");
        // The tour comes from the locked plan, never from the form.
        var tour = await db.Recommendations.AsNoTracking().Where(row => row.RoomId == roomId && row.IsFinal && row.TourId != null)
            .Select(row => new { Id = row.TourId!.Value, row.PartnerId, row.DepartureId, row.RuleScores }).SingleOrDefaultAsync(token);
        if (tour is not null && tour.PartnerId != partner.Id) return RoomResult.Invalid("Your plan is a tour with its own guide.");
        // A tour has its own group sizes, checked below.
        if (input.GroupSize < 1 || tour is null && (input.GroupSize < partner.MinGroup || input.GroupSize > partner.MaxGroup ||
            input.GroupSize > partner.TotalSeats))
            return RoomResult.Invalid("Choose a group size this partner can accommodate.");
        if (await db.PartnerRequests.AnyAsync(row => row.RoomId == roomId && row.PartnerId == partner.Id &&
                RequestStatus.Live.Contains(row.Status), token))
            return RoomResult.Conflict(AlreadySent);

        if (input.Date is not DateOnly date || date < today || input.Time is not TimeOnly time)
            return RoomResult.Invalid("Choose a date and time for your reservation.");
        if (date.ToDateTime(time) <= now) return RoomResult.Invalid("This time has already passed.");
        if (await db.PartnerClosedDays.AnyAsync(row => row.PartnerId == partner.Id && row.ClosedOn == date, token))
            return RoomResult.Conflict($"{partner.Name} takes no bookings on this day.");

        if ((partner.PartnerType is "restaurant" or "guide") &&
            await CheckLockedScheduleAsync(roomId, date, time, token) is { } scheduleError)
            return scheduleError;

        var sessionError = await CheckSessionAsync(partner.Id, partner.PartnerType, input, date, time, now, token);
        if (sessionError is not null) return sessionError;
        var guideError = await CheckGuideAsync(partner.Id, partner.PartnerType, input, tour?.Id, token);
        if (guideError is not null) return guideError;

        var lowestBudget = await db.Preferences
            .Where(row => row.Member.RoomId == roomId && row.Member.Status == "joined" && row.SubmittedAt != null)
            .MinAsync(row => (decimal?)row.Budget, token);
        var totalBudget = lowestBudget * input.GroupSize;
        if (totalBudget is null or <= 0 or > 99_999_999.99m)
            return RoomResult.Invalid("A valid group size and submitted room budget are required.");

        const string noPrice = "The current price is unavailable or no longer fits the group’s budget.";
        RestaurantPrice? meal = null;
        SeatPlan? seats = null;
        TourFacts? asked = null;
        if (tour is not null)
        {
            if (await TourMatcher.ProblemAsync(db, partner.Id, tour.Id, tour.DepartureId, date, time, input.GroupSize, lowestBudget!.Value, asked: true, token) is { } problem)
                return RoomResult.Conflict(problem);
            asked = await TourFacts.FindAsync(db, tour.Id, token);
        }
        else if (partner.PartnerType == "restaurant")
        {
            seats = await SeatPlan.LoadAsync(db, partner.Id, date, token);
            if (seats.FreeDuring(date, time) < input.GroupSize)
                return RoomResult.Conflict($"{partner.Name} has no room for your group at this time any more.");
            meal = await RestaurantPrice.CurrentAsync(db, partner.Id, date, time, input.GroupSize, token);
            if (meal is null || meal.PerPerson * input.GroupSize > totalBudget) return RoomResult.Conflict(noPrice);
        }
        else if (!await FitsCurrentPriceAsync(partner.Id, partner.PartnerType, input.SessionId, input.GuidePlaceId,
                input.GroupSize, totalBudget.Value, token))
            return RoomResult.Conflict(noPrice);

        var request = new PartnerRequest
        {
            RoomId = roomId, PartnerId = partner.Id, RequestedBy = userId,
            RequestedDate = date, RequestedTime = time, GroupSize = input.GroupSize,
            TotalBudget = totalBudget.Value, Note = input.Note?.Trim(),
            TourId = tour?.Id, DepartureId = tour?.DepartureId,
            SessionId = input.SessionId, GuidePlaceId = input.GuidePlaceId, LanguageId = input.LanguageId,
            // What the group was promised. The partner may change prices and offers later, but not for this request.
            VisitMinutes = (short?)(asked?.Minutes ?? seats?.VisitMinutes),
            UnitPrice = asked?.Price?.PerPerson(input.GroupSize) ?? (meal is null ? null : Math.Round(meal.PerPerson, 2)),
            DiscountTitle = meal?.Offer?.Title, DiscountPercent = meal?.Offer?.Percent
        };
        db.PartnerRequests.Add(request.Created(userId));
        db.Notifications.Add(new Notification
        {
            UserId = partner.OwnerId, ActorId = userId, Kind = "request_status",
            PartnerId = partner.Id, RoomId = roomId, Request = request,
            Title = "New reservation request", Detail = room.Name
        });

        try
        {
            await db.SaveChangesAsync(token);
            return RoomResult.Ok;
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 } sql &&
            sql.Message.Contains("UX_partner_requests_one_live", StringComparison.Ordinal))
        {
            return RoomResult.Conflict(AlreadySent);
        }
    }

    private async Task<RoomResult?> CheckLockedScheduleAsync(int roomId, DateOnly date, TimeOnly? time, CancellationToken token)
    {
        var plan = await db.Recommendations.AsNoTracking()
            .Where(row => row.RoomId == roomId && row.IsFinal)
            .Select(row => new { row.PlannedDate, row.PlannedTime }).SingleOrDefaultAsync(token);
        if (plan?.PlannedDate is null || plan.PlannedTime is null)
            return RoomResult.Conflict("There is no locked plan date and time for this reservation.");
        return date != plan.PlannedDate || time != plan.PlannedTime
            ? RoomResult.Invalid("Use the date and time on the locked plan.") : null;
    }

    private async Task<bool> FitsCurrentPriceAsync(int partnerId, string type, int? sessionId, int? guidePlaceId,
        short size, decimal limit, CancellationToken token, byte promisedPercent = 0)
    {
        if (size <= 0) return false;
        if (type == "restaurant")
        {
            // Only the dish prices count here. The discount is the one this group was promised.
            var meal = await RestaurantPrice.CurrentAsync(db, partnerId, default, default, size, token);
            return meal is not null && meal.Less(promisedPercent) * size <= limit;
        }
        if (type != "guide")
        {
            var unit = await CataloguePrice.CurrentAsync(db, partnerId, null, sessionId, token);
            return unit.HasValue && unit.Value * size <= limit;
        }

        var guide = await db.GuidePlaces.Where(row => row.ListingId == guidePlaceId && row.PartnerId == partnerId &&
                row.Listing.Moderation == "visible")
            .Select(row => new { row.PlaceId, row.Rate, row.RateUnit, row.DurationHours, row.Partner.MandatoryFeePerPerson })
            .SingleOrDefaultAsync(token);
        if (guide is null) return false;
        decimal? guideTotal = guide.RateUnit switch
        {
            "session" or "group" => guide.Rate,
            "hour" when guide.DurationHours > 0 => guide.Rate * guide.DurationHours,
            _ => null
        };
        var entry = await CataloguePrice.CurrentAsync(db, null, guide.PlaceId, null, token);
        return guideTotal.HasValue && entry.HasValue &&
            guideTotal.Value + (entry.Value + guide.MandatoryFeePerPerson) * size <= limit;
    }

    private async Task<RoomResult?> CheckSessionAsync(int partnerId, string partnerType,
        ReservationInput input, DateOnly date, TimeOnly time, DateTime now, CancellationToken token)
    {
        var today = DateOnly.FromDateTime(now);
        if (partnerType == "activity")
        {
            var currentTime = TimeOnly.FromDateTime(now);
            var available = input.SessionId.HasValue && await db.ActivitySessions.AnyAsync(row =>
                row.Id == input.SessionId && row.Activity.Listing.PartnerId == partnerId &&
                row.Activity.Listing.Moderation == "visible" && row.Activity.Status == "active" &&
                input.GroupSize >= row.Activity.MinGroup && input.GroupSize <= row.Activity.MaxGroup &&
                input.GroupSize <= row.Capacity - row.SeatsBooked &&
                row.Status == "open" && row.SessionDate == date && row.StartTime == time &&
                (row.SessionDate > today || row.SessionDate == today && row.StartTime > currentTime), token);
            if (!available) return RoomResult.Invalid("Choose an open future session with room for your group.");
        }
        else if (input.SessionId.HasValue)
            return RoomResult.Invalid("A session can only be requested from an activity partner.");

        return null;
    }

    private async Task<RoomResult?> CheckGuideAsync(int partnerId, string partnerType, ReservationInput input,
        int? tourId, CancellationToken token)
    {
        if (partnerType == "guide")
        {
            var coversPlace = input.GuidePlaceId.HasValue && await db.GuidePlaces.AnyAsync(row =>
                row.ListingId == input.GuidePlaceId && row.PartnerId == partnerId &&
                row.Listing.Moderation == "visible" && row.Place.Status == "live", token);
            if (tourId is null && !coversPlace) return RoomResult.Invalid("Choose a place this guide covers.");

            if (input.LanguageId.HasValue && !await db.PartnerTags.AnyAsync(row => row.PartnerId == partnerId &&
                    row.TagId == input.LanguageId && row.Tag.Kind == "language", token) &&
                !await db.ListingTags.AnyAsync(row => row.ListingId == tourId && row.TagId == input.LanguageId && row.Tag.Kind == "language", token))
                return RoomResult.Invalid("Choose a language this guide offers.");
        }
        else if (input.GuidePlaceId.HasValue || input.LanguageId.HasValue)
            return RoomResult.Invalid("A guide place or language can only be requested from a guide.");

        return null;
    }

    public async Task<IReadOnlyList<RoomReservationDto>?> ForRoomAsync(int roomId, int userId, CancellationToken token)
    {
        if (await AccountRoles.IsAdministratorAsync(db, userId, token)) return null;
        var access = await db.RoomMembers.AsNoTracking().Where(row => row.RoomId == roomId && row.UserId == userId &&
                row.Status == "joined" && row.Room.GatherType != "other")
            .Select(row => new { row.Role, row.Room.Moderation }).SingleOrDefaultAsync(token);
        if (access is null) return null;
        bool canWithdraw = access.Role == "manager" && access.Moderation == "active";

        var over = await Reservations().Where(row => row.RoomId == roomId).Where(RequestExpiry.Over(PartnerVisibility.AmmanNow())).Select(row => row.Id).ToListAsync(token);
        var rows = await Reservations().Where(row => row.RoomId == roomId)
            .OrderByDescending(row => row.UpdatedAt).ThenByDescending(row => row.Id)
            .Select(row => new RoomReservationDto("partner-" + row.PartnerId, row.Partner.Name,
                row.Status, row.GroupSize, row.UpdatedAt, row.RequestMessages.Where(message => message.Side == "partner")
                    .OrderByDescending(message => message.CreatedAt).ThenByDescending(message => message.Id)
                    .Select(message => message.Body).FirstOrDefault(), row.Id,
                canWithdraw && (row.Status == RequestStatus.New || row.Status == RequestStatus.InProgress))).ToListAsync(token);
        return rows.Select(row => over.Contains(row.Id) ? row with { Status = RequestStatus.Expired, CanWithdraw = false } : row).ToList();
    }

    public async Task<RoomResult> WithdrawAsync(int roomId, int requestId, int userId, CancellationToken token)
    {
        if (await AccountRoles.IsAdministratorAsync(db, userId, token)) return RoomResult.NotFound;
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var access = await db.RoomMembers.AsNoTracking().Where(row => row.RoomId == roomId && row.UserId == userId &&
                row.Status == "joined" && row.Room.GatherType != "other")
            .Select(row => new { row.Role, row.Room.Moderation }).SingleOrDefaultAsync(token);
        if (access is null) return RoomResult.NotFound;
        if (access.Role != "manager") return RoomResult.Forbidden("Only the room manager can withdraw a request.");
        if (access.Moderation != "active") return RoomResult.Invalid("This room is suspended.");

        // The partner confirmation takes the same lock. Whichever action commits first wins.
        var request = await db.PartnerRequests
            .FromSql($"SELECT * FROM partner_requests WITH (UPDLOCK) WHERE id = {requestId} AND room_id = {roomId}")
            .Include(row => row.Partner).Include(row => row.Room)
            .SingleOrDefaultAsync(row => row.Intent == "reservation" && row.Partner.PartnerType != "events", token);
        if (request is null) return RoomResult.NotFound;
        if (!RequestStatus.IsPending(request.Status))
            return RoomResult.Conflict("Only a pending reservation request can be withdrawn.");
        if (RequestExpiry.IsOver(request.Status, request.RequestedDate, request.RequestedTime, PartnerVisibility.AmmanNow()))
            return RoomResult.Conflict("The date of this request has passed.");

        request.MoveTo(RequestStatus.Withdrawn, userId, "group", DateTime.UtcNow);
        db.RequestMessages.Add(new RequestMessage
        {
            RequestId = request.Id, SenderId = userId, Side = "group", Body = "The room manager withdrew this request."
        });
        db.Notifications.Add(new Notification
        {
            UserId = request.Partner.OwnerId, ActorId = userId, RoomId = roomId, RequestId = requestId,
            PartnerId = request.PartnerId, Kind = "request_status", Title = WithdrawalNotice, Detail = request.Room.Name
        });
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return RoomResult.Ok;
    }

    public async Task<IReadOnlyList<HubInquiryDto>?> ForOwnerAsync(int partnerId, int userId, CancellationToken token)
    {
        if (!await db.Partners.AnyAsync(row => row.Id == partnerId && row.OwnerId == userId &&
                row.PartnerType != "events", token))
            return null;

        return await ToInquiriesAsync(Reservations().Where(row => row.PartnerId == partnerId), token);
    }

    /// <summary>One request of this partner, for its page and dialogs. Null for a request of another partner.</summary>
    public async Task<HubInquiryDto?> InquiryAsync(Partner partner, int id, CancellationToken token) =>
        (await ToInquiriesAsync((partner.PartnerType == "events" ? db.PartnerRequests : Reservations())
            .Where(row => row.PartnerId == partner.Id && row.Id == id), token)).SingleOrDefault();

    public async Task<RoomResult> MoveAsync(int partnerId, int id, int ownerId, ReservationAction action, CancellationToken token, string? groupReason = null)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        // Two confirmations at one restaurant or guide must count seats and tours one after the other, so they queue for its row.
        // An activity counts its seats on the session instead, so its partner row is only protected from changes.
        var restaurant = await db.Partners.AnyAsync(row => row.Id == partnerId && row.PartnerType == "restaurant", token);
        var guide = !restaurant && await db.Partners.AnyAsync(row => row.Id == partnerId && row.PartnerType == "guide", token);
        var partner = await (restaurant || guide
                ? db.Partners.FromSql($"SELECT * FROM partners WITH (UPDLOCK) WHERE id = {partnerId} AND owner_id = {ownerId}")
                : db.Partners.FromSql($"SELECT * FROM partners WITH (HOLDLOCK) WHERE id = {partnerId} AND owner_id = {ownerId}"))
            .Select(row => new { row.Name, row.Status, row.PartnerType }).SingleOrDefaultAsync(token);
        if (partner is null || partner.PartnerType == "events") return RoomResult.NotFound;

        // Keep the read, transition, and notifications in the same transaction.
        var request = await db.PartnerRequests
            .FromSql($"SELECT * FROM partner_requests WITH (UPDLOCK) WHERE id = {id} AND partner_id = {partnerId}")
            .SingleOrDefaultAsync(row => row.Intent == "reservation" && row.Room.GatherType != "other", token);
        if (request is null) return RoomResult.NotFound;
        if (partner.Status != "active") return RoomResult.Forbidden("Your partner account is read-only.");
        if (RequestExpiry.IsOver(request.Status, request.RequestedDate, request.RequestedTime, PartnerVisibility.AmmanNow()))
            return RoomResult.Conflict("The date of this request has passed, so it can no longer be answered.");
        if (action == ReservationAction.Confirm && await db.PartnerClosedDays.AnyAsync(row => row.PartnerId == partnerId && row.ClosedOn == request.RequestedDate, token))
            return RoomResult.Conflict("You blocked this day in your calendar. Open it first, or decline the request.");

        var reason = action is ReservationAction.Decline or ReservationAction.Cancel ? groupReason?.Trim() : null;
        if (reason?.Length > 1000) return RoomResult.Invalid("Use at most 1000 characters for the reason.");
        if (action == ReservationAction.Cancel && string.IsNullOrEmpty(reason))
            return RoomResult.Invalid("Tell the group why you are cancelling.");

        var status = (action, request.Status) switch
        {
            (ReservationAction.Start, RequestStatus.New) => RequestStatus.InProgress,
            (ReservationAction.Confirm, RequestStatus.New or RequestStatus.InProgress) => RequestStatus.Confirmed,
            (ReservationAction.Decline, RequestStatus.New or RequestStatus.InProgress) => RequestStatus.Declined,
            (ReservationAction.Cancel, RequestStatus.Confirmed) => RequestStatus.Cancelled,
            _ => null
        };
        if (status is null)
            return action == ReservationAction.Confirm && !RequestStatus.IsLive(request.Status)
                ? RoomResult.Conflict("This request is no longer pending.") : RoomResult.Invalid(InvalidMove);

        var recipients = await db.RoomMembers.Where(row => row.RoomId == request.RoomId &&
                row.Status == "joined" && row.UserId != null)
            .Select(row => row.UserId!.Value).Distinct().ToListAsync(token);
        if (action == ReservationAction.Confirm && (partner.PartnerType is "restaurant" or "guide") &&
            await CheckLockedScheduleAsync(request.RoomId, request.RequestedDate, request.RequestedTime, token) is { } scheduleError)
            return scheduleError;

        if (action == ReservationAction.Confirm && restaurant && request.RequestedTime is { } arrival)
        {
            var free = (await SeatPlan.LoadAsync(db, partnerId, request.RequestedDate, token)).FreeDuring(request.RequestedDate, arrival, request.VisitMinutes);
            if (free < request.GroupSize)
                return RoomResult.Conflict($"Only {Math.Max(0, free.Value)} of your Gather seats are free at this time, and this group needs {request.GroupSize}. Give Gather more seats, or decline.");
        }
        if (action == ReservationAction.Confirm && request is { TourId: { } tourId, RequestedTime: { } start })
        {
            if (await TourMatcher.ProblemAsync(db, partnerId, tourId, request.DepartureId, request.RequestedDate, start, request.GroupSize, 0,
                    asked: false, token, request.VisitMinutes) is { } problem)
                return RoomResult.Conflict(problem);
        }
        else if (action == ReservationAction.Confirm && !await FitsCurrentPriceAsync(partnerId, partner.PartnerType,
                request.SessionId, request.GuidePlaceId, request.GroupSize, request.TotalBudget, token, request.DiscountPercent ?? 0))
            return RoomResult.Conflict("The current price is unavailable or no longer fits the group’s budget.");

        var changesSeats = request.SessionId.HasValue && action is (ReservationAction.Confirm or ReservationAction.Cancel);

        for (var attempt = 0; ; attempt++)
        {
            if (changesSeats)
            {
                var seats = action == ReservationAction.Confirm
                    ? await BookSeatsAsync(request, token)
                    : await ReleaseSeatsAsync(request, token);
                if (seats.Outcome != RoomOutcome.Ok) return seats;
            }

            var before = request.Status;
            var added = new List<object> { request.MoveTo(status, ownerId, "partner", DateTime.UtcNow, reason) };
            if (!string.IsNullOrEmpty(reason))
            {
                var message = new RequestMessage { RequestId = request.Id, SenderId = ownerId, Side = "partner", Body = reason };
                db.RequestMessages.Add(message);
                added.Add(message);
            }
            var notices = recipients.Select(recipient => new Notification
            {
                UserId = recipient, ActorId = ownerId, Kind = "request_status",
                RoomId = request.RoomId, RequestId = request.Id,
                Title = "Reservation " + RequestStatus.Label(status).ToLowerInvariant(), Detail = partner.Name
            }).ToArray();
            db.Notifications.AddRange(notices);
            added.AddRange(notices);

            try
            {
                await db.SaveChangesAsync(token);
                await transaction.CommitAsync(token);
                return RoomResult.Ok;
            }
            catch (DbUpdateConcurrencyException error) when (changesSeats &&
                error.Entries is [{ Entity: ActivitySession session }])
            {
                // EF rolls the failed save back to its savepoint. Reset the tracked changes before rechecking capacity.
                ResetSeatMove(request, before, added);
                await db.Entry(session).ReloadAsync(token);
                if (attempt == 1)
                    return RoomResult.Conflict(SeatConflict);
            }
            catch (DbUpdateException error) when (changesSeats &&
                error.InnerException is SqlException { Number: 547 } sql &&
                sql.Message.Contains("CK_activity_sessions_seats", StringComparison.Ordinal))
            {
                return RoomResult.Conflict(SeatConflict);
            }
        }
    }

    private async Task<RoomResult> BookSeatsAsync(PartnerRequest request, CancellationToken token)
    {
        var session = await db.ActivitySessions.SingleOrDefaultAsync(row => row.Id == request.SessionId &&
            row.Activity.Listing.PartnerId == request.PartnerId && row.Activity.Listing.Moderation == "visible" &&
            row.Activity.Status == "active" && row.SessionDate == request.RequestedDate &&
            row.StartTime == request.RequestedTime && request.GroupSize >= row.Activity.MinGroup &&
            request.GroupSize <= row.Activity.MaxGroup, token);
        var now = PartnerVisibility.AmmanNow();
        if (session is null || session.Status != "open" || session.SessionDate.ToDateTime(session.StartTime) <= now)
            return RoomResult.Invalid("This session is no longer available.");

        var free = session.Capacity - session.SeatsBooked;
        if (free < request.GroupSize)
            return RoomResult.Invalid($"Only {free} seats left.");

        db.SessionBookings.Add(new SessionBooking { Request = request, Session = session, Seats = request.GroupSize });
        session.SeatsBooked += request.GroupSize;
        return RoomResult.Ok;
    }

    private async Task<RoomResult> ReleaseSeatsAsync(PartnerRequest request, CancellationToken token)
    {
        var booking = await db.SessionBookings.Include(row => row.Session)
            .SingleOrDefaultAsync(row => row.RequestId == request.Id && row.SessionId == request.SessionId &&
                row.ReleasedAt == null && row.Session.Activity.Listing.PartnerId == request.PartnerId, token);
        if (booking is null || booking.Session.SeatsBooked < booking.Seats)
            return RoomResult.Conflict("This request has no seats to release.");

        booking.ReleasedAt = DateTime.UtcNow;
        booking.Session.SeatsBooked -= booking.Seats;
        return RoomResult.Ok;
    }

    private void ResetSeatMove(PartnerRequest request, string status, IReadOnlyList<object> added)
    {
        foreach (var row in added)
            db.Entry(row).State = EntityState.Detached;
        // A detached line would come back through the request, so it leaves that list too.
        foreach (var line in added.OfType<RequestEvent>())
            request.Events.Remove(line);
        request.Status = status;

        if (request.SessionBooking is { } booking)
        {
            var entry = db.Entry(booking);
            if (entry.State == EntityState.Added)
                entry.State = EntityState.Detached;
            else
                entry.State = EntityState.Unchanged;
        }

        db.Entry(request).State = EntityState.Unchanged;
    }

    private IQueryable<PartnerRequest> Reservations() =>
        db.PartnerRequests.Where(row => row.Intent == "reservation" && row.Room.GatherType != "other" &&
            row.Partner.PartnerType != "events");

    private static async Task<IReadOnlyList<HubInquiryDto>> ToInquiriesAsync(IQueryable<PartnerRequest> query, CancellationToken token)
    {
        var rows = await query.AsNoTracking().OrderByDescending(row => row.CreatedAt).ThenByDescending(row => row.Id)
            .Select(row => new
            {
                row.Id, From = row.RequestedByUser.FullName, Room = row.Room.Name,
                row.GroupSize, row.RequestedDate, row.RequestedTime, row.TotalBudget, row.Note, row.Status,
                row.SessionId, row.UpdatedAt, row.Intent, row.Room.GatherType, row.Partner.PartnerType,
                Occasion = row.Room.Occasion == null ? null : row.Room.Occasion.Name,
                row.OfferTotal, row.OfferIncludes, row.OfferVersion,
                OfferLines = row.OfferItems.Where(item => item.Version == row.OfferVersion).OrderBy(item => item.Id)
                    .Select(item => new EventOfferLineDto(item.Id, item.Kind, item.SourceId, item.Label, item.UnitPrice,
                        item.Unit, item.Quantity, item.Note, item.LineTotal)).ToList(),
                Place = row.Tour != null ? row.Tour.Name : row.GuidePlace != null ? row.GuidePlace.Place.Name : row.Partner.Name,
                Area = row.Tour != null ? row.Tour.Stops.OrderBy(stop => stop.Position).Select(stop => stop.Place.Name).FirstOrDefault() : row.GuidePlace != null ? row.GuidePlace.Place.Area : row.Partner.Area,
                Held = row.SessionBooking != null && row.SessionBooking.ReleasedAt == null,
                Replies = row.RequestMessages.Where(message => message.Side == "partner")
                    .OrderBy(message => message.CreatedAt).ThenBy(message => message.Id).Select(message => message.Body).ToList(),
                Messages = row.RequestMessages.Where(message => message.Side == "group")
                    .OrderBy(message => message.CreatedAt).ThenBy(message => message.Id).Select(message => message.Body).ToList()
            }).ToListAsync(token);

        var now = PartnerVisibility.AmmanNow();
        return rows.Select(row => new HubInquiryDto(row.Id.ToString(CultureInfo.InvariantCulture), row.From, row.Room,
            row.GroupSize, row.RequestedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            row.RequestedTime?.ToString("HH:mm", CultureInfo.InvariantCulture), row.GatherType == "other" ? row.TotalBudget : null, "total",
            row.Note, RequestStatus.Label(RequestExpiry.IsOver(row.Status, row.RequestedDate, row.RequestedTime, now) ? RequestStatus.Expired : row.Status), row.SessionId?.ToString(CultureInfo.InvariantCulture),
            row.Held, row.UpdatedAt, row.Replies, row.Messages,
            new HubInquiryPlanDto(row.Intent,
                row.Occasion ?? (row.GatherType switch { "activity" => "Group activity", "tourism" => "Group trip", "other" => "Event", _ => "Group meal" }),
                row.Place, row.Area, row.GatherType == "other" ? row.TotalBudget / row.GroupSize : null, row.GroupSize),
            row.OfferTotal is decimal total ? new EventQuoteDto(total, row.OfferIncludes, row.OfferVersion, row.OfferLines) : null)).ToList();
    }
}
