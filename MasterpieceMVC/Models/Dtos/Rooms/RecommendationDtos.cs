using MasterpieceMVC.Services.Tours;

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
    string Dist,                                // empty on shared responses to protect starting points
    string Price,                               // "15 JD per person"
    int? Match,
    IReadOnlyList<string> Why,
    IReadOnlyList<object[]> Scores,             // [label, percent] pairs
    string Hours,
    decimal? Rating,
    int? Reviews,
    IReadOnlyList<string> Tags,
    decimal? EstimatedSpend,
    int? SessionId,
    RecommendationSessionDto? Session = null, string RankedBy = "rules",
    RecommendationWhyDto? Explain = null, DateOnly? SuggestedDate = null,
    TimeOnly? SuggestedTime = null, int? DurationMinutes = null, string? City = null,
    bool? Available = null, string? UnavailableReason = null,
    decimal? CurrentPricePerPerson = null, bool PriceChanged = false,
    IReadOnlyList<StatedFactDto>? Stated = null, int ScoringVersion = 1,
    SavedOffer? Offer = null, TourFacts? Tour = null, int? DepartureId = null);

/// <summary>The restaurant's offer that is already inside the price the group votes on.</summary>
public record SavedOffer(int Id, string Title, int Percent);

/// <summary>What the place itself says, for example ("Setting", "Outdoor"). Value is null when it says nothing about it.</summary>
public record StatedFactDto(string Label, string? Value);

/// <summary>C06 "Why these 3": the saved rule numbers next to the final numbers, and what the AI moved.</summary>
public record RecommendationWhyDto(
    IReadOnlyList<WhyPartDto> Parts,
    IReadOnlyList<WhyMoveDto> Moved,
    int RuleTotal,
    string? Note,
    string? ScoringMethod = null,
    int BasePoints = 5);

/// <summary>One scoring part: rule points of rule maximum, final points of final maximum.</summary>
public record WhyPartDto(string Part, string Label, int Rule, int RuleMax, int Final, int FinalMax);

/// <summary>A maximum the AI moved (at most ±5), with a factual description of the change.</summary>
public record WhyMoveDto(string Label, int From, int To, string Reason);

public record RecommendationSessionDto(int Id, DateOnly Date, string Time);

/// <summary>The saved shortlist. Message explains fewer than three; Candidates omits privately filtered pool sizes.</summary>
public record RecommendationsPayloadDto(
    IReadOnlyList<RecommendationItemDto> Items,
    string? Message,
    int? Candidates,
    string State = "saved",
    IReadOnlyList<string>? WishSummary = null,
    bool WithoutGuide = false);

/// <summary>Generate requires an explicit manager action. Regenerate is retained only to reject legacy requests.</summary>
public record GenerateRecommendationsRequest(bool Regenerate = false, bool Generate = false);
