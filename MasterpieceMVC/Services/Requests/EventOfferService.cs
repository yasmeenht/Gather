using System.Text.Json;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Dtos.Requests;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Requests;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Requests;

public sealed class EventOfferService(GatherDbContext db)
{
    private const decimal MaxAmount = 99_999_999.99m;

    public async Task<RoomResult> SendBriefAsync(int roomId, int userId, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var room = await db.Rooms.FromSql($"SELECT * FROM rooms WITH (UPDLOCK,HOLDLOCK) WHERE id = {roomId}")
            .SingleOrDefaultAsync(row => row.GatherType == "other", token);
        var member = await RoleAsync(roomId, userId, token);
        if (room is null || member is null) return RoomResult.NotFound;
        if (member != "manager") return RoomResult.Forbidden("Only the room manager can send the brief.");
        if (room.Moderation != "active" || room.Stage is "final" or "done" || room.StartDate < PartnerVisibility.AmmanToday())
            return RoomResult.Invalid("This event can no longer send a brief.");
        if (room.EventBudget is not decimal budget || room.GuestCount is not short guests)
            return RoomResult.Invalid("Add an event budget and guest count first.");
        if (await db.PartnerRequests.AnyAsync(row => row.RoomId == roomId, token))
            return RoomResult.Conflict("You already sent this event brief.");

        if (room.CityId is not int cityId) return RoomResult.Invalid("Choose an event city before sending the brief.");

        var partners = (await PartnerVisibility.PublicDirectory(db.Partners, PartnerVisibility.AmmanToday())
            .Where(row => row.PartnerType == "events" && row.AcceptGroups && !row.ClosedDays.Any(day => day.ClosedOn == room.StartDate)).Select(row => new { row.Id, row.OwnerId, row.CityId, row.ServiceCityIdsJson }).ToListAsync(token))
            .Where(row => Covers(row.CityId, row.ServiceCityIdsJson, cityId)).ToList();
        if (partners.Count == 0)
        {
            var city = await db.Cities.Where(row => row.Id == cityId).Select(row => row.Name).SingleOrDefaultAsync(token);
            return RoomResult.Invalid(city is null ? "No available organiser serves this city." : $"No available organiser serves {city}.");
        }

        foreach (var partner in partners)
        {
            var request = new PartnerRequest
            {
                RoomId = roomId, PartnerId = partner.Id, RequestedBy = userId, Intent = "brief",
                RequestedDate = room.StartDate, GroupSize = guests, TotalBudget = budget, Note = room.Note
            };
            db.PartnerRequests.Add(request.Created(userId));
            db.Notifications.Add(new Notification
            {
                Request = request, RoomId = roomId, PartnerId = partner.Id, UserId = partner.OwnerId,
                ActorId = userId, Kind = "request_status", Title = "New event brief", Detail = room.Name
            });
        }
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return RoomResult.Ok;
    }

    public async Task<RoomResult> SaveOfferAsync(int partnerId, int requestId, int userId, EventOfferInput input, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var request = await LockedRequest(requestId).Include(row => row.Room).Include(row => row.Partner)
            .SingleOrDefaultAsync(row => row.PartnerId == partnerId && row.Partner.OwnerId == userId, token);
        if (request is null) return RoomResult.NotFound;
        if (!CanOffer(request))
            return RoomResult.Invalid("This brief can no longer receive offers.");
        if (input.Lines.Any(line => line is null || line.Kind is not ("package" or "feature")))
            return RoomResult.Invalid("Choose a package or feature for every line.");
        if (input.Lines.Count(line => line.Kind == "package") != 1)
            return RoomResult.Invalid("Choose exactly one package.");

        var packageId = input.Lines.Single(line => line.Kind == "package").SourceId;
        var package = await db.EventPackages.AsNoTracking().SingleOrDefaultAsync(row =>
            row.Id == packageId && row.PartnerId == partnerId && !row.IsHidden, token);
        var featureIds = input.Lines.Where(line => line.Kind == "feature").Select(line => line.SourceId).Distinct().ToArray();
        var features = await db.EventFeatures.AsNoTracking().Where(row => row.PartnerId == partnerId &&
            !row.IsHidden && featureIds.Contains(row.Id)).ToDictionaryAsync(row => row.Id, token);
        if (package is null || features.Count != featureIds.Length)
            return RoomResult.Invalid("Choose visible packages and features from your own event profile.");

        var version = (request.OfferVersion ?? 0) + 1;
        var lines = input.Lines.Select(line =>
        {
            var isPackage = line.Kind == "package";
            var feature = isPackage ? null : features[line.SourceId];
            var unit = feature?.Unit ?? "per_event";
            var price = feature?.Price ?? package.Price;
            return new OfferItem
            {
                RequestId = requestId, Version = version, Kind = line.Kind, SourceId = line.SourceId,
                Label = feature?.Name ?? package.Title, UnitPrice = price, Unit = unit, Quantity = line.Quantity,
                Note = line.Note?.Trim(),
                LineTotal = price * line.Quantity * (unit == "per_guest" ? request.Room.GuestCount!.Value : 1)
            };
        }).ToArray();
        var total = lines.Sum(line => line.LineTotal);
        if (total <= 0 || total > MaxAmount) return RoomResult.Invalid("The offer total is out of range.");

        var now = DateTime.UtcNow;
        request.OfferTotal = total;
        request.OfferIncludes = string.Join(", ", lines.Select(line => line.Label));
        if (request.OfferIncludes.Length > 2000) request.OfferIncludes = request.OfferIncludes[..1999] + "…";
        request.OfferDate = request.Room.StartDate;
        request.OfferedAt = now;
        request.OfferVersion = version;
        request.MoveTo(RequestStatus.InProgress, userId, "partner", now, kind: "offer");
        db.OfferItems.AddRange(lines);
        db.RequestMessages.Add(new RequestMessage
        {
            RequestId = requestId, SenderId = userId, Side = "partner", OfferVersion = version,
            Body = $"Offer version {version} · {total:0.##} JD total"
        });
        var recipients = await db.RoomMembers.Where(row => row.RoomId == request.RoomId && row.Status == "joined" && row.UserId != null)
            .Select(row => row.UserId!.Value).Distinct().ToListAsync(token);
        db.Notifications.AddRange(recipients.Select(recipient => Notice(request, userId, recipient, "offer", "New event offer")));
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return RoomResult.Ok;
    }

