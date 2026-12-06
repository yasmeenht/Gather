using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using MasterpieceMVC.Data;
using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Matching;

/// <summary>
/// The room's top 3: generate once everyone has submitted, save atomically, read back the saved rows.
/// Only joined members get anything; everyone else gets NotFound (404).
/// </summary>
public class RecommendationService(GatherDbContext db, CandidateService candidates, RoomQueryService rooms)
{
    public const string WaitingMessage = "Waiting for everyone's preferences.";
    public const string EventMessage = "Event offers come from partners. This opens on Day 7.";
    private const int Keep = 3;
    private const int ShortlistSize = 8;
    // Readable JSON in SQL ("everyone's", not "everyone's"); the column is only read by this app.
    private static readonly JsonSerializerOptions Json = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static readonly string[] GenerateStages = ["setup", "prefs", "recs"];
    private static readonly string[] RegenerateStages = ["prefs", "recs"];

    private static readonly (string Part, string Label)[] ScoreBars =
    [
        ("dates", "Dates"), ("hours", "Hours"), ("budget", "Budget"),
        ("city", "City"), ("interests", "Interests"), ("setting", "Setting")
    ];

    private sealed record SavedScores(
        [property: JsonPropertyName("parts")] IReadOnlyDictionary<string, int>? Parts,
        [property: JsonPropertyName("max")] IReadOnlyDictionary<string, int>? Maxima);

    /// <summary>The saved top 3. Null when I'm not a joined member.</summary>
    public async Task<RecommendationsPayloadDto?> GetAsync(int roomId, int userId, CancellationToken cancellationToken = default)
    {
        var access = await rooms.FindForMemberAsync(roomId, userId);
        if (access is null || access.MyStatus != "joined") return null;
        return await ReadAsync(roomId, null, null, cancellationToken);
    }

