using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.Dtos.Rooms;

// Small inputs, one per room action. The current user never comes from these.

public record EditRoomRequest(
    [Required(ErrorMessage = "Give your Gather a name.")]
    [StringLength(100, ErrorMessage = "The name can be at most 100 characters.")]
    string Name,
    [StringLength(1000, ErrorMessage = "The note can be at most 1000 characters.")]
    string? Note,
    [Required(ErrorMessage = "Start date is missing.")] DateOnly? StartDate,
    [Required(ErrorMessage = "End date is missing.")] DateOnly? EndDate,
    string? Version = null);

/// <summary>At is the meeting's date and time in Amman, for example 2026-12-20T20:30.</summary>
public record MeetingRequest(
    [Required(ErrorMessage = "Choose a date and time.")] DateTime? At,
    [Required(ErrorMessage = "Enter a valid HTTPS link for your meeting.")]
    [StringLength(500, ErrorMessage = "That link is too long.")]
    string Link,
    string? Version = null);

public record JitsiMeetingRequest([Required] DateTime? At, string? Version = null);

public record EventRsvpRequest([RegularExpression("^(going|not_going)$")] string Response);

/// <summary>Date and time are required for plans without a session. RecommendationId breaks an equal-score revote tie.</summary>
public record LockPlanRequest(int? RecommendationId, DateOnly? Date, TimeOnly? Time);

/// <summary>A joined member, first name only.</summary>
public record PreviewMemberDto(string Name, int C, bool Host);
