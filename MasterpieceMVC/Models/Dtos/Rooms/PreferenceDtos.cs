using MasterpieceMVC.Services.Matching;
namespace MasterpieceMVC.Models.Dtos.Rooms;

/// <summary>
/// The questions for this room's type, my own saved answers
/// (in the preferences page's shape) and how many joined members have submitted.
/// </summary>
public record PreferencesPayloadDto(
    IReadOnlyDictionary<string, IReadOnlyList<PreferenceOptionDto>> Options,
    MyPreferencesDto? Mine,
    PreferenceProgressDto Progress,
    IReadOnlyList<WishTraitDto> Traits);

/// <summary>One attribute this member can want or avoid (table tags).</summary>
public record WishTraitDto(int Id, string Kind, string Name);

/// <summary>One answer button. Options are grouped by question ("cuisine", "mood", …).</summary>
public record PreferenceOptionDto(int Id, string Label, bool AllowsMany, short SortOrder);

/// <summary>
/// My answers in the page's own shape: av = ISO calendar date → [from hour, to hour],
/// sel = question → chosen labels, radius = max distance, text = details, cons = limits, wish = what matters most.
/// </summary>
public record MyPreferencesDto(
    IReadOnlyDictionary<string, int[]> Av,
    decimal Budget,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Sel,
    string? Area,
    int? Radius,
    string? Text,
    IReadOnlyList<string> Cons,
    bool Guide,
    bool Submitted,
    string? Wish, IReadOnlyList<string> Matters, IReadOnlyList<int> Wants, IReadOnlyList<int> Avoids, IReadOnlyList<int> FromText, bool NeedsStepFree,
    decimal? OriginLatitude = null, decimal? OriginLongitude = null, string? DistanceUnit = null);

public record PreferenceProgressDto(int Joined, int Submitted, int PendingInvites);

/// <summary>
/// The only preference data the room lists carry: one "group" entry for the combine page's summary chips.
/// No member's own budget, days or text.
/// </summary>
public record GroupPreferenceDto(decimal? Budget, IReadOnlyDictionary<string, IReadOnlyList<string>> Selections,
    int Submitted, int Joined, string DietStatus, string? Area, string AreaStatus, IReadOnlyList<SharedWindow> SharedAvailability,
    string AvailabilityStatus = "waiting");
