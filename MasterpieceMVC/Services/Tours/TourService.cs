using MasterpieceMVC.Data;
using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Models.ViewModels.Partners;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Tours;

/// <summary>
/// The tours of a guide and their fixed dates. HubService.WriteAsync locks the guide's row around every change, and a confirmation
/// takes the same lock. So a date can never be added at the moment a group is confirmed for the same hours.
/// </summary>
public sealed class TourService(GatherDbContext db)
{
    // ---------- one tour ----------

    /// <summary>A new tour, an existing one, a copy, or a tour that starts from a place the guide listed before tours existed.</summary>
    public async Task<TourEditorViewModel?> EditorAsync(Partner partner, int? id, int? copy, int? place, CancellationToken token)
    {
        if (partner.PartnerType != "guide") return null;
        var input = new TourInput { MaxGroup = partner.MaxGroup ?? 10, MinGroup = partner.MinGroup ?? 1 };
        string? photo = null;
        if ((id ?? copy) is { } source)
        {
            var tour = await Mine(partner).AsNoTracking().Include(row => row.Stops).SingleOrDefaultAsync(row => row.ListingId == source, token);
            if (tour is null) return null;
            var stops = tour.Stops.OrderBy(row => row.Position).ToList();
            var words = await db.ListingTags.Where(row => row.ListingId == source).Select(row => new { row.Tag.Name, row.Tag.Kind }).ToListAsync(token);
            input = new TourInput
            {
                Name = id is null ? (tour.Name.Length > 112 ? tour.Name[..112] : tour.Name) + " (copy)" : tour.Name, Summary = tour.Summary, Stops = [.. stops.Select(row => row.PlaceId)], Notes = [.. stops.Select(row => row.Note)],
                Hours = tour.DurationMinutes / 60m, FixedDates = tour.FixedDates, GroupPrice = tour.GroupPrice, PersonPrice = tour.PersonPrice, EntryIncluded = tour.EntryIncluded,
                MinGroup = tour.MinGroup, MaxGroup = tour.MaxGroup, MeetingPoint = tour.MeetingPoint, Transport = tour.Transport, Included = tour.Included, NotIncluded = tour.NotIncluded,
                Traits = [.. words.Where(row => row.Kind != "language").Select(row => row.Name)], Languages = [.. words.Where(row => row.Kind == "language").Select(row => row.Name)]
            };
            // Two tours never share an uploaded file, because removing it from one would empty the other.
            photo = id is null ? null : tour.PhotoUrl;
        }
        else if (place is { } listed)
        {
            var old = await db.GuidePlaces.AsNoTracking().Include(row => row.Place).SingleOrDefaultAsync(row => row.ListingId == listed && row.PartnerId == partner.Id, token);
            if (old is null) return null;
            input.Name = $"A day in {old.Place.Name}";
            input.Stops = [old.PlaceId];
            input.Summary = old.Notes ?? "";
            input.Hours = old.DurationHours is >= 0.5m and <= 14 ? old.DurationHours : null;
            if (old.RateUnit != "hour") input.GroupPrice = old.Rate;
            else if (input.Hours is { } hours) input.GroupPrice = Math.Round(old.Rate * hours, 2);
        }
        return await EditorAsync(partner, id, input, photo, token);
    }

    /// <summary>The same page with what the guide typed, after a mistake.</summary>
    public async Task<TourEditorViewModel?> EditorAsync(Partner partner, int? id, TourInput input, CancellationToken token)
    {
        if (partner.PartnerType != "guide") return null;
        TourPackage? tour = null;
        if (id is { } tourId)
        {
            tour = await Mine(partner).AsNoTracking().Include(row => row.Stops).SingleOrDefaultAsync(row => row.ListingId == tourId, token);
            if (tour is null) return null;
            if (await InUseAsync(tourId, token)) Keep(tour, input);
        }
        return await EditorAsync(partner, id, input, tour?.PhotoUrl, token);
    }