    /// <summary>
    /// POST: builds the top 3 when there is none yet (or the manager regenerates before voting) and returns
    /// the saved rows. Existing rows come back unchanged.
    /// </summary>
    public async Task<(RecommendationsPayloadDto? Payload, RoomResult? Fail)> GenerateAsync(
        int roomId, int userId, bool regenerate, CancellationToken cancellationToken = default)
    {
        var access = await rooms.FindForMemberAsync(roomId, userId);
        if (access is null || access.MyStatus != "joined") return (null, RoomResult.NotFound);

        var room = await db.Rooms.FirstAsync(r => r.Id == roomId, cancellationToken);
        if (room.Moderation != "active") return (null, RoomResult.Invalid("This room is suspended."));

        // Event rooms: offers come from partners (Day 7). Nothing to save.
        if (room.GatherType == "other") return (new RecommendationsPayloadDto([], EventMessage, 0), null);

        var joined = await db.RoomMembers.CountAsync(m => m.RoomId == roomId && m.Status == "joined", cancellationToken);
        var wishFocuses = await db.Preferences.AsNoTracking()
            .Where(p => p.Member.RoomId == roomId && p.Member.Status == "joined" && p.SubmittedAt != null)
            .OrderBy(p => p.MemberId)
            .Select(p => p.WishFocus)
            .ToListAsync(cancellationToken);
        if (joined == 0 || wishFocuses.Count < joined) return (null, RoomResult.Invalid(WaitingMessage));

        var hasRows = await db.Recommendations.AnyAsync(r => r.RoomId == roomId, cancellationToken);
        if (hasRows && !regenerate) return (await ReadAsync(roomId, null, null, cancellationToken), null);

        if (regenerate)
        {
            if (!access.IsManager) return (null, RoomResult.Forbidden("Only the room manager can find new matches."));
            if (!RegenerateStages.Contains(room.Stage) || await db.VoteRounds.AnyAsync(v => v.RoomId == roomId, cancellationToken))
                return (null, RoomResult.Invalid("Voting has started, so the top 3 can't change now."));
        }
        else if (!GenerateStages.Contains(room.Stage))
        {
            // Past voting with no rows (should not happen): show what is saved, change nothing.
            return (await ReadAsync(roomId, null, null, cancellationToken), null);
        }

        // The checks above already allow only setup, prefs and recs; the guard is the single rule book.
        if (!RoomStageGuard.CanMove(room.Stage, "recs"))
            return (null, RoomResult.Invalid("Matches can't change at this stage."));

        var set = await candidates.FindAsync(roomId, cancellationToken);
        if (set is null) return (null, RoomResult.NotFound);

        var maxima = RoomMaxima.Calculate(wishFocuses.Select(Parse<Dictionary<string, string>>)
            .OfType<IReadOnlyDictionary<string, string>>());
        // Keep the eight highest-scoring candidates in memory. Only the first three are saved.
        var shortlist = set.Candidates
            .Select(c => (Candidate: c, Result: RuleScorer.Score(set.Group.Facts, c.Facts, maxima)))
            .OrderByDescending(x => x.Result.Score)
            .ThenBy(x => x.Candidate.Facts.Date ?? DateOnly.MaxValue)
            .ThenBy(x => x.Candidate.Facts.Start ?? TimeOnly.MaxValue)
            .ThenBy(x => x.Candidate.Title, StringComparer.OrdinalIgnoreCase)
            .Take(ShortlistSize)
            .ToList();

        // One transaction: old rows out, new rows in, stage = recs. Two members pressing at once:
        // the room's row_version makes the second save fail, and that member just reads the first one's rows.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await db.Recommendations.Where(r => r.RoomId == roomId).ExecuteDeleteAsync(cancellationToken);
            var rank = (byte)1;
            foreach (var (candidate, result) in shortlist.Take(Keep))
            {
                var scores = JsonSerializer.Serialize(new SavedScores(result.Parts, maxima), Json);
                db.Recommendations.Add(new Recommendation
                {
                    RoomId = roomId,
                    Rank = rank++,
                    PartnerId = candidate.PartnerId,
                    PlaceId = candidate.PlaceId,
                    SessionId = candidate.SessionId,
                    Title = Cut(candidate.Title, 120),
                    Area = candidate.Area is null ? null : Cut(candidate.Area, 140),
                    MatchScore = (byte)Math.Clamp(result.Score, 0, 100),
                    EstimatedSpend = candidate.Facts.PricePerPerson * set.Group.GroupSize,
                    Reasons = JsonSerializer.Serialize(result.Reasons, Json),
                    Scores = scores,
                    RuleScores = scores,
                    RankedBy = "rules"
                });
            }
            room.Stage = "recs";
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            return (await ReadAsync(roomId, null, null, cancellationToken), null);
        }

