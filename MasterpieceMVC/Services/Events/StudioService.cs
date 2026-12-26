using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Events;

/// <summary>
/// Everything that changes an event studio. Each change locks the request first, so two clicks at the same moment run one after the other,
/// and names the version the person was reading, so nobody agrees to a basket they did not see.
/// </summary>
public sealed class StudioService(GatherDbContext db, StudioBasket baskets, StudioSignal signal)
{
    public const int MaxOpen = 5;
    private const string Moved = "This studio changed while you were looking at it. Here is the latest version.";
    private const string NotYourTurn = "It is the other side's turn now.";

    // ---------- opening ----------

    /// <summary>The customer opens a studio with an organiser who said yes. At most five are open for one event.</summary>
    public async Task<RoomResult> OpenAsync(int requestId, int userId, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        if (await RoomIdAsync(requestId, token) is not { } roomId || await RoomLock.TakeAsync(db, roomId, token) is null) return RoomResult.NotFound;
        if (await FindAsync(requestId, userId, token) is not { Side: EventStudio.Customer, Request: var request }) return RoomResult.NotFound;
        if (request.Studio is not null) return RoomResult.Ok;
        if (Closed(request) is { } closed) return RoomResult.Invalid(closed);
        var open = await db.EventStudios.CountAsync(row => row.Request.RoomId == roomId && row.Request.Status == RequestStatus.InProgress, token);
        if (open >= MaxOpen) return RoomResult.Conflict($"You already have {MaxOpen} open studios. Close one before you open another.");

        var now = DateTime.UtcNow;
        request.Studio = new EventStudio { OpenedAt = now, TurnSince = now };
        request.MoveTo(RequestStatus.InProgress, userId, "group", now, kind: "opened");
        Tell(request, EventStudio.Organiser, userId, "Your Event Studio is open. Fill the first basket");
        return await SaveAsync(transaction, request, token);
    }

    // ---------- the basket ----------

    /// <summary>Keeps the unsent basket and gives back the real prices. The other side only sees that work has started.</summary>
    public async Task<(RoomResult Result, PricedBasket? Basket, decimal Budget)> KeepAsync(int requestId, int userId, int version, IReadOnlyList<BasketLine> lines, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        if (await FindAsync(requestId, userId, token) is not { Request: { Studio: { } studio } request } mine) return (RoomResult.NotFound, null, 0);
        if (Turn(mine, version) is { } refused) return (refused, null, 0);

        var (current, before) = await CurrentAsync(request, token);
        var priced = await baskets.PriceAsync(request, mine.Side, lines, current, before, DateTime.UtcNow, token);
        var first = studio.DraftAt is null;
        studio.Draft = StudioBasket.Write(lines);
        studio.DraftAt = DateTime.UtcNow;
        if (first) studio.Stamp++;
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        if (first) await signal.ChangedAsync(request.Id, request.RoomId);
        return (RoomResult.Ok, priced, request.TotalBudget);
    }

