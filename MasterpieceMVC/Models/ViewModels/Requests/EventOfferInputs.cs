using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.ViewModels.Requests;

public sealed record EventOfferInput([Required, MinLength(1), MaxLength(100)] EventOfferLineInput[] Lines);
public sealed record EventOfferLineInput(
    [RegularExpression("^(package|feature)$")] string Kind,
    [Range(1, int.MaxValue)] int SourceId,
    [Range(1, short.MaxValue)] short Quantity,
    [StringLength(200)] string? Note);
public sealed record EventOfferChangeInput([Range(1, int.MaxValue)] int? AddFeatureId,
    [Range(1, int.MaxValue)] int? RemoveItemId);
