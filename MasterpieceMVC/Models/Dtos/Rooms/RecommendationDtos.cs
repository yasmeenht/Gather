namespace MasterpieceMVC.Models.Dtos.Rooms;

/// <summary>
/// One of the room's top 3, in the shape recommendations.js and combine.js draw.
/// Built from the saved recommendations row, so a reload shows the same item.
/// </summary>
public record RecommendationItemDto(
    int Id,
    int Rank,
    string ProviderId,                          // "partner-12" or "place-4" (providers-store.js keys)
    string Name,
    string? Ph,                                 // photo key; null = the page uses the room type's photo
    string Cat,
    string Area,
    string Dist,                                // the city: there is no distance data yet
    string Price,                               // "15 JD per person"
    int Match,
    IReadOnlyList<string> Why,
    IReadOnlyList<object[]> Scores,             // [label, percent] pairs
    string Hours,
    decimal? Rating,
    int? Reviews,
    IReadOnlyList<string> Tags,
    decimal? EstimatedSpend,
    int? SessionId,
    RecommendationSessionDto? Session = null, string RankedBy = "rules");

public record RecommendationSessionDto(int Id, DateOnly Date, string Time);

/// <summary>GET/POST /api/rooms/{id}/recommendations. Message explains fewer than three; Candidates is how many passed the hard filters.</summary>
public record RecommendationsPayloadDto(
    IReadOnlyList<RecommendationItemDto> Items,
    string? Message,
    int? Candidates,
    string State = "saved");

/// <summary>Generate requires an explicit manager action. Regenerate is retained only to reject legacy requests.</summary>
public record GenerateRecommendationsRequest(bool Regenerate = false, bool Generate = false);