    /// <summary>Saves the basket as the next version and gives the turn away. Sending means: I agree with this.</summary>
    public async Task<RoomResult> SendAsync(int requestId, int userId, int version, IReadOnlyList<BasketLine> lines, string? note, CancellationToken token)
    {
        note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (note?.Length > 500) return RoomResult.Invalid("Use at most 500 characters for your note.");
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        if (await FindAsync(requestId, userId, token) is not { Request: { Studio: { } studio } request } mine) return RoomResult.NotFound;
        if (Turn(mine, version) is { } refused) return refused;

        var now = DateTime.UtcNow;
        var organiser = mine.Side == EventStudio.Organiser;
        var (current, before) = await CurrentAsync(request, token);
        var priced = await baskets.PriceAsync(request, mine.Side, lines, current, before, now, token);
        if (priced.Problems.Count > 0) return RoomResult.Invalid(priced.Problems[0]);
        if (current is not null && current.Side != mine.Side && StudioBasket.PricesHold(current, now) && StudioBasket.Compare(before, priced.Lines).Count == 0)
            return RoomResult.Invalid(organiser ? "Nothing changed. Approve this version instead." : "Nothing changed. Confirm this version, or change something first.");
        var rules = await db.EventSettings.AsNoTracking().SingleOrDefaultAsync(row => row.PartnerId == request.PartnerId, token) ?? new EventSettings();
        if (!organiser && rules.MinimumOrder is { } minimum && priced.Total < minimum)
            return RoomResult.Invalid($"This organiser works from {minimum:0.##} JD. Add a little more.");
        if (organiser && await baskets.DayProblemAsync(request.PartnerId, request.RequestedDate, request.Id, token) is { } full)
            return RoomResult.Conflict(full);

        var next = (request.OfferVersion ?? 0) + 1;
        foreach (var line in priced.Lines) line.Version = next;
        db.OfferItems.AddRange(priced.Lines);
        db.EventProposals.Add(new EventProposal
        {
            RequestId = request.Id, Version = next, Side = mine.Side, AuthorId = userId, Total = priced.Total, Note = note, CreatedAt = now,
            CancellationPolicy = rules.CancellationPolicy, OrganiserApprovedAt = organiser ? now : null, CustomerApprovedAt = organiser ? null : now,
            ValidUntil = organiser ? ValidUntil(request, rules, now) : null
        });
        var includes = string.Join(", ", priced.Lines.Select(line => line.Label));
        (request.OfferVersion, request.OfferTotal, request.OfferDate, request.OfferedAt) = (next, priced.Total, request.RequestedDate, now);
        request.OfferIncludes = includes.Length > 2000 ? includes[..1999] + "…" : includes;
        request.MoveTo(RequestStatus.InProgress, userId, organiser ? "partner" : "group", now, kind: "offer");
        studio.GiveTurn(EventStudio.Other(mine.Side), now);
        Tell(request, studio.Turn, userId, organiser ? $"{request.Partner.Name} sent version {next}. Your turn" : $"Version {next} is waiting for you. Your turn");
        return await SaveAsync(transaction, request, token);
    }

    /// <summary>The organiser says yes to the customer's version. Only the customer can then confirm the event.</summary>
    public async Task<RoomResult> ApproveAsync(int requestId, int userId, int version, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        if (await FindAsync(requestId, userId, token) is not { Side: EventStudio.Organiser, Request: { Studio: { } studio } request } mine) return RoomResult.NotFound;
        if (Turn(mine, version) is { } refused) return refused;
        var (current, lines) = await CurrentAsync(request, token);
        if (current is not { Side: EventStudio.Customer }) return RoomResult.Invalid("There is no version of the customer to approve.");
        if (await StockProblemAsync(request, lines, token) is { } problem) return RoomResult.Conflict(problem);

        var now = DateTime.UtcNow;
        var rules = await db.EventSettings.AsNoTracking().SingleOrDefaultAsync(row => row.PartnerId == request.PartnerId, token) ?? new EventSettings();
        (current.OrganiserApprovedAt, current.ValidUntil, current.CancellationPolicy) = (now, ValidUntil(request, rules, now), rules.CancellationPolicy);
        request.MoveTo(RequestStatus.InProgress, userId, "partner", now, kind: "approved");
        studio.GiveTurn(EventStudio.Customer, now);
        Tell(request, EventStudio.Customer, userId, $"{request.Partner.Name} approved version {version}. You can confirm your event");
        return await SaveAsync(transaction, request, token);
    }

    /// <summary>Takes the turn back while the other side has not started. The version that was taken back can no longer be confirmed.</summary>
    public async Task<RoomResult> TakeBackAsync(int requestId, int userId, int version, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        if (await FindAsync(requestId, userId, token) is not { Request: { Studio: { } studio } request } mine) return RoomResult.NotFound;
        if (Closed(request) is { } closed) return RoomResult.Invalid(closed);
        if (studio.Turn == mine.Side || (request.OfferVersion ?? 0) != version) return RoomResult.Conflict(Moved);
        if (studio.DraftAt is not null) return RoomResult.Conflict("The other side has already started, so wait for their version.");
        var (current, _) = await CurrentAsync(request, token);
        // Only what I agreed to is mine to take back. Without this, the two could pull the turn from each other.
        if ((mine.Side == EventStudio.Organiser ? current?.OrganiserApprovedAt : current?.CustomerApprovedAt) is null || current is null)
            return RoomResult.Invalid("There is nothing to take back.");

        var now = DateTime.UtcNow;
        if (mine.Side == EventStudio.Organiser) (current.OrganiserApprovedAt, current.ValidUntil) = (null, null);
        else current.CustomerApprovedAt = null;
        request.MoveTo(RequestStatus.InProgress, userId, mine.Side == EventStudio.Organiser ? "partner" : "group", now, kind: "taken_back");
        studio.GiveTurn(mine.Side, now);
        return await SaveAsync(transaction, request, token);
    }

