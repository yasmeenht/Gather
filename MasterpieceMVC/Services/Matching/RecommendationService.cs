using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Rooms;
using MasterpieceMVC.Services.Tours;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MasterpieceMVC.Services.Matching;

/// <summary>
/// The room's top 3: generate once everyone has submitted, save atomically, read back the saved rows.
/// Only joined members get anything; everyone else gets NotFound (404).
/// </summary>
public class RecommendationService(
    GatherDbContext db, CandidateService candidates, RoomQueryService rooms, IOptions<MatchingOptions>? settings = null,
    ILogger<RecommendationService>? logger = null)
{
    public const string InvitationWaitingMessage = "Wait for pending invitations to be accepted or declined before finding matches.";
    public const string WaitingMessage = "Waiting for everyone's preferences.";
    public const string EventMessage = "Event recommendations come from partner offers in the room.";
    // Readable JSON in SQL ("everyone's", not "everyone's"); the column is only read by this app.
    private static readonly JsonSerializerOptions Json = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private sealed record SavedScores(
        [property: JsonPropertyName("parts")] IReadOnlyDictionary<string, int>? Parts,
        [property: JsonPropertyName("max")] IReadOnlyDictionary<string, int>? Maxima,
        DateOnly? SuggestedDate = null, TimeOnly? SuggestedTime = null,
        bool RuleReasons = false, int? DurationMinutes = null,
        FairnessSummary? Fairness = null, decimal? UnitPrice = null, string? ScoringMethod = null, bool? ConfirmedFree = null, int Version = 1,
        SavedOffer? Offer = null);

    // Only group aggregates are saved. Member scores never leave the calculator.
    internal record FairnessSummary(int Average, int Lowest, bool Always);
    internal static FairnessSummary? SavedFairness(string? scores) => Parse<SavedScores>(scores)?.Fairness;

    internal static SavedOffer? SavedOffer(string? scores) => Parse<SavedScores>(scores)?.Offer;
    internal static decimal? SavedPrice(string? scores) => Parse<SavedScores>(scores)?.UnitPrice;
    internal static bool? SavedFree(string? scores) => Parse<SavedScores>(scores)?.ConfirmedFree;

    internal static int? SavedDuration(string? scores) => Parse<SavedScores>(scores)?.DurationMinutes;

    internal static bool MatchesSavedSession(string? scores, DateOnly date, TimeOnly start, int duration)
    {
        var saved = Parse<SavedScores>(scores);
        // Older fixed sessions have no snapshot.
        return saved?.SuggestedDate == null ||
            (saved.SuggestedDate == date && saved.SuggestedTime == start && saved.DurationMinutes == duration);
    }

    // "Levantine · Restaurant" + kind "Restaurant" is shown once ("Levantine · Restaurant").
    internal static string CategoryLabel(string? category, string kind)
    {
        var parts = (category ?? "").Split('·', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        if (!parts.Contains(kind, StringComparer.OrdinalIgnoreCase)) parts.Add(kind);
        return string.Join(" · ", parts.Distinct(StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>The saved top 3. Null when I'm not a joined member.</summary>
    public async Task<RecommendationsPayloadDto?> GetAsync(int roomId, int userId, CancellationToken cancellationToken = default)
    {
        var access = await rooms.FindForMemberAsync(roomId, userId);
        if (access is null || access.MyStatus != "joined" || access.IsGuest) return null;
        if (access.Stage is "setup" or "prefs" or "recs" &&
            !await db.Recommendations.AnyAsync(r => r.RoomId == roomId, cancellationToken))
        {
            var waiting = await WaitingReasonAsync(roomId, cancellationToken);
            if (waiting is not null) return new RecommendationsPayloadDto([], waiting, 0, "waiting");
        }
        return await ReadAsync(roomId, null, null, cancellationToken);
    }

    public async Task<(RecommendationsPayloadDto? Payload, RoomResult? Fail)> GenerateAsync(
        int roomId, int userId, GenerateRecommendationsRequest? request, CancellationToken cancellationToken = default)
    {
        var access = await rooms.FindForMemberAsync(roomId, userId);
        if (access is null || access.MyStatus != "joined" || access.IsGuest) return (null, RoomResult.NotFound);
        if (!access.IsManager) return (null, RoomResult.Forbidden("Only the manager can generate recommendations."));
        if (request?.Regenerate == true)
            return (null, RoomResult.Invalid("Saved recommendations cannot be replaced."));

        var room = await db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == roomId, cancellationToken);
        if (room is null) return (null, RoomResult.NotFound);
        if (room.Moderation != "active") return (null, RoomResult.Invalid("This room is suspended."));
        if (room.GatherType == "other") return (new RecommendationsPayloadDto([], EventMessage, 0, "event"), null);
        if (await db.Recommendations.AnyAsync(r => r.RoomId == roomId, cancellationToken))
            return (await ReadAsync(roomId, null, null, cancellationToken), null);
        if (request?.Generate != true)
            return (null, RoomResult.Invalid("The manager must choose Find the top 3 to start matching."));
        if (!RoomStageGuard.CanMove(room.Stage, "recs") ||
            await db.VoteRounds.AnyAsync(v => v.RoomId == roomId, cancellationToken))
            return (null, RoomResult.Invalid("Matches can't change at this stage."));

        return await GenerateOnceAsync(roomId, userId, cancellationToken);
    }

    // Everything happens under the room lock: the answers, the options and the order are read once and saved together.
    // Two clicks at the same moment wait for each other, and the second one gets the saved result.
    private async Task<(RecommendationsPayloadDto? Payload, RoomResult? Fail)> GenerateOnceAsync(
        int roomId, int userId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        CandidateSet? set;
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            var room = await RoomLock.TakeAsync(db, roomId, cancellationToken);
            if (room is null) return (null, RoomResult.NotFound);
            await db.Entry(room).ReloadAsync(cancellationToken);
            var access = await rooms.FindForMemberAsync(roomId, userId);
            if (access is null || access.MyStatus != "joined" || access.IsGuest) return (null, RoomResult.NotFound);
            if (!access.IsManager)
                return (null, RoomResult.Forbidden("Only the room manager can find new matches."));
            if (room.Moderation != "active") return (null, RoomResult.Invalid("This room is suspended."));
            if (await db.Recommendations.AnyAsync(r => r.RoomId == roomId, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return (await ReadAsync(roomId, null, null, cancellationToken), null);
            }
            var waiting = await WaitingReasonAsync(roomId, cancellationToken);
            if (waiting is not null) return (null, RoomResult.Invalid(waiting));
            if (!RoomStageGuard.CanMove(room.Stage, "recs") ||
                await db.VoteRounds.AnyAsync(v => v.RoomId == roomId, cancellationToken))
                return (null, RoomResult.Invalid("Voting has started, so the top 3 can't change now."));

            set = await candidates.FindAsync(roomId, cancellationToken);
            if (set is null) return (null, RoomResult.NotFound);
            if (set.Candidates.Count == 0)
            {
                logger?.LogInformation("Matching room {RoomId}: nothing fits.", roomId);
                return (new RecommendationsPayloadDto([], FewMessage(set, 0), 0, Nothing(set)), null);
            }

            var ranking = OptionRanking.Rank(set.Group.Facts, set.Candidates, settings?.Value.Scoring ?? 2);
            for (var index = 0; index < ranking.Picks.Count; index++)
            {
                var (candidate, score) = ranking.Picks[index];
                var (average, lowest) = ranking.Fairness[index];
                // SQL Server reserves planned_date and planned_time for a locked final plan.
                // So the suggested time is saved here, with the numbers that explain the order.
                var saved = JsonSerializer.Serialize(new SavedScores(score.Parts, ranking.Maxima,
                    SuggestedDate: candidate.Facts.Date, SuggestedTime: candidate.Facts.Start, RuleReasons: true,
                    DurationMinutes: candidate.Facts.DurationMinutes,
                    Fairness: new FairnessSummary(average, lowest, ranking.SomeoneAlwaysCompromises),
                    UnitPrice: candidate.Facts.PricePerPerson, ScoringMethod: "deterministic",
                    ConfirmedFree: candidate.Facts.PricePerPerson == 0, Version: ranking.Version,
                    Offer: candidate.Facts.Offer is { } offer ? new SavedOffer(offer.Id, offer.Title, offer.Percent) : null), Json);
                db.Recommendations.Add(new Recommendation
                {
                    RoomId = roomId,
                    Rank = (byte)(index + 1),
                    PartnerId = candidate.PartnerId,
                    PlaceId = candidate.PlaceId,
                    SessionId = candidate.SessionId,
                    TourId = candidate.TourId,
                    DepartureId = candidate.DepartureId,
                    Title = Cut(candidate.Title, 120),
                    Area = candidate.Area is null ? null : Cut(candidate.Area, 140),
                    MatchScore = (byte)score.Score,
                    EstimatedSpend = candidate.Facts.PricePerPerson * set.Group.GroupSize,
                    Reasons = JsonSerializer.Serialize(score.Reasons, Json),
                    Scores = saved,
                    RuleScores = saved
                });
            }
            var administrators = AccountRoles.AdministratorIds(db);
            var recipients = await db.RoomMembers.AsNoTracking()
                .Where(member => member.RoomId == roomId && member.Status == "joined" && member.Role != "guest" && member.UserId != userId &&
                    !administrators.Contains(member.UserId!.Value) &&
                    member.User != null && member.User.Status == "active" && member.User.PushEnabled)
                .Select(member => member.UserId!.Value).Distinct().ToListAsync(cancellationToken);
            db.Notifications.AddRange(recipients.Select(recipient => new Notification
            {
                UserId = recipient, ActorId = userId, RoomId = roomId, Kind = "your_turn",
                Title = "Recommendations are ready", Detail = room.Name
            }));
            room.Stage = "recs";
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            logger?.LogInformation("Matching room {RoomId}: {Picks} of {Candidates} options chosen, scoring {Version}, {Elapsed} ms.", roomId,
                ranking.Picks.Count, set.Candidates.Count, ranking.Version, (long)System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        catch (DbUpdateException error)
        {
            logger?.LogWarning(error, "Matching room {RoomId}: the results were not saved.", roomId);
            await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            if (!await db.Recommendations.AnyAsync(r => r.RoomId == roomId, cancellationToken))
                return (null, RoomResult.Conflict("No results were saved. Please try again."));
            return (await ReadAsync(roomId, null, null, cancellationToken), null);
        }

        return (await ReadAsync(roomId, set, set.Candidates.Count, cancellationToken), null);
    }

    /// <summary>A Gather is a decision of a group, so one person alone gets no top 3.</summary>
    public const int SmallestGroup = 2;
    public const string TooFewPeople = "Gather needs at least two people in the group before it can find the top 3.";

    private async Task<string?> WaitingReasonAsync(int roomId, CancellationToken token)
    {
        if (await db.RoomMembers.AnyAsync(m => m.RoomId == roomId && m.Status == "invited" && m.Room.GatherType != "other", token))
            return InvitationWaitingMessage;
        if (await db.RoomMembers.CountAsync(m => m.RoomId == roomId && m.Status == "joined" && m.Room.GatherType != "other", token) == 1)
            return TooFewPeople;
        if (await db.RoomMembers.AnyAsync(m => m.RoomId == roomId && m.Status == "joined" && m.Room.GatherType != "other" &&
            (m.Preference == null || m.Preference.SubmittedAt == null), token))
            return WaitingMessage;
        return null;
    }

    internal static Task<bool> NeedsRefreshAsync(GatherDbContext db, int roomId, CancellationToken token) =>
        db.Recommendations.AnyAsync(r => r.RoomId == roomId && r.Room.RoomMembers.Any(m =>
            m.Status == "joined" && m.Preference != null && m.Preference.SubmittedAt > r.CreatedAt), token);

    // ---------- reading the saved rows ----------

    private async Task<RecommendationsPayloadDto> ReadAsync(int roomId, CandidateSet? set, int? candidateCount, CancellationToken cancellationToken)
    {
        var room = await db.Rooms.AsNoTracking().Where(r => r.Id == roomId)
            .Select(r => new
            {
                r.GatherType, r.Stage, r.StartDate, r.EndDate, r.SelfGuidedAt,
                Joined = r.RoomMembers.Count(m => m.Status == "joined")
            })
            .FirstAsync(cancellationToken);
        if (room.GatherType == "other") return new RecommendationsPayloadDto([], EventMessage, 0, "event");

        var rows = await db.Recommendations
            .AsNoTracking()
            .Where(r => r.RoomId == roomId)
            .OrderBy(r => r.Rank)
            .Select(r => new
            {
                r.Id, r.Rank, r.PartnerId, r.PlaceId, r.SessionId, r.TourId, r.DepartureId, r.Title, r.Area,
                r.EstimatedSpend, r.RankedBy, r.RuleScores,
                PartnerCategory = r.Partner != null ? r.Partner.Category : null,
                PartnerType = r.Partner != null ? r.Partner.PartnerType : null,
                PlaceCategory = r.Place != null ? r.Place.Category : null,
                PlaceOpens = r.Place != null ? r.Place.OpensAt : null, PlaceCloses = r.Place != null ? r.Place.ClosesAt : null, PlaceClosed = r.Place != null ? r.Place.ClosedWeekdays : (byte)0,
                FreePriceLabel = r.Place != null ? r.Place.PriceLabel : null,
                ActivityCategory = r.Session != null ? r.Session.Activity.Category : null,
                City = r.Partner != null ? r.Partner.City.Name : r.Place != null && r.Place.City != null ? r.Place.City.Name : null,
                SessionDate = r.Session != null ? r.Session.SessionDate : (DateOnly?)null,
                StartTime = r.Session != null ? r.Session.StartTime : (TimeOnly?)null,
                Duration = r.Session != null ? r.Session.Activity.DurationMinutes : (short?)null,
                MinAge = r.Session != null ? r.Session.Activity.MinAge : (byte?)null,
                Rating = r.Place != null ? r.Place.Rating : null,
                Reviews = r.Place != null ? r.Place.RatingCount : null,
                PartnerPhoto = r.Partner != null
                    ? r.Partner.GalleryPhotos.OrderByDescending(g => g.IsCover).ThenBy(g => g.SortOrder).Select(g => g.Url).FirstOrDefault()
                    : null,
                PlacePhoto = r.Place != null
                    ? r.Place.GalleryPhotos.OrderByDescending(g => g.IsCover).ThenBy(g => g.SortOrder).Select(g => g.Url).FirstOrDefault()
                    : null,
                Tags = r.Partner!.PartnerTags.Select(t => t.Tag.Name).ToList(),
                ListingTags = r.Session!.Activity.Listing.ListingTags.Select(t => t.Tag.Name).ToList(),
                PlaceTags = r.Place!.PlaceTags.Select(t => t.Tag.Name).ToList()
            })
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        var tourIds = rows.Where(r => r.TourId != null).Select(r => r.TourId!.Value).ToList();
        var tours = tourIds.Count == 0 ? [] : (await TourFacts.LoadAsync(db.TourPackages.Where(t => tourIds.Contains(t.ListingId)), cancellationToken)).ToDictionary(t => t.Id);
        var currentIds = rows.Count > 0 && room.Stage is "recs" or "vote"
            ? await candidates.EligibleSavedIdsAsync(roomId, cancellationToken) : null;
        var groupSize = Math.Max(1, room.Joined);
        var window = $"Your dates: {Day(room.StartDate)}" + (room.EndDate != room.StartDate ? $" – {Day(room.EndDate)}" : "");
        var items = new List<RecommendationItemDto>(rows.Count);
        foreach (var r in rows)
        {
            var rule = Parse<SavedScores>(r.RuleScores);
            var perPerson = rule?.UnitPrice ?? (r.EstimatedSpend is { } spend ? Math.Round(spend / groupSize, 2) : (decimal?)null);
            if (perPerson == 0 && r.PlaceId is not null && rule?.ConfirmedFree != true && !CataloguePrice.IsExplicitlyFree(r.FreePriceLabel))
                perPerson = null;
            var tour = tours.GetValueOrDefault(r.TourId ?? 0);
            var cat = tour is not null ? "" : r.ActivityCategory ?? r.PartnerCategory ?? r.PlaceCategory ?? "";
            var kind = r.PartnerType == "restaurant" ? "Restaurant" : r.PartnerType == "activity" ? "Activity" : tour is not null ? "Guided tour" : room.SelfGuidedAt is not null ? "Without a guide" : "Destination";
            var hours = r.SessionId != null && (rule?.SuggestedDate ?? r.SessionDate) is { } date &&
                (rule?.SuggestedTime ?? r.StartTime) is { } time
                ? $"{Day(date)} · {ClockTime(time)}" + ((rule?.DurationMinutes ?? r.Duration) is { } d ? $" ({Duration(d)})" : "")
                : r.SessionId is null && rule?.SuggestedDate is { } matched
                    ? $"{Day(matched)}" + (rule.SuggestedTime is { } at ? $" · {ClockTime(at)}" : "") + (r.DepartureId is null ? " · everyone is free" : " · fixed date")
                    : window;
            var currentPrice = r.PartnerType == "restaurant" && rule is { SuggestedDate: { } mealDate, SuggestedTime: { } mealTime }
                ? (await RestaurantPrice.CurrentAsync(db, r.PartnerId!.Value, mealDate, mealTime, groupSize, cancellationToken))?.PerPerson
                : tour is not null ? tour.Price?.PerPerson(groupSize)
                : await CataloguePrice.CurrentAsync(db, r.PartnerId, r.PlaceId, r.SessionId, cancellationToken);
            if (currentPrice.HasValue) currentPrice = Math.Round(currentPrice.Value, 2);
            bool priceChanged = currentPrice.HasValue && perPerson.HasValue && currentPrice != perPerson;
            var reasons = PublicReasons(rule, r.SessionId.HasValue, priceChanged);
            items.Add(new RecommendationItemDto(
                r.Id, r.Rank,
                r.PartnerId is { } partnerId ? $"partner-{partnerId}" : $"place-{r.PlaceId}",
                r.Title,
                tour is not null ? null : PhotoKey(r.PartnerPhoto ?? r.PlacePhoto),
                CategoryLabel(cat, kind),
                r.Area ?? r.City ?? "",
                "",
                CataloguePrice.PerPerson(perPerson, r.PartnerType == "restaurant" ? "About " : r.PlaceId is not null ? "From " : ""),
                null, reasons, [],
                hours,
                r.Rating,
                r.Reviews,
                (tour is not null ? tour.Tags : r.Tags.Count > 0 ? r.Tags : r.PlaceTags).Take(4).ToList(),
                perPerson is null ? null : r.EstimatedSpend,
                r.SessionId,
                r.SessionId is int sessionId && (rule?.SuggestedDate ?? r.SessionDate) is DateOnly sessionDate &&
                    (rule?.SuggestedTime ?? r.StartTime) is TimeOnly sessionTime
                    ? new RecommendationSessionDto(sessionId, sessionDate, sessionTime.ToString("HH:mm", CultureInfo.InvariantCulture))
                    : null, r.RankedBy,
                null,
                rule?.SuggestedDate ?? r.SessionDate, rule?.SuggestedTime ?? r.StartTime,
                rule?.DurationMinutes ?? r.Duration, tour is not null ? tour.Places.Select(p => p.City).FirstOrDefault() : r.City, currentIds?.Contains(r.Id),
                currentIds != null && !currentIds.Contains(r.Id)
                    ? "It is no longer open, free or offered at the time your group chose." : null,
                currentPrice, priceChanged, r.ActivityCategory is not null
                    ? OptionFacts.StatedByActivity(WishCatalogue.ActivityWords(r.Tags, r.ListingTags, r.ActivityCategory), r.MinAge ?? 0)
                    : tour is not null ? OptionFacts.StatedByTour(tour)
                    : r.PlaceId is not null ? OptionFacts.StatedByPlace(r.PlaceTags, TourPlace.PlaceHoursText(r.PlaceOpens, r.PlaceCloses, r.PlaceClosed))
                    : OptionFacts.Stated(room.GatherType, r.Tags.Concat(r.PlaceTags).ToList()),
                rule?.Version ?? 1, rule?.Offer, tour, r.DepartureId));
        }

        var alone = room.SelfGuidedAt is not null;
        string? message = null;
        if (items.Count < OptionRanking.Keep)
        {
            set ??= await candidates.FindAsync(roomId, cancellationToken);
            candidateCount ??= set?.Candidates.Count;
            message = set is null ? null : FewMessage(set, items.Count);
        }
        if (items.Count == 0)
        {
            if (candidateCount == 0) return new RecommendationsPayloadDto([], message, 0, set is null ? "noCandidates" : Nothing(set), WithoutGuide: alone);
            return new RecommendationsPayloadDto([], "The manager can now find the top 3.", null, "ready", WithoutGuide: alone);
        }
        return new RecommendationsPayloadDto(items, message, null, WithoutGuide: alone);
    }

    /// <summary>"noTours" lets the manager choose places without a guide. Every other plan can only wait or change.</summary>
    private static string Nothing(CandidateSet set) => set.Group.Guided ? "noTours" : "noCandidates";

    // Build public explanations from saved group-level facts. Never parse old prose, scores, private
    // wishes or personal locations into an API response.
    private static IReadOnlyList<string> PublicReasons(SavedScores? saved, bool fixedSession, bool priceChanged)
    {
        var reasons = new List<string>();
        if (saved is { ScoringMethod: "deterministic", SuggestedDate: not null, SuggestedTime: not null, DurationMinutes: > 0 })
        {
            var minutes = Duration(saved.DurationMinutes.Value);
            reasons.Add(fixedSession
                ? $"Everyone was free for the full {minutes} session."
                : $"Everyone was free for the full {minutes} visit.");
        }

        if (priceChanged)
            reasons.Add("The catalogue estimate has changed since this option was saved.");
        return reasons;
    }

    /// <summary>Why there are fewer than three: what removes a place (CandidateService).</summary>
    private static string FewMessage(CandidateSet set, int count)
    {
        if (count == 0) return set.EmptyReason ?? "Nothing fits everyone yet.";
        // Replaying a saved shortlist must not promise that it is still bookable.
        return count == 1
            ? "One option matched when the recommendations were saved."
            : $"{count} options matched when the recommendations were saved.";
    }

    // ---------- small helpers ----------

    private static T? Parse<T>(string? json) where T : class
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<T>(json); }
        catch (JsonException) { return null; }
    }

    /// <summary>"/assets/img/providers/terrace.jpg" → "terrace" (the key photoURL() uses), like ProviderQueryService.</summary>
    private static string? PhotoKey(string? url)
    {
        const string folder = "/assets/img/providers/";
        return url is not null && url.StartsWith(folder, StringComparison.OrdinalIgnoreCase)
            ? Path.GetFileNameWithoutExtension(url)
            : null;
    }

    private static string Day(DateOnly date) => date.ToString("ddd d MMM", CultureInfo.InvariantCulture);

    /// <summary>The same way of writing a time as on the final plan: "6:30 PM".</summary>
    private static string ClockTime(TimeOnly time) => time.ToString("h:mm tt", CultureInfo.InvariantCulture);

    private static string Duration(int minutes) =>
        minutes % 60 == 0 ? $"{minutes / 60} h" : minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60} min";

    private static string Cut(string value, int max) => value.Length <= max ? value : value[..max];
}
