using System.Text.Json;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Events;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Events;

/// <summary>The first contact: which organisers can take the event, sending them the request, and their yes or no.</summary>
public sealed class EventBriefService(GatherDbContext db, StudioBasket baskets, StudioSignal signal)
{
    /// <summary>The customer's page: the organisers to ask, the answers, and the open studios next to each other. Only the customer sees it.</summary>
    public async Task<EventOverviewViewModel?> OverviewAsync(int roomId, int userId, CancellationToken token)
    {
        if (!await IsCustomerAsync(roomId, userId, token)) return null;
        var room = await db.Rooms.AsNoTracking().Include(row => row.City).Include(row => row.Occasion)
            .SingleOrDefaultAsync(row => row.Id == roomId && row.GatherType == "other", token);
        if (room is null) return null;

        var rows = await db.PartnerRequests.AsNoTracking().Where(row => row.RoomId == roomId && row.Partner.PartnerType == "events").OrderBy(row => row.Id)
            .Select(row => new
            {
                row.Id, row.PartnerId, Partner = row.Partner.Name, row.Partner.Tagline, row.Status, row.RequestedDate, row.RequestedTime, row.OfferVersion, row.OfferTotal, Turn = row.Studio == null ? null : row.Studio.Turn,
                Started = row.Studio != null && row.Studio.DraftAt != null,
                Current = row.Proposals.Where(version => version.Version == row.OfferVersion).Select(version => new { version.Side, version.OrganiserApprovedAt, version.ValidUntil }).FirstOrDefault(),
                Lines = row.OfferItems.Where(line => line.Version == row.OfferVersion).OrderBy(line => line.Id).ToList(),
                Reason = row.Events.Where(line => line.ToStatus == row.Status && line.Reason != null).OrderByDescending(line => line.Id).Select(line => line.Reason).FirstOrDefault()
            }).AsSplitQuery().ToListAsync(token);
        var now = PartnerVisibility.AmmanNow();
        var canPlan = Problem(room) is null;
        var asked = rows.Select(row => row.PartnerId).ToHashSet();
        var organisers = canPlan ? (await OrganisersAsync(room, token)).Where(row => !asked.Contains(row.Id)).ToList() : [];
        return new EventOverviewViewModel
        {
            RoomId = room.Id, RoomName = room.Name, Occasion = room.Occasion?.Name ?? "Event", City = room.City?.Name, Area = room.Area, Note = room.Note,
            Date = room.StartDate, Time = room.EventTime, Budget = room.EventBudget ?? 0, Guests = room.GuestCount ?? 0,
            Confirmed = room.Stage is "final" or "done", CanPlan = canPlan, Organisers = organisers, MaxOpen = StudioService.MaxOpen,
            Studios = rows.Select(row => new EventStudioCard(row.Id, row.PartnerId, row.Partner, row.Tagline,
                RequestExpiry.IsOver(row.Status, row.RequestedDate, row.RequestedTime, now) ? RequestStatus.Expired : row.Status,
                row.Turn, row.Started, row.OfferVersion, row.OfferTotal, row.Current?.OrganiserApprovedAt is not null, row.Current?.ValidUntil, row.Lines, row.Reason)).ToList()
        };
    }