    // ---------- the end ----------

    /// <summary>
    /// The customer's final yes. The event, the organiser and then the requests are locked, always in this order, so one event gets one organiser
    /// and the last chairs of a day go to one event.
    /// </summary>
    public async Task<RoomResult> ConfirmAsync(int requestId, int userId, int version, decimal? extra, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        if (await RoomIdAsync(requestId, token) is not { } roomId || await RoomLock.TakeAsync(db, roomId, token) is not { } room) return RoomResult.NotFound;
        await db.Partners.FromSql($"SELECT * FROM partners WITH (UPDLOCK) WHERE id = (SELECT partner_id FROM partner_requests WHERE id = {requestId})")
            .AsNoTracking().Select(row => row.Id).ToListAsync(token);
        if (await FindAsync(requestId, userId, token) is not { Side: EventStudio.Customer, Request: { Studio: { } studio } request } mine) return RoomResult.NotFound;
        if (room.Stage is "final" or "done") return RoomResult.Conflict("This event already has an organiser.");
        if (Turn(mine, version) is { } refused) return refused;
        if (!RoomStageGuard.CanMove(room.Stage, "final")) return RoomResult.Invalid("This event cannot be confirmed now.");

        var now = DateTime.UtcNow;
        var (current, lines) = await CurrentAsync(request, token);
        if (current?.OrganiserApprovedAt is null) return RoomResult.Conflict("The organiser has not agreed to this version yet.");
        if (current.ValidUntil <= now) return RoomResult.Conflict("The prices of this version have run out. Send it back, and the organiser can renew it.");
        if (!await PartnerVisibility.PublicDirectory(db.Partners, PartnerVisibility.AmmanToday()).AnyAsync(row => row.Id == request.PartnerId, token))
            return RoomResult.Conflict("This organiser is not taking bookings on Gather right now.");
        if (await StockProblemAsync(request, lines, token) is { } problem) return RoomResult.Conflict(problem);
        var over = current.Total - request.TotalBudget;
        if (over > 0 && extra != over) return RoomResult.Invalid($"This is {over:0.##} JD above your budget. Agree to the extra amount first.");

        current.CustomerApprovedAt ??= now;
        current.ExtraAccepted = over > 0 ? over : null;
        request.Intent = "reservation";
        request.MoveTo(RequestStatus.Confirmed, userId, "group", now);
        (studio.Draft, studio.DraftAt) = (null, null);
        studio.Stamp++;
        room.Stage = "final";
        Tell(request, EventStudio.Organiser, userId, "The event is confirmed");

        // Each one is locked by its number. A search by event could also wait for the requests of other events. New ones cannot appear: the event is locked.
        var others = new List<PartnerRequest>();
        foreach (var id in await db.PartnerRequests.Where(row => row.RoomId == roomId && row.Id != requestId).Select(row => row.Id).ToListAsync(token))
        {
            var other = await db.PartnerRequests.FromSql($"SELECT * FROM partner_requests WITH (UPDLOCK) WHERE id = {id}").Include(row => row.Partner).Include(row => row.Studio).SingleAsync(token);
            if (other.Status is not (RequestStatus.New or RequestStatus.InProgress)) continue;
            others.Add(other);
            other.MoveTo(RequestStatus.Closed, userId, "group", now);
            if (other.Studio is { } closing) { (closing.Draft, closing.DraftAt) = (null, null); closing.Stamp++; }
            Tell(other, EventStudio.Organiser, userId, "The customer chose another organiser");
        }
        // Older events may have members from before. They learn that the plan stands.
        var members = await db.RoomMembers.Where(row => row.RoomId == roomId && row.Status == "joined" && row.UserId != null && row.UserId != userId)
            .Select(row => row.UserId!.Value).Distinct().ToListAsync(token);
        db.Notifications.AddRange(members.Select(member => new Notification
            { RoomId = roomId, UserId = member, ActorId = userId, Kind = "plan_locked", Title = "The event is confirmed", Detail = room.Name }));
        var saved = await SaveAsync(transaction, request, token);
        if (saved.Outcome == RoomOutcome.Ok) foreach (var other in others) await signal.ChangedAsync(other.Id, roomId);
        return saved;
    }