    private async Task<TourEditorViewModel> EditorAsync(Partner partner, int? id, TourInput input, string? photo, CancellationToken token)
    {
        var chosen = input.Stops ?? [];
        var places = await db.Places.AsNoTracking().Where(row => row.Kind == "destination" && row.Status == "live" || chosen.Contains(row.Id)).OrderBy(row => row.Name)
            .Select(row => new { row.Id, row.Name, row.Area, row.PriceFrom, row.PriceLabel, row.MandatoryFeePerPerson, row.OpensAt, row.ClosesAt, row.ClosedWeekdays }).ToListAsync(token);
        return new()
        {
            Id = id, Input = input, Photo = photo, GuideFee = partner.MandatoryFeePerPerson, ReadOnly = partner.Status != "active",
            InUse = id is { } tour && await InUseAsync(tour, token),
            Destinations = [.. places.Select(row => new TourDestination(row.Id, row.Name, row.Area, CataloguePrice.Entry(row.PriceFrom, row.PriceLabel, row.MandatoryFeePerPerson),
                TourPlace.PlaceHoursText(row.OpensAt, row.ClosesAt, row.ClosedWeekdays)))],
            GuideLanguages = await db.PartnerTags.Where(row => row.PartnerId == partner.Id && row.Tag.Kind == "language").OrderBy(row => row.Tag.Name).Select(row => row.Tag.Name).ToListAsync(token)
        };
    }

    public async Task<RoomResult> SaveAsync(Partner partner, int? id, TourInput input, string? uploadedUrl, Action<string?> retirePhoto, CancellationToken token)
    {
        if (partner.PartnerType != "guide") return RoomResult.NotFound;
        TourPackage? tour;
        if (id is { } tourId)
        {
            tour = await Mine(partner).Include(row => row.Stops).Include(row => row.Listing.ListingTags).ThenInclude(row => row.Tag).AsSplitQuery()
                .SingleOrDefaultAsync(row => row.ListingId == tourId, token);
            if (tour is null) return RoomResult.NotFound;
            if (await InUseAsync(tourId, token))
            {
                if (Changes(tour, input)) return RoomResult.Conflict("A group asked for this tour, so its places, length and kind of booking stay. Make a copy for a different tour.");
                Keep(tour, input);
            }
            else if (tour.FixedDates && !input.FixedDates && await db.TourDepartures.AnyAsync(row => row.TourId == tourId && row.Status == "open" && row.StartsOn >= PartnerVisibility.AmmanToday(), token))
                return RoomResult.Conflict("This tour still has dates in your calendar. Remove them first, then change it to a private tour.");
        }
        else tour = new TourPackage { PartnerId = partner.Id, Listing = new Listing { PartnerId = partner.Id, Kind = "tour" } };

        if (input.Stops is not { Length: > 0 } stops) return RoomResult.Invalid("Add at least one place.");
        if (stops.Distinct().Count() != stops.Length) return RoomResult.Invalid("Each place can be on the tour once.");
        if (input.Notes?.Any(note => note?.Length > 300) == true) return RoomResult.Invalid("Use at most 300 characters for what you do at a place.");
        if (input.Hours is not { } hours) return RoomResult.Invalid("Say how long the tour takes.");
        if (input.MaxGroup < input.MinGroup) return RoomResult.Invalid("The largest group must be at least the smallest group.");
        var (group, person) = (input.GroupPrice ?? 0, input.PersonPrice ?? 0);
        if (group + person <= 0) return RoomResult.Invalid("Enter a price for the group, a price per person, or both.");
        var before = tour.Stops.Select(row => row.PlaceId).ToList();
        if (await db.Places.CountAsync(row => stops.Contains(row.Id) && (before.Contains(row.Id) || row.Kind == "destination" && row.Status == "live"), token) != stops.Length)
            return RoomResult.Invalid("Choose places from the list.");

        var known = WishCatalogue.All("tourism").Append(new(WishCatalogue.Access, WishCatalogue.StepFree)).Append(new(WishCatalogue.Access, WishCatalogue.Stairs)).ToList();
        var names = (input.Traits ?? []).Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var words = known.Where(word => names.Contains(word.Name, StringComparer.OrdinalIgnoreCase)).ToList();
        if (words.Count != names.Length) return RoomResult.Invalid("Choose from the list.");
        if (words.Count(word => word.Kind == "walking") > 1 || words.Count(word => word.Kind == WishCatalogue.Access) > 1) return RoomResult.Invalid("Choose one answer for walking and one for access.");
        var spoken = await db.PartnerTags.Where(row => row.PartnerId == partner.Id && row.Tag.Kind == "language").Select(row => new { row.TagId, row.Tag.Name }).ToListAsync(token);
        var languages = spoken.Where(row => (input.Languages ?? []).Contains(row.Name)).Select(row => row.TagId).ToList();
        // All of the guide's languages is the normal case. Then a language the guide learns later counts too.
        if (languages.Count == spoken.Count) languages = [];
        var tags = (await WishService.TagIdsAsync(db, words, token)).Values.Concat(languages).ToHashSet();

        tour.Name = input.Name.Trim();
        tour.Summary = input.Summary.Trim();
        tour.DurationMinutes = (short)Math.Round(hours * 60);
        tour.FixedDates = input.FixedDates;
        (tour.GroupPrice, tour.PersonPrice, tour.EntryIncluded) = (group, person, input.EntryIncluded);
        (tour.MinGroup, tour.MaxGroup) = (input.MinGroup, input.MaxGroup);
        tour.MeetingPoint = HubService.Clean(input.MeetingPoint);
        tour.Transport = input.Transport;
        tour.Included = HubService.Clean(input.Included);
        tour.NotIncluded = HubService.Clean(input.NotIncluded);
        if (uploadedUrl is not null)
        {
            retirePhoto(tour.PhotoUrl);
            tour.PhotoUrl = uploadedUrl;
        }

        foreach (var gone in tour.Stops.Where(row => !stops.Contains(row.PlaceId)).ToList()) db.TourStops.Remove(gone);
        for (var index = 0; index < stops.Length; index++)
        {
            var stop = tour.Stops.SingleOrDefault(row => row.PlaceId == stops[index]);
            if (stop is null) tour.Stops.Add(stop = new TourStop { PlaceId = stops[index] });
            stop.Position = (byte)index;
            stop.Note = HubService.Clean(input.Notes?.ElementAtOrDefault(index));
        }
        var links = tour.Listing.ListingTags.ToList();
        db.ListingTags.RemoveRange(links.Where(link => !tags.Contains(link.TagId)));
        foreach (var tag in tags.Where(tag => links.All(link => link.TagId != tag))) tour.Listing.ListingTags.Add(new ListingTag { TagId = tag });
        if (id is null) db.TourPackages.Add(tour);
        return RoomResult.Ok;
    }

