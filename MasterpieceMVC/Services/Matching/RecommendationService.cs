using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Matching;

/// <summary>
/// The room's top 3: generate once everyone has submitted, save atomically, read back the saved rows.
/// Only joined members get anything; everyone else gets NotFound (404).
/// </summary>
public class RecommendationService(
    GatherDbContext db, CandidateService candidates, RoomQueryService rooms, IOptionRanker ranker)
{
    public const string InvitationWaitingMessage = "Wait for pending invitations to be accepted or declined before finding matches.";
    public const string WaitingMessage = "Waiting for everyone's preferences.";
    public const string EventMessage = "Event recommendations come from partner offers in the room.";
    private const int Keep = 3;
    // Readable JSON in SQL ("everyone's", not "everyone's"); the column is only read by this app.
    private static readonly JsonSerializerOptions Json = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, byte> Generating = new();

    private static readonly (string Part, string Label)[] ScoreBars =
    [
        ("dates", "Dates"), ("hours", "Hours"), ("budget", "Budget"),
        ("city", "City"), ("interests", "Interests"), ("setting", "Setting")
    ];

    private sealed record SavedScores(
        [property: JsonPropertyName("parts")] IReadOnlyDictionary<string, int>? Parts,
        [property: JsonPropertyName("max")] IReadOnlyDictionary<string, int>? Maxima,
        DateOnly? SuggestedDate = null, TimeOnly? SuggestedTime = null,
        bool RuleReasons = false, int? DurationMinutes = null,
        FairnessSummary? Fairness = null, decimal? UnitPrice = null, string? ScoringMethod = null, bool? ConfirmedFree = null, PublicMatchEvidence? PublicEvidence = null);

    private sealed record PublicMatchEvidence(bool InterestMatch, bool DietCovered);

    // Only group aggregates are saved. Member scores never leave the calculator.
    internal record FairnessSummary(int Average, int Lowest, bool Always);
    internal static FairnessSummary? SavedFairness(string? scores) => Parse<SavedScores>(scores)?.Fairness;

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

    // Batch 11: "Levantine · Restaurant" + kind "Restaurant" is shown once ("Levantine · Restaurant").
    internal static string CategoryLabel(string? category, string kind)
    {
        var parts = (category ?? "").Split('·', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        if (!parts.Contains(kind, StringComparer.OrdinalIgnoreCase)) parts.Add(kind);
        return string.Join(" · ", parts.Distinct(StringComparer.OrdinalIgnoreCase));
    }

    private static (int? Partner, int? Place, int? Session) OptionKey(Candidate option) =>
        (option.PartnerId, option.PlaceId, option.SessionId);

    private static bool SameOption(Candidate before, Candidate current)
    {
        // Records compare collections by reference. Compare tags by value regardless of SQL order.
        var facts = current.Facts with { Tags = before.Facts.Tags };
        return (before with { Description = null }) == (current with { Facts = facts, Description = null }) &&
            before.Facts.Tags.ToHashSet().SetEquals(current.Facts.Tags);
    }

    // C06 "How we read the wishes": how many people marked each part, never who.
    private async Task<IReadOnlyList<string>> WishSummaryAsync(int roomId, CancellationToken cancellationToken)
    {
        var focuses = await db.Preferences.AsNoTracking()
            .Where(p => p.Member.RoomId == roomId && p.Member.Status == "joined" && p.SubmittedAt != null)
            .Select(p => p.WishFocus)
            .ToListAsync(cancellationToken);
        var labels = focuses.Select(Ai.WishLabels.Parse).OfType<IReadOnlyDictionary<string, string>>().ToList();
        static string People(int n) => n == 1 ? "1 person" : $"{n} people";
        var lines = new List<string>();
        foreach (var (part, label) in ScoreBars.Where(item => item.Part is not ("city" or "budget")))
        {
            var high = labels.Count(l => l.GetValueOrDefault(part) == "high");
            var medium = labels.Count(l => l.GetValueOrDefault(part) == "medium");
            var none = labels.Count(l => l.GetValueOrDefault(part) == "dont_care");
            var bits = new List<string>();
            if (high > 0) bits.Add($"important to {People(high)}");
            if (medium > 0) bits.Add($"a bit important to {People(medium)}");
            if (none > 0) bits.Add($"doesn’t matter to {People(none)}");
            if (bits.Count > 0) lines.Add($"{label}: {string.Join(", ", bits)}");
        }
        return lines;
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

        // Avoid duplicate ranking calls on this server. The database lock protects the saved set across servers.
        if (!Generating.TryAdd(roomId, 0))
            return (null, RoomResult.Conflict("Matching is in progress. Check the saved results shortly."));
        try
        {
            return await GenerateOnceAsync(room, userId, cancellationToken);
        }
        finally
        {
            Generating.TryRemove(roomId, out _);
        }
    }

    private async Task<(RecommendationsPayloadDto? Payload, RoomResult? Fail)> GenerateOnceAsync(
        Room room, int userId, CancellationToken cancellationToken)
    {
        var roomId = room.Id;
        if (await db.Recommendations.AnyAsync(r => r.RoomId == roomId, cancellationToken))
            return (await ReadAsync(roomId, null, null, cancellationToken), null);
        var waiting = await WaitingReasonAsync(roomId, cancellationToken);
        if (waiting is not null) return (null, RoomResult.Invalid(waiting));
        var focuses = db.Preferences.AsNoTracking()
            .Where(p => p.Member.RoomId == roomId && p.Member.Status == "joined" && p.SubmittedAt != null)
            .OrderBy(p => p.MemberId)
            .Select(p => p.WishFocus);
        var wishFocuses = await focuses.ToListAsync(cancellationToken);
        var set = await candidates.FindAsync(roomId, cancellationToken);
        if (set is null) return (null, RoomResult.NotFound);

        if (set.Candidates.Count == 0)
            return (new RecommendationsPayloadDto([], FewMessage(set, 0), 0, "noCandidates"), null);

        var maxima = RoomMaxima.Calculate(wishFocuses.Select(WishLabels.Parse)
            .OfType<IReadOnlyDictionary<string, string>>());
        // Score the full eligible pool. Adjusted weights can change which options reach the top three.
        var eligible = set.Candidates
            .Select(c => new RankedCandidate(c, RuleScorer.Score(set.Group.Facts, c.Facts, maxima)))
            .ToList();

        var outcome = await ranker.RankAsync(new OptionRankingRequest(set.Group, maxima, eligible), cancellationToken);

        if (outcome.Ranking.Picks.Count == 0)
            return (null, RoomResult.Conflict("No results were saved. Please try again."));

        // Ranking may make an HTTP call. Lock and check the room again only when ready to write.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var writableRoom = await RoomLock.TakeAsync(db, roomId, cancellationToken);
            if (writableRoom is null) return (null, RoomResult.NotFound);
            var currentAccess = await rooms.FindForMemberAsync(roomId, userId);
            if (currentAccess is null || currentAccess.MyStatus != "joined" || currentAccess.IsGuest) return (null, RoomResult.NotFound);
            if (!currentAccess.IsManager)
                return (null, RoomResult.Forbidden("Only the room manager can find new matches."));
            if (writableRoom.Moderation != "active") return (null, RoomResult.Invalid("This room is suspended."));
            var currentWaiting = await WaitingReasonAsync(roomId, cancellationToken);
            if (currentWaiting is not null) return (null, RoomResult.Invalid(currentWaiting));
            if (await db.Recommendations.AnyAsync(r => r.RoomId == roomId, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return (await ReadAsync(roomId, null, null, cancellationToken), null);
            }
            if (!RoomStageGuard.CanMove(writableRoom.Stage, "recs") ||
                await db.VoteRounds.AnyAsync(v => v.RoomId == roomId, cancellationToken))
                return (null, RoomResult.Invalid("Voting has started, so the top 3 can't change now."));
            if (!writableRoom.RowVersion.AsSpan().SequenceEqual(room.RowVersion))
                return (null, RoomResult.Conflict("The room changed while finding matches. Try again."));

            // Availability, prices and catalogue visibility can change during the provider call.
            var latest = await candidates.FindAsync(roomId, cancellationToken);
            var ids = outcome.Ranking.Picks.Select(p => p.CandidateId).ToList();
            var latestByKey = latest?.Candidates.ToDictionary(OptionKey);
            if (!wishFocuses.SequenceEqual(await focuses.ToListAsync(cancellationToken)) ||
                latest == null || latest.Group.GroupSize != set.Group.GroupSize ||
                ids.Count > 3 || ids.Distinct().Count() != ids.Count ||
                ids.Any(id => id < 1 || id > eligible.Count) ||
                latestByKey == null || latestByKey.Count != eligible.Count ||
                eligible.Any(entry => !latestByKey.TryGetValue(OptionKey(entry.Candidate), out var current) ||
                    !SameOption(entry.Candidate, current)))
                return (null, RoomResult.Conflict("Options changed during matching. No results were saved. Try again."));

            var fairness = FairnessCalculator.Measure(set.Group.Facts,
                ids.Select(id => eligible[id - 1].Candidate.Facts).ToList());
            var rank = (byte)1;
            foreach (var pick in outcome.Ranking.Picks)
            {
                var (candidate, ruleScore) = eligible[pick.CandidateId - 1];
                // SQL Server reserves planned_date and planned_time for a locked final plan.
                // Keep the original suggestion with the rule facts for both ranking paths.
                var fit = fairness.Options[rank - 1];
                var ruleScores = JsonSerializer.Serialize(new SavedScores(ruleScore.Parts, maxima,
                    SuggestedDate: candidate.Facts.Date,
                    SuggestedTime: candidate.Facts.Start, RuleReasons: true,
                    DurationMinutes: candidate.Facts.DurationMinutes,
                    Fairness: new FairnessSummary(fit.Average, fit.Lowest, fairness.SomeoneAlwaysCompromises),
                    UnitPrice: candidate.Facts.PricePerPerson, ScoringMethod: "deterministic",
                    ConfirmedFree: candidate.Facts.PricePerPerson == 0,
                    PublicEvidence: new PublicMatchEvidence(
                        set.Group.Facts.Members.Any(member => member.Interests.Any(interest =>
                            candidate.Facts.Tags.Contains(interest, StringComparer.OrdinalIgnoreCase))),
                        set.Group.DietNeeds.Count > 0)), Json);
                var scores = outcome.RankedBy == "rules" ? ruleScores : JsonSerializer.Serialize(
                    new SavedScores(pick.Parts, outcome.Ranking.Maxima, ScoringMethod: "deterministic"), Json);
                db.Recommendations.Add(new Recommendation
                {
                    RoomId = roomId,
                    Rank = rank++,
                    PartnerId = candidate.PartnerId,
                    PlaceId = candidate.PlaceId,
                    SessionId = candidate.SessionId,
                    Title = Cut(candidate.Title, 120),
                    Area = candidate.Area is null ? null : Cut(candidate.Area, 140),
                    MatchScore = (byte)pick.Total,
                    EstimatedSpend = candidate.Facts.PricePerPerson * set.Group.GroupSize,
                    // Scores and explanations come from facts evaluated by C#.
                    Reasons = JsonSerializer.Serialize(ruleScore.Reasons, Json),
                    Scores = scores,
                    RuleScores = ruleScores,
                    RankedBy = outcome.RankedBy,
                    RankNote = outcome.Note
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
                Title = "Recommendations are ready", Detail = writableRoom.Name
            }));
            writableRoom.Stage = "recs";
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            if (!await db.Recommendations.AnyAsync(r => r.RoomId == roomId, cancellationToken))
                return (null, RoomResult.Conflict("No results were saved. Please try again."));
            return (await ReadAsync(roomId, null, null, cancellationToken), null);
        }

        return (await ReadAsync(roomId, set, set.Candidates.Count, cancellationToken), null);
    }

    private async Task<string?> WaitingReasonAsync(int roomId, CancellationToken token)
    {
        if (await db.RoomMembers.AnyAsync(m => m.RoomId == roomId && m.Status == "invited" && m.Room.GatherType != "other", token))
            return InvitationWaitingMessage;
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
                r.GatherType, r.Stage, r.StartDate, r.EndDate,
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
                r.Id, r.Rank, r.PartnerId, r.PlaceId, r.SessionId, r.Title, r.Area,
                r.EstimatedSpend, r.RankedBy, r.RuleScores,
                PartnerCategory = r.Partner != null ? r.Partner.Category : null,
                PartnerType = r.Partner != null ? r.Partner.PartnerType : null,
                PlaceCategory = r.Place != null ? r.Place.Category : null,
                FreePriceLabel = r.Place != null ? r.Place.PriceLabel : null,
                ActivityCategory = r.Session != null ? r.Session.Activity.Category : null,
                City = r.Partner != null ? r.Partner.City.Name : r.Place != null && r.Place.City != null ? r.Place.City.Name : null,
                SessionDate = r.Session != null ? r.Session.SessionDate : (DateOnly?)null,
                StartTime = r.Session != null ? r.Session.StartTime : (TimeOnly?)null,
                Duration = r.Session != null ? r.Session.Activity.DurationMinutes : (short?)null,
                Rating = r.Place != null ? r.Place.Rating : null,
                Reviews = r.Place != null ? r.Place.RatingCount : null,
                PartnerPhoto = r.Partner != null
                    ? r.Partner.GalleryPhotos.OrderByDescending(g => g.IsCover).ThenBy(g => g.SortOrder).Select(g => g.Url).FirstOrDefault()
                    : null,
                PlacePhoto = r.Place != null
                    ? r.Place.GalleryPhotos.OrderByDescending(g => g.IsCover).ThenBy(g => g.SortOrder).Select(g => g.Url).FirstOrDefault()
                    : null,
                PartnerTags = r.Partner!.PartnerTags.Select(t => t.Tag.Name).ToList(),
                PlaceTags = r.Place!.PlaceTags.Select(t => t.Tag.Name).ToList()
            })
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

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
            var cat = r.ActivityCategory ?? r.PartnerCategory ?? r.PlaceCategory ?? "";
            var kind = r.PartnerType == "restaurant" ? "Restaurant" : r.PartnerType == "activity" ? "Activity" : "Destination";
            var hours = r.SessionId != null && (rule?.SuggestedDate ?? r.SessionDate) is { } date &&
                (rule?.SuggestedTime ?? r.StartTime) is { } time
                ? $"{Day(date)} · {time.ToString("HH:mm", CultureInfo.InvariantCulture)}" + ((rule?.DurationMinutes ?? r.Duration) is { } d ? $" ({Duration(d)})" : "")
                : r.SessionId is null && rule?.SuggestedDate is { } matched
                    ? $"{Day(matched)}" + (rule.SuggestedTime is { } at ? $" · {at.ToString("HH:mm", CultureInfo.InvariantCulture)}" : "") + " · everyone is free"
                    : window;
            var currentPrice = await CataloguePrice.CurrentAsync(db, r.PartnerId, r.PlaceId, r.SessionId, cancellationToken);
            if (currentPrice.HasValue) currentPrice = Math.Round(currentPrice.Value, 2);
            bool priceChanged = currentPrice.HasValue && perPerson.HasValue && currentPrice != perPerson;
            var reasons = PublicReasons(rule, r.SessionId.HasValue, priceChanged);
            items.Add(new RecommendationItemDto(
                r.Id, r.Rank,
                r.PartnerId is { } partnerId ? $"partner-{partnerId}" : $"place-{r.PlaceId}",
                r.Title,
                PhotoKey(r.PartnerPhoto ?? r.PlacePhoto),
                CategoryLabel(cat, kind),
                r.Area ?? r.City ?? "",
                "",
                CataloguePrice.PerPerson(perPerson, r.PartnerType == "restaurant" ? "About " : r.PlaceId is not null ? "From " : ""),
                null, reasons, [],
                hours,
                r.Rating,
                r.Reviews,
                (r.PartnerTags.Count > 0 ? r.PartnerTags : r.PlaceTags).Take(4).ToList(),
                perPerson is null ? null : r.EstimatedSpend,
                r.SessionId,
                r.SessionId is int sessionId && (rule?.SuggestedDate ?? r.SessionDate) is DateOnly sessionDate &&
                    (rule?.SuggestedTime ?? r.StartTime) is TimeOnly sessionTime
                    ? new RecommendationSessionDto(sessionId, sessionDate, sessionTime.ToString("HH:mm", CultureInfo.InvariantCulture))
                    : null, r.RankedBy,
                null,
                rule?.SuggestedDate ?? r.SessionDate, rule?.SuggestedTime ?? r.StartTime,
                rule?.DurationMinutes ?? r.Duration, r.City, currentIds?.Contains(r.Id),
                currentIds != null && !currentIds.Contains(r.Id)
                    ? "This option no longer meets the group’s availability or eligibility requirements." : null,
                currentPrice, priceChanged));
        }

        string? message = null;
        if (items.Count < Keep)
        {
            set ??= await candidates.FindAsync(roomId, cancellationToken);
            candidateCount ??= set?.Candidates.Count;
            message = set is null ? null : FewMessage(set, items.Count);
        }
        if (items.Count == 0)
        {
            if (candidateCount == 0) return new RecommendationsPayloadDto([], message, 0, "noCandidates");
            return new RecommendationsPayloadDto([], "The manager can now find the top 3.", null, "ready");
        }
        return new RecommendationsPayloadDto(items, message, null, WishSummary: await WishSummaryAsync(roomId, cancellationToken));
    }

    // Build public explanations from saved group-level facts. Never parse old prose, scores, private
    // wishes or personal locations into an API response.
    private static IReadOnlyList<string> PublicReasons(SavedScores? saved, bool fixedSession, bool priceChanged)
    {
        var reasons = new List<string>();
        if (saved is { ScoringMethod: "deterministic", SuggestedDate: not null, SuggestedTime: not null, DurationMinutes: > 0 })
        {
            var minutes = Duration(saved.DurationMinutes.Value);
            reasons.Add(fixedSession
                ? $"The full {minutes} session fit the group’s shared availability when saved."
                : $"A shared time was available for the full {minutes} visit when saved.");
        }

        if (saved?.PublicEvidence?.InterestMatch == true)
            reasons.Add("The listing matched some of the group’s selected interests when saved.");
        if (saved?.PublicEvidence?.DietCovered == true)
            reasons.Add("The listing covered the group’s submitted dietary requirements when saved.");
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

    private static string Duration(int minutes) =>
        minutes % 60 == 0 ? $"{minutes / 60} h" : minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60} min";

    private static string Cut(string value, int max) => value.Length <= max ? value : value[..max];
}