    /// <summary>Every organiser who serves the city and is free on the day.</summary>
    private async Task<IReadOnlyList<EventOrganiserChoice>> OrganisersAsync(Room room, CancellationToken token)
    {
        if (room.CityId is not { } cityId) return [];
        var rows = await PartnerVisibility.PublicDirectory(db.Partners.AsNoTracking(), PartnerVisibility.AmmanToday())
            .Where(row => row.PartnerType == "events" && row.AcceptGroups && !row.ClosedDays.Any(day => day.ClosedOn == room.StartDate))
            .Select(row => new
            {
                row.Id, row.OwnerId, row.Name, row.Tagline, row.CityId, City = row.City.Name, row.ServiceCityIdsJson, row.MaxGroup,
                Photo = db.GalleryPhotos.Where(photo => photo.EventPackage!.PartnerId == row.Id && !photo.EventPackage.IsHidden || photo.PartnerEvent!.PartnerId == row.Id)
                    .Where(photo => photo.Url != null).OrderBy(photo => photo.Id).Select(photo => photo.Url).FirstOrDefault(),
                Packages = db.EventPackages.Count(item => item.PartnerId == row.Id && !item.IsHidden),
                PerDay = db.EventSettings.Where(rules => rules.PartnerId == row.Id).Select(rules => (byte?)rules.EventsPerDay).FirstOrDefault(),
                Minimum = db.EventSettings.Where(rules => rules.PartnerId == row.Id).Select(rules => rules.MinimumOrder).FirstOrDefault(),
                Booked = db.PartnerRequests.Count(request => request.PartnerId == row.Id && request.RequestedDate == room.StartDate && request.Status == RequestStatus.Confirmed)
            }).ToListAsync(token);
        var ids = rows.Select(row => row.Id).ToList();
        var items = (await db.EventFeatures.AsNoTracking().Where(item => ids.Contains(item.PartnerId) && !item.IsHidden)
            .Select(item => new { item.PartnerId, item.Category }).ToListAsync(token)).ToLookup(item => item.PartnerId, item => item.Category);
        return rows.Where(row => row.OwnerId != room.CreatedBy && EventCoverage.Covers(row.CityId, row.ServiceCityIdsJson, cityId) &&
                row.Booked < (row.PerDay ?? 1) && (row.MaxGroup is null || room.GuestCount is null || row.MaxGroup >= room.GuestCount))
            .OrderByDescending(row => row.Packages + items[row.Id].Count() > 0).ThenBy(row => row.Name)
            .Select(row => new EventOrganiserChoice(row.Id, row.Name, row.Tagline, row.City, row.Photo,
                EventCatalog.Categories.Where(category => items[row.Id].Contains(category.Id)).ToList(), row.Packages + items[row.Id].Count(), row.Minimum)).ToList();
    }

    /// <summary>Sends the request to the chosen organisers. More can be asked later, each of them once.</summary>
    public async Task<(RoomResult Result, int Sent)> SendAsync(int roomId, int userId, IReadOnlyCollection<int> partnerIds, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var room = await RoomLock.TakeAsync(db, roomId, token);
        if (room is not { GatherType: "other" } || !await IsCustomerAsync(roomId, userId, token)) return (RoomResult.NotFound, 0);
        if (Problem(room) is { } problem) return (RoomResult.Invalid(problem), 0);
        if (partnerIds.Count == 0) return (RoomResult.Invalid("Choose at least one organiser."), 0);

        var asked = await db.PartnerRequests.Where(row => row.RoomId == roomId).Select(row => row.PartnerId).ToListAsync(token);
        var chosen = (await OrganisersAsync(room, token)).Where(row => partnerIds.Contains(row.Id) && !asked.Contains(row.Id)).Select(row => row.Id).ToList();
        if (chosen.Count == 0) return (RoomResult.Conflict("These organisers were asked already, or are not free any more."), 0);
        var owners = await db.Partners.Where(row => chosen.Contains(row.Id)).Select(row => new { row.Id, row.OwnerId }).ToListAsync(token);
        foreach (var partner in owners)
        {
            var request = new PartnerRequest
            {
                RoomId = roomId, PartnerId = partner.Id, RequestedBy = userId, Intent = "brief", RequestedDate = room.StartDate, RequestedTime = room.EventTime,
                GroupSize = room.GuestCount!.Value, TotalBudget = room.EventBudget!.Value, Note = room.Note
            };
            db.PartnerRequests.Add(request.Created(userId));
            db.Notifications.Add(new Notification
            {
                Request = request, RoomId = roomId, PartnerId = partner.Id, UserId = partner.OwnerId, ActorId = userId, Kind = "request_status", Title = "New event request", Detail = room.Name
            });
        }
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return (RoomResult.Ok, owners.Count);
    }

