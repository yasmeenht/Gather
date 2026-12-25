using System.ComponentModel.DataAnnotations;
using MasterpieceMVC.Services.Tours;

namespace MasterpieceMVC.Models.ViewModels.Partners;

/// <summary>A tour as its guide sees it. Next: its first open fixed date.</summary>
public sealed record WorkspaceTour(TourFacts Facts, string Status, Moderation Moderation, DateOnly? Next)
{
    public bool Paused => Status == "paused";
}

/// <summary>The form of a tour. Stops and Hours stay empty while a group already uses the tour: then they cannot change.</summary>
public sealed class TourInput
{
    [Required(ErrorMessage = "Give your tour a name."), StringLength(120)] public string Name { get; set; } = "";
    [Required(ErrorMessage = "Tell groups what the day is like."), StringLength(1000)] public string Summary { get; set; } = "";
    [MaxLength(8, ErrorMessage = "A tour has at most eight places.")] public int[]? Stops { get; set; }
    public string?[]? Notes { get; set; }
    [Range(0.5, 14, ErrorMessage = "A tour lasts between half an hour and 14 hours.")] public decimal? Hours { get; set; }
    public bool FixedDates { get; set; }
    [Range(0, 100000, ErrorMessage = "Enter a price of 0 or more.")] public decimal? GroupPrice { get; set; }
    [Range(0, 100000, ErrorMessage = "Enter a price of 0 or more.")] public decimal? PersonPrice { get; set; }
    public bool EntryIncluded { get; set; }
    [Range(1, 500, ErrorMessage = "The smallest group is 1 or more.")] public short MinGroup { get; set; } = 1;
    [Range(1, 500, ErrorMessage = "The largest group is between 1 and 500.")] public short MaxGroup { get; set; } = 10;
    [StringLength(200)] public string? MeetingPoint { get; set; }
    [RegularExpression("included|own|unknown", ErrorMessage = "Choose how people travel.")] public string Transport { get; set; } = "unknown";
    [StringLength(500)] public string? Included { get; set; }
    [StringLength(500)] public string? NotIncluded { get; set; }
    [MaxLength(40)] public string[]? Traits { get; set; }
    [MaxLength(30)] public string[]? Languages { get; set; }
}

/// <summary>A destination a guide can put on the route. Entry is null while Gather does not know the fee.</summary>
public sealed record TourDestination(int Id, string Name, string Area, decimal? Entry, string? Hours);

public sealed class TourEditorViewModel
{
    public int? Id { get; init; }
    public required TourInput Input { get; init; }
    public required IReadOnlyList<TourDestination> Destinations { get; init; }
    public required IReadOnlyList<string> GuideLanguages { get; init; }
    public decimal GuideFee { get; init; }
    public string? Photo { get; init; }
    /// <summary>A group asked for this tour or planned it, so the route, the length and the kind of booking stay.</summary>
    public bool InUse { get; init; }
    public bool ReadOnly { get; init; }
    public string? Problem { get; set; }

    public IEnumerable<(TourDestination Place, string? Note)> Route => (Input.Stops ?? [])
        .Select((id, index) => (Place: Destinations.FirstOrDefault(row => row.Id == id), Note: Input.Notes?.ElementAtOrDefault(index)))
        .Where(row => row.Place is not null).Select(row => (row.Place!, row.Note));
}

public sealed record TourDateRow(int Id, int TourId, string Tour, DateOnly Date, TimeOnly Start, int Minutes, short Seats, short OtherSeats, int Gather, string Status, string? Reason)
{
    public int Taken => Gather + OtherSeats;
    public int Free => Math.Max(0, Seats - Taken);
    public bool Cancelled => Status == "cancelled";
}

public sealed record TourDatesViewModel(IReadOnlyList<(int Id, string Name)> Tours, IReadOnlyList<TourDateRow> Upcoming, IReadOnlyList<TourDateRow> Earlier, bool ReadOnly);

public sealed record TourDateDialog(TourDateRow? Row, IReadOnlyList<(int Id, string Name)> Tours, int? TourId, DateOnly Tomorrow);
public sealed record TourDateCancelDialog(TourDateRow Row, int Groups);

public sealed record TourDateInput(int TourId, DateOnly? Date, TimeOnly? Time, [Range(1, 500, ErrorMessage = "Enter 1 seat or more.")] short Seats,
    [Range(0, 500, ErrorMessage = "Enter 0 seats or more.")] short OtherSeats = 0, [Range(1, 12, ErrorMessage = "Repeat a date at most 12 weeks.")] int Repeat = 1);

public sealed record GuideTimesInput([Range(0, 720, ErrorMessage = "Choose how early groups must ask.")] short NoticeHours,
    [Range(1, 10, ErrorMessage = "Choose between 1 and 10 tours a day.")] byte ToursPerDay);
