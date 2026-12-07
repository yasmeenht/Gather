using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.ViewModels.Requests;

public sealed record ReservationInput(
    [Range(1, int.MaxValue)] int PartnerId,
    [Required] DateOnly? Date,
    [Required] TimeOnly? Time,
    [Range(1, short.MaxValue)] short GroupSize,
    [StringLength(2000)] string? Note,
    [Range(1, int.MaxValue)] int? SessionId,
    [Range(1, int.MaxValue)] int? GuidePlaceId,
    [Range(1, int.MaxValue)] int? LanguageId);