    public async Task<RoomResult> PauseAsync(Partner partner, int id, bool paused, CancellationToken token)
    {
        if (partner.PartnerType != "guide" || await Mine(partner).SingleOrDefaultAsync(row => row.ListingId == id, token) is not { } tour) return RoomResult.NotFound;
        tour.Status = paused ? "paused" : "active";
        return RoomResult.Ok;
    }

    /// <summary>A request that waits or is confirmed, or a plan that has not happened yet.</summary>
    private async Task<bool> InUseAsync(int tourId, CancellationToken token) =>
        await db.PartnerRequests.AnyAsync(row => row.TourId == tourId && RequestStatus.Live.Contains(row.Status) && row.RequestedDate >= PartnerVisibility.AmmanToday(), token) ||
        await db.Recommendations.AnyAsync(row => row.TourId == tourId && row.IsFinal && row.Room.Stage == "final", token);

    private static bool Changes(TourPackage tour, TourInput input) =>
        input.Stops is { } stops && !stops.SequenceEqual(tour.Stops.OrderBy(row => row.Position).Select(row => row.PlaceId)) ||
        input.Hours is { } hours && (short)Math.Round(hours * 60) != tour.DurationMinutes;

    private static void Keep(TourPackage tour, TourInput input)
    {
        var stops = tour.Stops.OrderBy(row => row.Position).ToList();
        input.Notes = [.. stops.Select((row, index) => input.Notes is { } typed && typed.Length == stops.Count ? typed[index] : row.Note)];
        input.Stops = [.. stops.Select(row => row.PlaceId)];
        input.Hours = tour.DurationMinutes / 60m;
        input.FixedDates = tour.FixedDates;
    }

    // ---------- fixed dates ----------

    public async Task<TourDatesViewModel?> DatesAsync(Partner partner, CancellationToken token)
    {
        if (partner.PartnerType != "guide") return null;
        var today = PartnerVisibility.AmmanToday();
        var rows = await RowsAsync(Dates(partner).Where(row => row.StartsOn >= today.AddDays(-90)), token);
        return new(await FixedToursAsync(partner, token), [.. rows.Where(row => !row.Cancelled && row.Date >= today)],
            [.. rows.Where(row => row.Cancelled || row.Date < today).OrderByDescending(row => row.Date).Take(30)], partner.Status != "active");
    }

