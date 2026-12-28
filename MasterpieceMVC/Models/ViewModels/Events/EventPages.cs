using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Events;

namespace MasterpieceMVC.Models.ViewModels.Events;

public sealed record EventOrganiserChoice(int Id, string Name, string? Tagline, string City, string? Photo, IReadOnlyList<EventCategory> Categories, int Items, decimal? Minimum);

/// <summary>One organiser the customer asked, with what they agreed so far.</summary>
public sealed record EventStudioCard(int RequestId, int PartnerId, string Organiser, string? Tagline, string Status, string? Turn, bool Started, int? Version, decimal? Total,
    bool Agreed, DateTime? ValidUntil, IReadOnlyList<OfferItem> Lines, string? Reason)
{
    public bool IsOpen => Turn is not null && Status == RequestStatus.InProgress;
    public bool Accepted => Turn is null && Status == RequestStatus.InProgress;
    public bool MyTurn => IsOpen && Turn == EventStudio.Customer;
    public bool Ready => MyTurn && Agreed && (ValidUntil is null || ValidUntil > DateTime.UtcNow);
}

/// <summary>The customer's page of one event: choose organisers, open studios, compare them.</summary>
public sealed class EventOverviewViewModel
{
    public int RoomId { get; init; }
    public string RoomName { get; init; } = "";
    public string Occasion { get; init; } = "";
    public string? City { get; init; }
    public string? Area { get; init; }
    public string? Note { get; init; }
    public DateOnly Date { get; init; }
    public TimeOnly? Time { get; init; }
    public decimal Budget { get; init; }
    public int Guests { get; init; }
    public bool Confirmed { get; init; }
    /// <summary>The event was confirmed once, and then one side cancelled it.</summary>
    public bool Cancelled => Confirmed && Studios.Count > 0 && Studios.All(row => row.Status != RequestStatus.Confirmed) && Studios.Any(row => row.Status is RequestStatus.Cancelled or RequestStatus.Withdrawn);
    public bool CanPlan { get; init; }
    public int MaxOpen { get; init; }
    public IReadOnlyList<EventOrganiserChoice> Organisers { get; init; } = [];
    public IReadOnlyList<EventStudioCard> Studios { get; init; } = [];

    public IEnumerable<EventStudioCard> Open => Studios.Where(row => row.IsOpen || row.Status == RequestStatus.Confirmed);
    public IEnumerable<EventStudioCard> Accepted => Studios.Where(row => row.Accepted);
    public IEnumerable<EventStudioCard> Waiting => Studios.Where(row => row.Status == RequestStatus.New);
    public IEnumerable<EventStudioCard> Ended => Studios.Where(row => !RequestStatus.IsLive(row.Status));
    public bool CanOpenMore => Studios.Count(row => row.IsOpen) < MaxOpen;
    /// <summary>Versions with a price, next to each other once there are two.</summary>
    public IReadOnlyList<EventStudioCard> Compared => Studios.Where(row => row.IsOpen && row.Total is not null).OrderBy(row => row.Total).ToList();
}

/// <summary>A card of the catalogue.</summary>
public sealed record StudioItem(string Kind, int Id, string Name, string? Text, EventCategory Category, string? Photo, decimal Price, string Unit, int? Free, bool Fixed)
{
    public string Key => Kind + "-" + Id;
    public int Limit => EventCatalog.Limit(Unit);
}

/// <summary>One thing on the table. Change says what is different from the version before.</summary>
public sealed record StudioLine(StudioItem Item, int Quantity, string? Note, decimal Total, BasketDifference? Change);

public sealed record StudioVersion(int Version, string Side, decimal Total, DateTime SentAt, string? Note, bool OrganiserAgreed, bool CustomerAgreed, decimal? Extra,
    IReadOnlyList<BasketDifference> Changes, IReadOnlyList<OfferItem> Lines);

public sealed record StudioMessage(bool Mine, string Text, DateTime At);

public enum StudioPhase { Building, Agreed, Confirmed, Ended }

/// <summary>The studio as one of the two sides sees it.</summary>
public sealed class StudioViewModel
{
    public int RequestId { get; init; }
    public int RoomId { get; init; }
    public string Side { get; init; } = "";
    public string RoomName { get; init; } = "";
    public string Occasion { get; init; } = "";
    public string Organiser { get; init; } = "";
    public string Customer { get; init; } = "";
    public string? City { get; init; }
    public string? Area { get; init; }
    public string? Wishes { get; init; }
    public DateOnly Date { get; init; }
    public TimeOnly? Time { get; init; }
    public decimal Budget { get; init; }
    public int Guests { get; init; }

    public StudioPhase Phase { get; init; }
    public string Status { get; init; } = "";
    public string? EndReason { get; init; }
    /// <summary>Why nothing can change now, for example a passed day. Null while the two are planning.</summary>
    public string? Closed { get; init; }
    public string Turn { get; init; } = "";
    public bool OtherStarted { get; init; }
    public bool CanTakeBack { get; init; }
    /// <summary>An event that was confirmed and then given up is cancelled, whoever ended it.</summary>
    public bool WasConfirmed { get; init; }
    public string EndLabel => RequestStatus.Label(WasConfirmed ? RequestStatus.Cancelled : Status);
    public DateTime TurnSince { get; init; }
    public int Version { get; init; }
    public int Stamp { get; init; }
    public DateTime? DraftAt { get; init; }

    public IReadOnlyList<StudioItem> Catalogue { get; init; } = [];
    public IReadOnlyList<StudioLine> Lines { get; init; } = [];
    public IReadOnlyList<BasketDifference> Removed { get; init; } = [];
    public IReadOnlyList<string> Problems { get; init; } = [];
    public decimal Total { get; init; }
    public decimal? Minimum { get; init; }
    public DateTime? ValidUntil { get; init; }
    public string? Policy { get; init; }
    public string? LastNote { get; init; }
    public string? LastSide { get; init; }
    public decimal? Extra { get; init; }
    public IReadOnlyList<StudioVersion> Versions { get; init; } = [];
    public IReadOnlyList<StudioMessage> Messages { get; init; } = [];

    public bool IsCustomer => Side == EventStudio.Customer;
    public bool MyTurn => Closed is null && Turn == Side;
    public string OtherName => IsCustomer ? Organiser : Customer;
    public bool Expired => ValidUntil <= DateTime.UtcNow;
    public bool CanConfirm => MyTurn && IsCustomer && Phase == StudioPhase.Agreed && !Expired;
    public bool CanApprove => MyTurn && !IsCustomer && LastSide == EventStudio.Customer;
    public bool CanEnd => Status == RequestStatus.Confirmed ? Date >= Services.Partners.PartnerVisibility.AmmanToday() : RequestStatus.IsPending(Status);
    public decimal Over => Math.Max(0, Total - Budget);
}
