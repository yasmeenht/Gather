namespace MasterpieceMVC.Models.Dtos.Requests;

public sealed record ConversationThreadDto(int Id, string Name, string Room, int RoomId,
    string Status, DateOnly Date, string? Time, short Size, decimal? Budget, string? Note,
    string Occasion, string Place, bool OfferReady);

public sealed record ConversationMessageDto(int Id, string Side, string Text, DateTime At, DateTime? ReadAt, int? OfferVersion,
    IReadOnlyList<EventOfferLineDto>? OfferLines = null);

public sealed record ConversationDto(string Side, IReadOnlyList<ConversationMessageDto> Messages);

public sealed record BellNotificationDto(int Id, string Title, string? Detail, string Kind,
    DateTime CreatedAt, DateTime? ReadAt, string? Href, string? ActorName, int ActorColor);