    public async Task<TourDateDialog?> DateDialogAsync(Partner partner, int? id, int? tourId, CancellationToken token)
    {
        if (partner.PartnerType != "guide") return null;
        var row = id is { } date ? (await RowsAsync(Dates(partner).Where(item => item.Id == date), token)).SingleOrDefault() : null;
        var tours = await FixedToursAsync(partner, token);
        return id.HasValue && row is null || id is null && tours.Count == 0 ? null : new(row, tours, tourId, PartnerVisibility.AmmanToday().AddDays(1));
    }

    public async Task<RoomResult> AddDatesAsync(Partner partner, TourDateInput input, CancellationToken token)
    {
        if (partner.PartnerType != "guide") return RoomResult.NotFound;
        var tour = await Mine(partner).AsNoTracking().SingleOrDefaultAsync(row => row.ListingId == input.TourId && row.FixedDates, token);
        if (tour is null) return RoomResult.NotFound;
        if (input is not { Date: { } first, Time: { } time }) return RoomResult.Invalid("Enter the date and the start time.");
        if (first.ToDateTime(time) <= PartnerVisibility.AmmanNow()) return RoomResult.Invalid("Choose a time in the future.");
        if (first > PartnerVisibility.AmmanToday().AddDays(730)) return RoomResult.Invalid("Choose a date within the next two years.");
        if (input.OtherSeats > input.Seats) return RoomResult.Invalid("You cannot have sold more seats than the tour has.");

        var diary = (await GuideDiary.LoadAsync(db, [partner.Id], first, first.AddDays(7 * (input.Repeat - 1) + 1), token))[partner.Id];
        for (var week = 0; week < input.Repeat; week++)
        {
            var date = first.AddDays(week * 7);
            var from = date.ToDateTime(time);
            if (diary.ClosedDays.Contains(date)) return RoomResult.Conflict($"You blocked {PageText.ShortDay(date)} in your calendar.");
            if (diary.Tours.Any(busy => busy.From < from.AddMinutes(tour.DurationMinutes) && from < busy.Until))
                return RoomResult.Conflict($"You already lead a tour on {PageText.ShortDay(date)} at that time.");
            // The seats sold elsewhere belong to the first date only.
            db.TourDepartures.Add(new TourDeparture { TourId = tour.ListingId, StartsOn = date, StartTime = time, Seats = input.Seats, OtherSeats = week == 0 ? input.OtherSeats : (short)0 });
        }
        return RoomResult.Ok;
    }

    /// <summary>Only the seats can change. People count on the date, so another date is a new one.</summary>
    public async Task<RoomResult> ChangeSeatsAsync(Partner partner, int id, short seats, short otherSeats, CancellationToken token)
    {
        if (partner.PartnerType != "guide" || await Dates(partner).SingleOrDefaultAsync(row => row.Id == id, token) is not { } date) return RoomResult.NotFound;
        if (date.Status != "open" || HasStarted(date)) return RoomResult.Conflict("The seats of a past or cancelled date stay as they were.");
        if (seats < 1 || otherSeats < 0) return RoomResult.Invalid("Enter 1 seat or more.");
        var gather = (await GuideDiary.TakenAsync(db, [id], token)).GetValueOrDefault(id);
        if (seats < gather + otherSeats) return RoomResult.Conflict(gather > 0 ? $"Gather groups hold {gather} seats and you sold {otherSeats}, so the tour needs at least {gather + otherSeats}." : "You cannot have sold more seats than the tour has.");
        (date.Seats, date.OtherSeats) = (seats, otherSeats);
        return RoomResult.Ok;
    }

    public async Task<TourDateCancelDialog?> CancelDialogAsync(Partner partner, int id, CancellationToken token)
    {
        if (partner.PartnerType != "guide") return null;
        var row = (await RowsAsync(Dates(partner).Where(item => item.Id == id && item.Status == "open"), token)).SingleOrDefault();
        if (row is null || row.Date.ToDateTime(row.Start) <= PartnerVisibility.AmmanNow()) return null;
        return new(row, await db.PartnerRequests.Where(item => item.DepartureId == id && RequestStatus.Live.Contains(item.Status)).Select(item => item.RoomId)
            .Union(PlansWith(id).Select(item => item.RoomId)).CountAsync(token));
    }