    public async Task<EventOffersDto?> GetAsync(int roomId, int userId, CancellationToken token)
    {
        var role = await RoleAsync(roomId, userId, token);
        if (role is null or "guest") return null;
        var room = await db.Rooms.AsNoTracking().Where(row => row.Id == roomId && row.GatherType == "other")
            .Select(row => new { row.EventBudget, row.GuestCount, row.StartDate, row.Stage, row.Moderation, row.CityId,
                Occasion = row.Occasion == null ? "Event" : row.Occasion.Name }).SingleOrDefaultAsync(token);
        if (room is null) return null;

        var requests = await db.PartnerRequests.AsNoTracking()
            .Where(row => row.RoomId == roomId && row.Partner.PartnerType == "events")
            .OrderBy(row => row.OfferTotal).ThenBy(row => row.Id)
            .Include(row => row.Room).Include(row => row.Partner)
            .ToListAsync(token);
        var canEdit = role == "manager" && room.Moderation == "active" && room.Stage is not ("final" or "done") &&
            room.StartDate >= PartnerVisibility.AmmanToday();
        var offers = new List<EventOfferDto>();
        foreach (var request in requests.Where(row => row.OfferVersion.HasValue && row.OfferTotal.HasValue && row.OfferDate.HasValue))
        {
            var lines = await ReadLinesAsync(request.Id, request.OfferVersion!.Value, token);
            var package = lines.FirstOrDefault(line => line.Kind == "package");
            var photos = package is null ? [] : await db.GalleryPhotos.AsNoTracking().Where(photo =>
                    photo.EventPackageId == package.SourceId && photo.EventPackage!.PartnerId == request.PartnerId)
                .OrderBy(photo => photo.SortOrder).ThenBy(photo => photo.Id)
                .Select(photo => new EventPhotoDto(photo.Id, photo.Url, photo.Scene, photo.Palette, photo.Caption)).ToListAsync(token);
            var features = await db.EventFeatures.AsNoTracking().Where(row => row.PartnerId == request.PartnerId && !row.IsHidden)
                .OrderBy(row => row.Name).Select(row => new EventFeatureDto(row.Id, row.Name, row.Price, row.Unit, row.IsHidden)).ToListAsync(token);
            bool canChange = canEdit && CanOffer(request) && request.Partner.AcceptGroups &&
                Covers(request.Partner.CityId, request.Partner.ServiceCityIdsJson, room.CityId);
            offers.Add(new(request.Id, request.Partner.Name, request.OfferVersion!.Value, request.OfferTotal!.Value,
                request.OfferDate!.Value, lines, photos, features)
            {
                CanRequestChanges = canChange,
                CanAccept = canChange && request.Status == "in_progress" && request.OfferDate == room.StartDate &&
                    RoomStageGuard.CanMove(room.Stage, "final")
            });
        }

        return new(room.Occasion, room.StartDate, room.EventBudget ?? 0, room.GuestCount ?? 0, requests.Count,
            canEdit && requests.Count == 0 && room.CityId.HasValue && room.EventBudget.HasValue && room.GuestCount.HasValue,
            offers.Any(offer => offer.CanRequestChanges), offers);
    }

