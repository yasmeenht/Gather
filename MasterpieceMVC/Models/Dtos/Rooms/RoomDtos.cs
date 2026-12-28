using System.Text.Json;
using System.Text.Json.Serialization;

namespace MasterpieceMVC.Models.Dtos.Rooms;

/// <summary>Room data projected for the signed-in viewer.</summary>
public record RoomsPayloadDto(
    IReadOnlyDictionary<string, PersonDto> People,
    JsonElement Types,
    JsonElement Stages,
    IReadOnlyList<RoomListItem> Rooms,
    JsonElement Photos,
    string CurrentUserId);

/// <summary>Someone shown with an avatar. Id is "me", "u" + user id, or "e" + member id for an email invite.</summary>
public record PersonDto(string Id, string Name, int C, string? Avatar = null);

public record MemberDto(string Id, string Name, int C, bool Host, bool Joined, bool Prefs, bool Voted, bool Guest = false, string? Avatar = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? MembershipId = null);

/// <summary>The optional online call. Only "on" is sent when there is none.</summary>
public record MeetDto(
    bool On,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Date = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Time = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Link = null,
    // The meeting dialog fills its date and time inputs from these (Amman time).
    [property: JsonPropertyName("dateISO"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? DateIso = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Time24 = null,
    bool Managed = false, bool CanScheduleJitsi = false, string? JitsiAvailability = null);

[JsonDerivedType(typeof(RoomDto))]
[JsonDerivedType(typeof(PendingRoomDto))]
public abstract record RoomListItem(string Id, string Name, string Type);

public sealed record InvitationMemberDto(
    string Id, string Name, int C, bool Host, bool Joined, string? Avatar);

public sealed record PendingRoomDto(
    string Id, string Name, string Type, DateOnly StartDate, DateOnly EndDate,
    string Window, string Area, bool GuestInvite, IReadOnlyList<InvitationMemberDto> Members)
    : RoomListItem(Id, Name, Type)
{
    public string MyStatus => "invited";
    public int MemberCount => Members.Count(m => m.Joined);

    // The Rooms and Dashboard validators need these keys. Neither reflects actual room progress.
    public string Stage => "setup";
    public IReadOnlyDictionary<string, string> Votes { get; } = new Dictionary<string, string>();
}

// A shared code alone never grants access to dates, location or identities.
public sealed record JoinLinkDto(string Id, string Name, string Type)
{
    public IReadOnlyList<InvitationMemberDto> Members => [];
}

public record RoomDto(
    string Id,
    string Name,
    string Type,
    string City,
    string? Region,
    string Area,
    string Note,
    string Cover,
    string Stage,
    DateOnly StartDate,
    DateOnly EndDate,
    string Created,
    string Window,
    string Date,
    string Time,
    IReadOnlyList<MemberDto> Members,
    IReadOnlyDictionary<string, string> Votes,
    string? Winner,
    MeetDto Meet,
    // Only for the room's manager.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? JoinCode,
    // "Suspended" when an admin suspended the room.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? AdminStatus,
    // The room's RowVersion as loaded; edit and meeting send it back so a stale tab gets 409.
    string Version,
    // { "group": { budget, selections } } once someone has submitted: the combine page's summary chips.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyDictionary<string, GroupPreferenceDto>? Preferences = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? DecidedBy = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateOnly? PlannedDate = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] EventPlanDto? EventPlan = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? MyRsvp = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] EventRsvpCountsDto? RsvpCounts = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTime? CompletedAt = null,
    bool RecommendationsNeedRefresh = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] RoomVotingDto? Voting = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? VoteOutcome = null) : RoomListItem(Id, Name, Type);

public record RoomVotingDto(int Round, string Status, bool Complete, bool Revote,
    int Total, int Voted, bool HasVoted, string NextAction);

/// <summary>The confirmed event. Guests get ForGuest().</summary>
public record EventPlanDto(string Organizer, int PartnerId, DateOnly Date, TimeOnly? Time, decimal? Total, IReadOnlyList<EventPlanLineDto> Lines, int? RequestId, bool Cancelled)
{
    /// <summary>A guest reads only when, where and who invites them. What was ordered, from whom and for how much stays with the customer.</summary>
    public EventPlanDto ForGuest() => this with { Organizer = "", PartnerId = 0, Total = null, RequestId = null, Lines = [] };
}
public record EventPlanLineDto(string Label, short Quantity, string? Note, decimal? Total);
public record EventRsvpCountsDto(int Going, int NotGoing, int Awaiting);


/// <summary>What a member-only page needs to know about one room and the current user's place in it.</summary>
public record RoomAccessDto(int Id, string Name, string Stage, bool IsManager, string MyStatus, bool IsGuest = false);