    /// <summary>The organiser wants to plan this event. The customer then decides whose studio to open.</summary>
    public async Task<RoomResult> AcceptAsync(int requestId, int ownerId, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var request = await db.PartnerRequests.FromSql($"SELECT * FROM partner_requests WITH (UPDLOCK,HOLDLOCK) WHERE id = {requestId}")
            .Include(row => row.Partner).Include(row => row.Room)
            .SingleOrDefaultAsync(row => row.Partner.OwnerId == ownerId && row.Partner.PartnerType == "events" && row.Room.GatherType == "other", token);
        if (request is null) return RoomResult.NotFound;
        if (request.Partner.Status != "active") return RoomResult.Forbidden("Your partner account is read-only.");
        if (request.Status != RequestStatus.New || RequestExpiry.IsOver(request.Status, request.RequestedDate, request.RequestedTime, PartnerVisibility.AmmanNow()))
            return RoomResult.Conflict("This request can no longer be accepted.");
        if (request.Room.Moderation != "active") return RoomResult.Invalid("This event is suspended while an admin reviews it.");
        if (await baskets.DayProblemAsync(request.PartnerId, request.RequestedDate, requestId, token) is not null)
            return RoomResult.Conflict("You are closed or fully booked on this day. Change your calendar first, or decline.");

        request.MoveTo(RequestStatus.InProgress, ownerId, "partner", DateTime.UtcNow);
        db.Notifications.Add(new Notification
        {
            RequestId = requestId, RoomId = request.RoomId, UserId = request.RequestedBy, ActorId = ownerId, Kind = "offer",
            Title = "An organiser wants to plan your event", Detail = request.Partner.Name
        });
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        await signal.ChangedAsync(requestId, request.RoomId);
        return RoomResult.Ok;
    }

    private static string? Problem(Room room) => room switch
    {
        { Moderation: not "active" } => "This event is suspended while an admin reviews it.",
        { Stage: "final" or "done" } => "This event already has an organiser.",
        { EventBudget: null } or { GuestCount: null } or { CityId: null } => "This event has no city, budget or number of guests, so it cannot be sent.",
        _ => room.StartDate.ToDateTime(room.EventTime ?? TimeOnly.MaxValue) < PartnerVisibility.AmmanNow() ? "The day of this event has passed." : null
    };

    private async Task<bool> IsCustomerAsync(int roomId, int userId, CancellationToken token) =>
        !await AccountRoles.IsAdministratorAsync(db, userId, token) && await StudioService.IsCustomerAsync(db, roomId, userId, token);
}

/// <summary>The cities an organiser works in. Without a choice that is only the home city.</summary>
public sealed class EventCoverage(GatherDbContext db)
{
    public static bool Covers(int home, string? coverage, int? eventCity) => eventCity is int id && Cities(home, coverage).Contains(id);

    public async Task<IReadOnlyList<int>?> GetAsync(int partnerId, int userId, CancellationToken token)
    {
        var partner = await Owned(partnerId, userId).AsNoTracking().SingleOrDefaultAsync(token);
        return partner is null ? null : Cities(partner.CityId, partner.ServiceCityIdsJson);
    }

    public async Task<RoomResult> SaveAsync(int partnerId, int userId, IReadOnlyList<int>? ids, CancellationToken token)
    {
        var partner = await Owned(partnerId, userId).SingleOrDefaultAsync(token);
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

    private IQueryable<Partner> Owned(int partnerId, int userId) =>
        db.Partners.Where(row => row.Id == partnerId && row.OwnerId == userId && row.PartnerType == "events" && !AccountRoles.AdministratorIds(db).Contains(userId));

    private static IReadOnlyList<int> Cities(int home, string? coverage)
    {
        if (coverage is null) return [home];
        try { return JsonSerializer.Deserialize<int[]>(coverage) ?? []; }
        catch (JsonException) { return []; }
    }
}