    public async Task<RoomResult> AcceptAsync(int roomId, int requestId, int userId, CancellationToken token, int? version = null)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var room = await db.Rooms.FromSql($"SELECT * FROM rooms WITH (UPDLOCK,HOLDLOCK) WHERE id = {roomId}")
            .SingleOrDefaultAsync(row => row.GatherType == "other", token);
        var role = await RoleAsync(roomId, userId, token);
        if (room is null || role is null || role == "guest") return RoomResult.NotFound;
        if (role != "manager") return RoomResult.Forbidden("Only the room manager can accept an offer.");
        if (room.Stage is "final" or "done") return RoomResult.Conflict("An offer has already been accepted.");
        if (room.Moderation != "active" || !RoomStageGuard.CanMove(room.Stage, "final"))
            return RoomResult.Invalid("This event cannot move to the final plan.");

        var offers = await db.PartnerRequests
            .FromSql($"SELECT * FROM partner_requests WITH (UPDLOCK,HOLDLOCK) WHERE room_id = {roomId} AND status IN ('new', 'in_progress', 'confirmed')")
            .Include(row => row.Partner).ToListAsync(token);
        var chosen = offers.SingleOrDefault(row => row.Id == requestId);
        if (chosen is null) return RoomResult.NotFound;
        if (!CanOffer(chosen) || chosen.OfferDate != room.StartDate || chosen.Status != "in_progress" || chosen.OfferVersion is null ||
            chosen.OfferTotal is null || chosen.OfferDate is null)
            return RoomResult.Invalid("Choose a submitted event offer.");

        // Lock coverage until the acceptance commits so an owner edit cannot race this decision.
        var organiser = (await db.Partners.FromSql($"SELECT * FROM partners WITH (UPDLOCK,HOLDLOCK) WHERE id = {chosen.PartnerId}")
            .AsNoTracking().ToListAsync(token)).SingleOrDefault();
        if (organiser is null || !Covers(organiser.CityId, organiser.ServiceCityIdsJson, room.CityId) ||
            !await PartnerVisibility.PublicDirectory(db.Partners, PartnerVisibility.AmmanToday())
                .AnyAsync(p => p.Id == chosen.PartnerId && p.AcceptGroups, token))
            return RoomResult.Conflict("This organiser no longer serves the event city.");

        // The request is locked. A legacy client can only ever accept the original quote.
        // Never silently substitute a revision for the price the manager reviewed.
        if (chosen.OfferVersion != (version ?? 1))
            return RoomResult.Conflict("The offer changed. Review the latest price and details before accepting.");