    /// <summary>
    /// Ends the work between these two. Before the confirmation either side may leave. After it, the reason is required and everyone who was invited hears it.
    /// </summary>
    public async Task<RoomResult> EndAsync(int requestId, int userId, string? reason, CancellationToken token)
    {
        reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (reason?.Length > 1000) return RoomResult.Invalid("Use at most 1000 characters for the reason.");
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        if (await RoomIdAsync(requestId, token) is not { } roomId || await RoomLock.TakeAsync(db, roomId, token) is not { } room) return RoomResult.NotFound;
        if (await FindAsync(requestId, userId, token) is not { Request: var request, Side: var side }) return RoomResult.NotFound;
        if (!RequestStatus.IsLive(request.Status)) return RoomResult.Conflict("This request has already ended.");
        if (request.Partner.Status != "active" && side == EventStudio.Organiser) return RoomResult.Forbidden("Your partner account is read-only.");
        if (room.Moderation != "active") return RoomResult.Invalid("This event is suspended while an admin reviews it.");

        var confirmed = request.Status == RequestStatus.Confirmed;
        if (confirmed && (room.Stage == "done" || request.RequestedDate < PartnerVisibility.AmmanToday())) return RoomResult.Conflict("This event is already over.");
        if (confirmed && reason is null) return RoomResult.Invalid("Write why you are cancelling.");

        var (now, customer) = (DateTime.UtcNow, side == EventStudio.Customer);
        request.MoveTo(customer ? RequestStatus.Withdrawn : confirmed ? RequestStatus.Cancelled : RequestStatus.Declined, userId, customer ? "group" : "partner", now, reason);
        if (request.Studio is { } studio) { (studio.Draft, studio.DraftAt) = (null, null); studio.Stamp++; }
        Tell(request, EventStudio.Other(side), userId, (confirmed, customer) switch
        {
            (true, true) => "The customer cancelled the event", (true, false) => $"{request.Partner.Name} cancelled your event",
            (false, true) => "The customer closed this request", _ => request.Studio is null ? $"{request.Partner.Name} cannot take your event" : $"{request.Partner.Name} left the studio"
        });
        if (confirmed)
        {
            var guests = await db.RoomMembers.Where(row => row.RoomId == roomId && row.Status == "joined" && row.UserId != null && row.Role != "manager")
                .Select(row => row.UserId!.Value).Distinct().ToListAsync(token);
            db.Notifications.AddRange(guests.Select(guest => new Notification
                { RoomId = roomId, UserId = guest, ActorId = userId, Kind = "plan_locked", Title = "The event was cancelled", Detail = room.Name }));
        }
        return await SaveAsync(transaction, request, token);
    }

    /// <summary>A chat line. The conversation service checks the sides again and tells the other one.</summary>
    public async Task<RoomResult> MessageAsync(int requestId, int userId, string? text, Requests.ConversationService conversations, CancellationToken token)
    {
        var result = await conversations.SendAsync(requestId, userId, text ?? "", token);
        if (result.Outcome != RoomOutcome.Ok) return result;
        await db.EventStudios.Where(row => row.RequestId == requestId).ExecuteUpdateAsync(update => update.SetProperty(row => row.Stamp, row => row.Stamp + 1), token);
        if (await RoomIdAsync(requestId, token) is { } roomId) await signal.ChangedAsync(requestId, roomId);
        return result;
    }

    // ---------- shared ----------

    internal sealed record Seat(PartnerRequest Request, string Side);

    /// <summary>The locked request and the side of this person. Null for everyone except the customer and the organiser.</summary>
    internal async Task<Seat?> FindAsync(int requestId, int userId, CancellationToken token)
    {
        if (await AccountRoles.IsAdministratorAsync(db, userId, token)) return null;
        var request = await db.PartnerRequests.FromSql($"SELECT * FROM partner_requests WITH (UPDLOCK,HOLDLOCK) WHERE id = {requestId}")
            .Include(row => row.Room).Include(row => row.Partner).Include(row => row.Studio)
            .SingleOrDefaultAsync(row => row.Room.GatherType == "other" && row.Partner.PartnerType == "events", token);
        if (request is null) return null;
        if (request.Partner.OwnerId == userId) return new(request, EventStudio.Organiser);
        return await IsCustomerAsync(db, request.RoomId, userId, token) ? new(request, EventStudio.Customer) : null;
    }

