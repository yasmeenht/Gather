using MasterpieceMVC.Services.Partners;

namespace MasterpieceMVC.Models.Dtos.Requests;

public sealed record EventOfferLineDto(int Id, string Kind, int SourceId, string Label,
    decimal UnitPrice, string Unit, short Quantity, string? Note, decimal LineTotal);
public sealed record EventOfferDto(int RequestId, string PartnerName, int Version, decimal Total, DateOnly Date,
    IReadOnlyList<EventOfferLineDto> Lines, IReadOnlyList<EventPhotoDto> Photos, IReadOnlyList<EventFeatureDto> Features)
{
    public bool CanAccept { get; init; }
    public bool CanRequestChanges { get; init; }
}
public sealed record EventOffersDto(string Occasion, DateOnly Date, decimal Budget, short Guests, int Sent,
    bool CanSend, bool CanRequestChanges, IReadOnlyList<EventOfferDto> Offers);
public sealed record EventQuoteDto(decimal Total, string? Includes, int? Version, IReadOnlyList<EventOfferLineDto> Lines);