        var now = DateTime.UtcNow;
        chosen.Intent = "reservation";
        chosen.MoveTo(RequestStatus.Confirmed, userId, "group", now);
        room.Stage = "final";
        foreach (var other in offers.Where(row => row.Id != requestId))
        {
            other.MoveTo(RequestStatus.Closed, userId, "group", now);
            db.Notifications.Add(Notice(other, userId, other.Partner.OwnerId, "request_status",
                "Another offer was accepted", other.PartnerId));
        }
        var recipients = await db.RoomMembers.Where(row =>
            row.RoomId == roomId && row.Status == "joined" && row.UserId != null && row.UserId != userId)
            .Select(row => row.UserId!.Value).Distinct().ToListAsync(token);
        db.Notifications.AddRange(recipients.Select(recipient => new Notification
        {
            RoomId = roomId, UserId = recipient, ActorId = userId, Kind = "plan_locked",
            Title = "The event plan is locked", Detail = room.Name
        }));
        db.Notifications.Add(Notice(chosen, userId, chosen.Partner.OwnerId, "request_status",
            "Your event offer was accepted", chosen.PartnerId));

        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return RoomResult.Ok;
    }

    public async Task<RoomResult> RequestChangeAsync(int roomId, int requestId, int userId, EventOfferChangeInput input, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var role = await RoleAsync(roomId, userId, token);
        if (role is null or "guest") return RoomResult.NotFound;
        var request = await LockedRequest(requestId).Include(row => row.Room).Include(row => row.Partner)
            .SingleOrDefaultAsync(row => row.RoomId == roomId && row.Room.GatherType == "other", token);
        if (request is null) return RoomResult.NotFound;
        if (role != "manager") return RoomResult.Forbidden("Only the room manager can request offer changes.");
        if (!CanOffer(request) || request.OfferVersion is not int version)
            return RoomResult.Invalid("This offer can no longer be changed.");
        if (input.AddFeatureId.HasValue == input.RemoveItemId.HasValue)
            return RoomResult.Invalid("Choose one extra to add or remove.");

        var label = input.AddFeatureId.HasValue
            ? await db.EventFeatures.Where(row => row.Id == input.AddFeatureId &&
                    row.PartnerId == request.PartnerId && !row.IsHidden).Select(row => row.Name).SingleOrDefaultAsync(token)
            : await db.OfferItems.Where(row => row.Id == input.RemoveItemId && row.RequestId == requestId &&
                    row.Version == version && row.Kind == "feature").Select(row => row.Label).SingleOrDefaultAsync(token);
        if (label is null) return RoomResult.Invalid("Choose an available extra from this offer.");
        var text = input.AddFeatureId.HasValue ? $"Could you add {label} to the offer?" : $"Could you remove {label} from the offer?";
        db.RequestMessages.Add(new RequestMessage { RequestId = requestId, SenderId = userId, Side = "group", Body = text });
        db.Notifications.Add(Notice(request, userId, request.Partner.OwnerId, "reply", "Offer change requested", request.PartnerId));
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return RoomResult.Ok;
    }

    public async Task<IReadOnlyList<int>?> GetCoverageAsync(int partnerId, int userId, CancellationToken token)
    {
        var partner = await OwnedOrganisers(partnerId, userId).AsNoTracking().SingleOrDefaultAsync(token);
        return partner is null ? null : CoveredCities(partner.CityId, partner.ServiceCityIdsJson);
    }

    public async Task<RoomResult> SaveCoverageAsync(int partnerId, int userId, IReadOnlyList<int>? ids, CancellationToken token)
    {
        var partner = await OwnedOrganisers(partnerId, userId).SingleOrDefaultAsync(token);
        if (partner is null) return RoomResult.NotFound;
        if (partner.Status != "active") return RoomResult.Forbidden("Your partner account is read-only.");
        if (ids is null || ids.Count > 30 || ids.Any(id => id <= 0) || ids.Distinct().Count() != ids.Count)
            return RoomResult.Invalid("Provide up to 30 distinct service cities.");
        var cities = ids.ToArray();
        if (await db.Cities.CountAsync(city => cities.Contains(city.Id), token) != cities.Length)
            return RoomResult.Invalid("Select existing cities only.");
        partner.ServiceCityIdsJson = JsonSerializer.Serialize(cities.Order());
        await db.SaveChangesAsync(token);
        return RoomResult.Ok;
    }

    private IQueryable<Partner> OwnedOrganisers(int partnerId, int userId) =>
        db.Partners.Where(p => p.Id == partnerId && p.OwnerId == userId && p.PartnerType == "events" &&
            !AccountRoles.AdministratorIds(db).Contains(userId));

    internal static bool Covers(int home, string? coverage, int? eventCity) =>
        eventCity is int id && CoveredCities(home, coverage).Contains(id);

    private static IReadOnlyList<int> CoveredCities(int home, string? coverage)
    {
        if (coverage is null) return [home];
        try { return JsonSerializer.Deserialize<int[]>(coverage) ?? []; }
        catch (JsonException) { return []; }
    }

    internal Task<List<EventOfferLineDto>> ReadLinesAsync(int requestId, int version, CancellationToken token) =>
        db.OfferItems.AsNoTracking().Where(row => row.RequestId == requestId && row.Version == version)
            .OrderBy(row => row.Id).Select(row => new EventOfferLineDto(row.Id, row.Kind, row.SourceId, row.Label,
                row.UnitPrice, row.Unit, row.Quantity, row.Note, row.LineTotal)).ToListAsync(token);

    private async Task<string?> RoleAsync(int roomId, int userId, CancellationToken token)
    {
        if (await AccountRoles.IsAdministratorAsync(db, userId, token)) return null;
        return await db.RoomMembers.Where(row => row.RoomId == roomId && row.UserId == userId && row.Status == "joined")
            .Select(row => row.Role).SingleOrDefaultAsync(token);
    }

    private IQueryable<PartnerRequest> LockedRequest(int id) =>
        db.PartnerRequests.FromSql($"SELECT * FROM partner_requests WITH (UPDLOCK,HOLDLOCK) WHERE id = {id}");

    private static bool CanOffer(PartnerRequest request) => request.Intent == "brief" && request.Status is "new" or "in_progress" &&
        request.Partner.Status == "active" && request.Room.GatherType == "other" &&
        request.GroupSize > 0 && request.Room.GuestCount == request.GroupSize && request.Room.StartDate == request.RequestedDate &&
        request.Room.StartDate >= PartnerVisibility.AmmanToday() &&
        request.Room.Moderation == "active" && request.Room.Stage is not ("final" or "done");

    private static Notification Notice(PartnerRequest request, int sender, int recipient, string kind, string title, int? partnerId = null) =>
        new() { RequestId = request.Id, RoomId = request.RoomId, PartnerId = partnerId, ActorId = sender,
            UserId = recipient, Kind = kind, Title = title, Detail = request.Room.Name };
}