        return (await ReadAsync(roomId, set, set.Candidates.Count, cancellationToken), null);
    }

    // ---------- reading the saved rows ----------

    private async Task<RecommendationsPayloadDto> ReadAsync(int roomId, CandidateSet? set, int? candidateCount, CancellationToken cancellationToken)
    {
        var room = await db.Rooms.AsNoTracking().Where(r => r.Id == roomId)
            .Select(r => new
            {
                r.GatherType, r.StartDate, r.EndDate,
                Joined = r.RoomMembers.Count(m => m.Status == "joined")
            })
            .FirstAsync(cancellationToken);
        if (room.GatherType == "other") return new RecommendationsPayloadDto([], EventMessage, 0);

        var rows = await db.Recommendations
            .AsNoTracking()
            .Where(r => r.RoomId == roomId)
            .OrderBy(r => r.Rank)
            .Select(r => new
            {
                r.Id, r.Rank, r.PartnerId, r.PlaceId, r.SessionId, r.Title, r.Area,
                r.MatchScore, r.EstimatedSpend, r.Reasons, r.Scores,
                PartnerCategory = r.Partner != null ? r.Partner.Category : null,
                PartnerType = r.Partner != null ? r.Partner.PartnerType : null,
                PlaceCategory = r.Place != null ? r.Place.Category : null,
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
                PartnerTags = r.Partner != null ? r.Partner.PartnerTags.Select(t => t.Tag.Name).Take(4).ToList() : new List<string>(),
                PlaceTags = r.Place != null ? r.Place.PlaceTags.Select(t => t.Tag.Name).Take(4).ToList() : new List<string>()
            })
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        var groupSize = Math.Max(1, room.Joined);
        var window = $"Your dates: {Day(room.StartDate)}" + (room.EndDate != room.StartDate ? $" – {Day(room.EndDate)}" : "");
        var items = rows.Select(r =>
        {
            var perPerson = r.EstimatedSpend is { } spend ? Math.Round(spend / groupSize, 2) : 0;
            var saved = Parse<SavedScores>(r.Scores);
            IReadOnlyDictionary<string, int> parts = saved?.Parts ?? Parse<Dictionary<string, int>>(r.Scores) ?? [];
            var maxima = saved?.Maxima ?? RoomMaxima.Defaults;
            var cat = r.ActivityCategory ?? r.PartnerCategory ?? r.PlaceCategory ?? "";
            var kind = r.PartnerType == "restaurant" ? "Restaurant" : r.PartnerType == "activity" ? "Activity" : "Destination";
            var hours = r.SessionDate is { } date && r.StartTime is { } time
                ? $"{Day(date)} · {time.ToString("HH:mm", CultureInfo.InvariantCulture)}" + (r.Duration is { } d ? $" ({Duration(d)})" : "")
                : window;
            return new RecommendationItemDto(
                r.Id, r.Rank,
                r.PartnerId is { } partnerId ? $"partner-{partnerId}" : $"place-{r.PlaceId}",
                r.Title,
                PhotoKey(r.PartnerPhoto ?? r.PlacePhoto),
                string.IsNullOrWhiteSpace(cat) ? kind : $"{cat} · {kind}",
                r.Area ?? r.City ?? "",
                r.City ?? "",
                (r.PartnerType == "restaurant" ? "About " : r.PlaceId is not null ? "From " : "") + $"{Money(perPerson)} JD per person",
                r.MatchScore,
                Parse<List<string>>(r.Reasons) ?? [],
                ScoreBars.Select(b =>
                {
                    var max = maxima.GetValueOrDefault(b.Part);
                    if (max <= 0) max = RoomMaxima.Defaults[b.Part];
                    return new object[] { b.Label, (int)Math.Round(100.0 * parts.GetValueOrDefault(b.Part) / max) };
                }).ToList(),
                hours,
                r.Rating,
                r.Reviews,
                r.PartnerTags.Count > 0 ? r.PartnerTags : r.PlaceTags,
                r.EstimatedSpend,
                r.SessionId,
                r.SessionId is int sessionId && r.SessionDate is DateOnly sessionDate && r.StartTime is TimeOnly sessionTime
                    ? new RecommendationSessionDto(sessionId, sessionDate, sessionTime.ToString("HH:mm", CultureInfo.InvariantCulture))
                    : null);
        }).ToList();

        string? message = null;
        if (items.Count < Keep)
        {
            set ??= await candidates.FindAsync(roomId, cancellationToken);
            candidateCount ??= set?.Candidates.Count;
            message = set is null ? null : FewMessage(set, items.Count);
        }
        return new RecommendationsPayloadDto(items, message, candidateCount);
    }

    /// <summary>Why there are fewer than three: what removes a place (CandidateService).</summary>
    private static string FewMessage(CandidateSet set, int count)
    {
        if (count == 0) return set.EmptyReason ?? "Nothing fits everyone yet.";
        var cap = Money(set.Group.Facts.LowestBudget * CandidateService.BudgetCap);
        var only = count == 1 ? "Only 1" : $"Only {count}";
        var diet = set.Group.DietNeeds.Count == 0 ? "" : ", covers everyone's diet";
        return set.Group.GatherType switch
        {
            "restaurant" => $"{only} restaurant{(count == 1 ? " is" : "s are")} open when everyone is free{diet} and under {cap} JD per person.",
            "activity" => $"{only} {(count == 1 ? "activity has" : "activities have")} an open session for your dates and your group of {set.Group.GroupSize}{diet}, under {cap} JD.",
            _ => $"{only} destination{(count == 1 ? "" : "s")} {(set.Group.Region is null ? "" : "in your region ")}under {cap} JD."
        };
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

    private static string Money(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Cut(string value, int max) => value.Length <= max ? value : value[..max];
}
