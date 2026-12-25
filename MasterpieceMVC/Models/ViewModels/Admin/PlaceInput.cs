using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.ViewModels.Admin;

public sealed record PlaceInput(
    [Required, StringLength(120)] string Name,
    [Required, RegularExpression("destination|venue")] string Kind,
    [Required, StringLength(80)] string Category,
    int? CityId,
    [Required, StringLength(140)] string Area,
    [Range(typeof(decimal), "0", "99999999.99")] decimal? PriceFrom,
    [StringLength(500)] string? Website,
    [StringLength(500)] string? Reservation,
    [StringLength(1000)] string? Notes,
    [RegularExpression("local_favorites|things_to_do|cultural_spots|meeting_places")] string? TownSection,
    [Range(typeof(decimal), "0", "99999999.99")] decimal? MandatoryFeePerPerson = null, bool? ConfirmFreeEntry = null,
    TimeOnly? OpensAt = null, TimeOnly? ClosesAt = null, int[]? ClosedOn = null);
