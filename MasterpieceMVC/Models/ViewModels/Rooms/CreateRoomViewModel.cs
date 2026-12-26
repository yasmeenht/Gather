using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.ViewModels.Rooms;

/// <summary>The Create a Gather form. Limits match the rooms table.</summary>
public class CreateRoomViewModel : IValidatableObject
{
    [Required(ErrorMessage = "Give your Gather a name.")]
    [StringLength(100, ErrorMessage = "The name can be at most 100 characters.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Choose a type.")]
    [RegularExpression("^(restaurant|activity|tourism|other)$", ErrorMessage = "Choose a valid type.")]
    public string GatherType { get; set; } = "";

    /// <summary>City name, for example "Amman". Not used for trips; the controller looks up its id.</summary>
    [StringLength(60)]
    public string? City { get; set; }

    /// <summary>Trips only; empty means anywhere.</summary>
    [RegularExpression("^(north|central|south)$", ErrorMessage = "Choose a valid region.")]
    public string? Region { get; set; }

    [StringLength(140, ErrorMessage = "The area can be at most 140 characters.")]
    public string? Area { get; set; }

    [StringLength(1000, ErrorMessage = "The note can be at most 1000 characters.")]
    public string? Note { get; set; }

    [RegularExpression("^#[0-9A-Fa-f]{6}$", ErrorMessage = "Choose a valid colour.")]
    public string CoverColor { get; set; } = "#3347FF";

    [Required(ErrorMessage = "Start date is missing.")]
    public DateOnly? StartDate { get; set; }

    [Required(ErrorMessage = "End date is missing.")]
    public DateOnly? EndDate { get; set; }


    /// <summary>Activities only, optional: activities for older people are then left out.</summary>
    [Range(0, 99, ErrorMessage = "Enter an age from 0 to 99.")]
    public byte? YoungestAge { get; set; }

    // Event fields: only for GatherType "other".

    /// <summary>Occasion name, for example "Birthday". The service looks up its tag id.</summary>
    [StringLength(60)]
    public string? Occasion { get; set; }

    [Range(typeof(decimal), "0.01", "100000", ErrorMessage = "Enter a budget above 0.")]
    public decimal? EventBudget { get; set; }

    [Range(1, 1000, ErrorMessage = "Guests must be between 1 and 1000.")]
    public short? GuestCount { get; set; }

    /// <summary>When the event starts.</summary>
    public TimeOnly? EventTime { get; set; }

    [RegularExpression("^(scratch|venue_chosen|finishing)$", ErrorMessage = "Choose a valid planning stage.")]
    public string? PlanningStage { get; set; }

    [RegularExpression("^(full|venue_setup|decorations|space_only)$", ErrorMessage = "Choose a valid support option.")]
    public string? Support { get; set; }

    /// <summary>Rules that involve more than one field, matching the database check constraints.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartDate is not null && EndDate is not null && EndDate < StartDate)
            yield return new ValidationResult("The end date can't be before the start date.", [nameof(EndDate)]);

        if (GatherType == "other")
        {
            if (string.IsNullOrWhiteSpace(Occasion))
                yield return new ValidationResult("Choose an occasion.", [nameof(Occasion)]);
            if (EventBudget is null)
                yield return new ValidationResult("Enter a budget for the event.", [nameof(EventBudget)]);
            if (GuestCount is null)
                yield return new ValidationResult("Enter how many guests you expect.", [nameof(GuestCount)]);
            if (EventTime is null)
                yield return new ValidationResult("Choose when the event starts.", [nameof(EventTime)]);
            if (EndDate != StartDate)
                yield return new ValidationResult("An event is on one day.", [nameof(EndDate)]);
        }
        else if (Note is { Length: > 240 })
            yield return new ValidationResult("The note can be at most 240 characters.", [nameof(Note)]);
        // For other types the controller clears the event fields (the page always sends defaults).

        // Today's date in Amman, not the server's clock (UTC can still be "yesterday").
        var amman = TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman");
        var todayInAmman = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, amman));

        if (StartDate is not null && StartDate < todayInAmman)
            yield return new ValidationResult("The start date can't be in the past.", [nameof(StartDate)]);
     }
}