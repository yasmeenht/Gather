using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.Dtos.Rooms;

// Small request bodies, one per room action. The current user never comes from these.

public record JoinRoomRequest([Required] string Code);

public record InviteEmailRequest(
    [Required(ErrorMessage = "Enter an email address.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(254, ErrorMessage = "That email address is too long.")]
    string Email);

public record InviteUserRequest([Range(1, int.MaxValue)] int UserId);

public record EditRoomRequest(
    [Required(ErrorMessage = "Give your Gather a name.")]
    [StringLength(100, ErrorMessage = "The name can be at most 100 characters.")]
    string Name,
    [StringLength(240, ErrorMessage = "The note can be at most 240 characters.")]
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

/// <summary>Version is the room's version from /api/rooms; when sent, a newer room answers 409.</summary>
public record RoomVersionRequest(string? Version = null);

/// <summary>Date and time are required for plans without a session. RecommendationId breaks an equal-score revote tie.</summary>
public record EventRsvpRequest([System.ComponentModel.DataAnnotations.RegularExpression("^(going|not_going)$")] string Response);

public record LockPlanRequest(int? RecommendationId, DateOnly? Date, TimeOnly? Time);

/// <summary>GET /api/rooms/invitation?code=: what someone with the join link may see before joining. No emails, no user ids.</summary>
public record InvitationPreviewDto(
    string Id,
    string Name,
    string Type,
    DateOnly StartDate,
    DateOnly EndDate,
    string Window,
    string Area,
    string ManagerName,
    int MemberCount,
    IReadOnlyList<PreviewMemberDto> Members,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? AdminStatus,
    bool GuestInvite = false);

/// <summary>A joined member, first name only.</summary>
public record PreviewMemberDto(string Name, int C, bool Host);
