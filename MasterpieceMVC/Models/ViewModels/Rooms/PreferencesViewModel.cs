using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.ViewModels.Rooms;

/// <summary>
/// PUT /api/rooms/{id}/preferences: the current member's answers from the six preference steps.
/// There is no member id here: the server always saves the signed-in user's own row.
/// </summary>
public class PreferencesViewModel : IValidatableObject
{
    /// <summary>Most the member will spend per person, in JD. Required even in a draft (CK_preferences_budget).</summary>
    public decimal Budget { get; set; }

    /// <summary>true = "Submit to room" (sets submitted_at); false = save as a draft.</summary>
    public bool Submit { get; set; }

    /// <summary>The days the member is free, with an hour range each.</summary>
    public List<SlotInput> Slots { get; set; } = [];

    /// <summary>preference_options ids the member picked.</summary>
    public List<int> OptionIds { get; set; } = [];

    [StringLength(80)]
    public string? Area { get; set; }

    public string? Region { get; set; }

    public short? MaxDistance { get; set; }

    public string? DistanceUnit { get; set; }

    [StringLength(1500)]
    public string? Details { get; set; }

    public List<string> Limits { get; set; } = [];

    public bool WantsGuide { get; set; }

    // Exercise 6 (written by the project owner).
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        yield break;
    }

    // Exercise 6 (written by the project owner). Called by PreferenceService with the room's dates.
    public IEnumerable<ValidationResult> ValidateRoomDates(DateOnly start, DateOnly end) => [];
}

/// <summary>One free day: from FromHour to ToHour (24-hour clock).</summary>
public class SlotInput
{
    public DateOnly Date { get; set; }
    public byte FromHour { get; set; }
    public byte ToHour { get; set; }
}