    /// <summary>A date nobody used disappears. Otherwise it stays as cancelled, its requests end and every member of each group is told.</summary>
    public async Task<RoomResult> CancelAsync(Partner partner, int id, string? reason, CancellationToken token)
    {
        if (partner.PartnerType != "guide" || await Dates(partner).Include(row => row.Tour).SingleOrDefaultAsync(row => row.Id == id, token) is not { } date) return RoomResult.NotFound;
        if (date.Status != "open") return RoomResult.Conflict("This date is already cancelled.");
        if (HasStarted(date)) return RoomResult.Conflict("A tour that has started cannot be cancelled.");
        // The same row lock as a confirmation or a withdrawal, so only one of them decides about a request.
        var requests = await db.PartnerRequests.FromSql($"SELECT * FROM partner_requests WITH (UPDLOCK) WHERE departure_id = {id}")
            .Where(row => RequestStatus.Live.Contains(row.Status)).ToListAsync(token);
        var planned = await PlansWith(id).Select(row => row.RoomId).ToListAsync(token);
        if (requests.Count == 0 && planned.Count == 0 && date.OtherSeats == 0 && !await db.PartnerRequests.AnyAsync(row => row.DepartureId == id, token) &&
            !await db.Recommendations.AnyAsync(row => row.DepartureId == id, token))
        {
            db.TourDepartures.Remove(date);
            return RoomResult.Ok;
        }

        reason = HubService.Clean(reason);
        if (reason is null && requests.Count + planned.Count > 0) return RoomResult.Invalid("Tell the groups why you are cancelling.");
        if (reason?.Length > 500) return RoomResult.Invalid("Use at most 500 characters for the reason.");
        (date.Status, date.CancelledAt, date.CancelReason) = ("cancelled", DateTime.UtcNow, reason);
        var when = $"{PageText.ShortDay(date.StartsOn)} · {PartnerText.Clock(date.StartTime)}";
        await GroupNews.TellAsync(db, partner, requests, planned, "Tour cancelled", $"{date.Tour.Name} on {when} is cancelled. {reason}".TrimEnd(), when, token);
        return RoomResult.Ok;
    }

    // ---------- working hours ----------

    public static RoomResult SaveTimes(Partner partner, GuideTimesInput input)
    {
        if (partner.PartnerType != "guide") return RoomResult.NotFound;
        (partner.TourNoticeHours, partner.ToursPerDay) = (input.NoticeHours, input.ToursPerDay);
        return RoomResult.Ok;
    }

    private async Task<IReadOnlyList<(int Id, string Name)>> FixedToursAsync(Partner partner, CancellationToken token) =>
        (await Mine(partner).Where(row => row.FixedDates).OrderBy(row => row.Name).Select(row => new { row.ListingId, row.Name }).ToListAsync(token))
            .Select(row => (row.ListingId, row.Name)).ToList();

    private async Task<List<TourDateRow>> RowsAsync(IQueryable<TourDeparture> dates, CancellationToken token)
    {
        var rows = await dates.AsNoTracking().OrderBy(row => row.StartsOn).ThenBy(row => row.StartTime).Select(row => new
        {
            row.Id, row.TourId, row.Tour.Name, row.StartsOn, row.StartTime, row.Tour.DurationMinutes, row.Seats, row.OtherSeats, row.Status, row.CancelReason
        }).ToListAsync(token);
        var taken = await GuideDiary.TakenAsync(db, [.. rows.Select(row => row.Id)], token);
        return [.. rows.Select(row => new TourDateRow(row.Id, row.TourId, row.Name, row.StartsOn, row.StartTime, row.DurationMinutes, row.Seats, row.OtherSeats,
            taken.GetValueOrDefault(row.Id), row.Status, row.CancelReason))];
    }

    private IQueryable<TourPackage> Mine(Partner partner) =>
        db.TourPackages.Where(row => ListingService.Current(db, partner).Any(listing => listing.Id == row.ListingId));

    private IQueryable<TourDeparture> Dates(Partner partner) =>
        db.TourDepartures.Where(row => ListingService.Current(db, partner).Any(listing => listing.Id == row.TourId));

    private IQueryable<Recommendation> PlansWith(int id) => db.Recommendations.Where(row => row.DepartureId == id && row.IsFinal && row.Room.Stage == "final");

    private static bool HasStarted(TourDeparture date) => date.StartsOn.ToDateTime(date.StartTime) <= PartnerVisibility.AmmanNow();
}
