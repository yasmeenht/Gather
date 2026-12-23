namespace MasterpieceMVC.Models.Dtos.Requests;

public sealed record RoomReservationDto(
    string PartnerId, string PartnerName, string Status, short Size, DateTime UpdatedAt, string? LatestReply,
    int Id, bool CanWithdraw, bool Withdrawn);

public sealed record HubInquiryDto(
    string Id, string From, string Room, short Size, string Date, string? Time, decimal? Budget,
    string BudgetScope, string? Note, string Status, string? UnitId, bool Held, DateTime UpdatedAt,
    IReadOnlyList<string> Replies, IReadOnlyList<string> Messages, HubInquiryPlanDto? Plan, EventQuoteDto? Quote);

public sealed record HubInquiryPlanDto(string Intent, string Occasion, string Place,
    string? Area, decimal? PerPersonBudget, short Size);
