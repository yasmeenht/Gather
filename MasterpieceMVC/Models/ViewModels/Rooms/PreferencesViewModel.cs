using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.ViewModels.Rooms;

/// <summary>
/// The current member's answers from the six preference steps.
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

    // Supply a verified starting pin in kilometres. Never derive an origin from area text.
    public decimal? OriginLatitude { get; set; }
    public decimal? OriginLongitude { get; set; }

    public short? MaxDistance { get; set; }

    public string? DistanceUnit { get; set; }

    /// <summary>Old free-text details. The page no longer edits them: null (left out) keeps the saved value.</summary>
    [StringLength(1500)]
    public string? Details { get; set; }

    /// <summary>Old limits. The page no longer edits them: null (left out) keeps the saved value.</summary>
    public List<string>? Limits { get; set; }

    public bool WantsGuide { get; set; }

    /// <summary>A must, not a wish.</summary>
    public bool NeedsStepFree { get; set; }

    /// <summary>tags ids this member wants, and wants to avoid.</summary>
    [MaxLength(60)]
    public List<int> WantIds { get; set; } = [];
    [MaxLength(60)]
    public List<int> AvoidIds { get; set; } = [];

    /// <summary>Scoring categories with priority: budget, city, interests, setting.</summary>
    [MaxLength(10)]
    public List<string> Matters { get; set; } = [];

    /// <summary>The wish in the member's own words. Optional.</summary>
    [StringLength(300)]
    public string? Wishes { get; set; }

    // Exercise 6 (written by the project owner).
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Budget <= 0)
        {
            yield return new ValidationResult("Set your budget first.", [nameof(Budget)]);
        }
        if (Submit && Slots.Count == 0)
        {
            yield return new ValidationResult("Pick at least one day you're free.", [nameof(Slots)]);
        }
        foreach (var slot in Slots)
        {
            if(slot.FromHour < 9 || slot.ToHour > 24 || (slot.FromHour >= slot.ToHour))
            {
                yield return new ValidationResult($"Hours on {slot.Date} must be between 9:00 and 24:00, and end after they start.", [nameof(Slots)]);
            }
        }
        // Rule 5: one slot per day (the database has a unique index on preference_id + available_on).
        foreach (var repeated in Slots.GroupBy(slot => slot.Date).Where(group => group.Count() > 1))
        {
            yield return new ValidationResult($"You picked {repeated.Key} twice.", [nameof(Slots)]);
        }
    }

    // Exercise 6 (written by the project owner). Called by PreferenceService with the room's dates.
    public IEnumerable<ValidationResult> ValidateRoomDates(DateOnly start, DateOnly end)
    {
        // Rule 6: every free day is inside the room's possible dates.
        foreach (var slot in Slots)
        {
            if (slot.Date < start || slot.Date > end)
            {
                yield return new ValidationResult($"{slot.Date} is outside this room's dates ({start} – {end}).", [nameof(Slots)]);
            }
        }
    }
}

/// <summary>One free day: from FromHour to ToHour (24-hour clock).</summary>
public class SlotInput
{
    public DateOnly Date { get; set; }
    public byte FromHour { get; set; }
    public byte ToHour { get; set; }
}
