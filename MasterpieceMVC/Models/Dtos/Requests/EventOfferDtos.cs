namespace MasterpieceMVC.Models.Dtos.Requests;

/// <summary>The latest version of an event studio, as the request page names it.</summary>
public sealed record EventQuoteDto(decimal Total, string? Includes);