    public static Task<bool> IsCustomerAsync(GatherDbContext db, int roomId, int userId, CancellationToken token) =>
        db.RoomMembers.AnyAsync(row => row.RoomId == roomId && row.UserId == userId && row.Role == "manager" && row.Status == "joined", token);

    /// <summary>Why nothing can change here any more. Null while the two can still plan.</summary>
    internal static string? Closed(PartnerRequest request) => request switch
    {
        { Status: RequestStatus.New } => "The organiser has not answered yet.",
        { Status: RequestStatus.Confirmed } => "This event is confirmed, so the basket stays as it is.",
        { Status: not RequestStatus.InProgress } or { Room.Stage: "final" or "done" } => "This studio is closed.",
        { Partner.Status: not "active" } => "This organiser's account is paused.",
        { Room.Moderation: not "active" } => "This event is suspended while an admin reviews it.",
        _ => request.RequestedDate.ToDateTime(request.RequestedTime ?? TimeOnly.MaxValue) < PartnerVisibility.AmmanNow() ? "The day of this event has passed." : null
    };

    private static RoomResult? Turn(Seat mine, int version)
    {
        if (Closed(mine.Request) is { } closed) return RoomResult.Invalid(closed);
        if ((mine.Request.OfferVersion ?? 0) != version) return RoomResult.Conflict(Moved);
        return mine.Request.Studio!.Turn == mine.Side ? null : RoomResult.Conflict(NotYourTurn);
    }

    private async Task<string?> StockProblemAsync(PartnerRequest request, IReadOnlyList<OfferItem> lines, CancellationToken token)
    {
        if (await baskets.DayProblemAsync(request.PartnerId, request.RequestedDate, request.Id, token) is { } full) return full;
        var free = await baskets.FreeAsync(request.PartnerId, request.RequestedDate, request.Id, token);
        var missing = lines.FirstOrDefault(line => line.Kind == EventCatalog.Feature && free.TryGetValue(line.SourceId, out var left) &&
            EventCatalog.Pieces(line.Unit, line.Quantity, request.GroupSize) > left);
        return missing is null ? null : $"Only {Math.Max(0, free[missing.SourceId])} of {missing.Label} are still free on this day. Change the basket first.";
    }

    internal async Task<(EventProposal? Proposal, IReadOnlyList<OfferItem> Lines)> CurrentAsync(PartnerRequest request, CancellationToken token)
    {
        if (request.OfferVersion is not { } version) return (null, []);
        return (await db.EventProposals.SingleOrDefaultAsync(row => row.RequestId == request.Id && row.Version == version, token),
            await db.OfferItems.AsNoTracking().Where(row => row.RequestId == request.Id && row.Version == version).OrderBy(row => row.Id).ToListAsync(token));
    }

    /// <summary>The organiser's number of days, but never past the start of the event.</summary>
    private static DateTime ValidUntil(PartnerRequest request, EventSettings rules, DateTime now)
    {
        var start = request.RequestedDate.ToDateTime(request.RequestedTime ?? new TimeOnly(23, 59)) - (PartnerVisibility.AmmanNow() - now);
        var end = now.AddDays(rules.OfferDays);
        return end < start ? end : start;
    }

    private Task<int?> RoomIdAsync(int requestId, CancellationToken token) =>
        db.PartnerRequests.Where(row => row.Id == requestId).Select(row => (int?)row.RoomId).SingleOrDefaultAsync(token);

    private void Tell(PartnerRequest request, string side, int actorId, string title) => db.Notifications.Add(new Notification
    {
        RequestId = request.Id, RoomId = request.RoomId, ActorId = actorId, Kind = "offer", Title = title.Length > 140 ? title[..139] + "…" : title, Detail = request.Room.Name,
        PartnerId = side == EventStudio.Organiser ? request.PartnerId : null,
        UserId = side == EventStudio.Organiser ? request.Partner.OwnerId : request.RequestedBy
    });

    private async Task<RoomResult> SaveAsync(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction, PartnerRequest request, CancellationToken token)
    {
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        await signal.ChangedAsync(request.Id, request.RoomId);
        return RoomResult.Ok;
    }
}
