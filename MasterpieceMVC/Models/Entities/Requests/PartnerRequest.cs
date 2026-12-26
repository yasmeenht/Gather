namespace MasterpieceMVC.Models.Entities;

/// <summary>A room’s reservation request or event brief sent to one partner, with the price they offered.</summary>
public class PartnerRequest
{
    public int Id { get; set; }
    public int RoomId { get; set; }
    public int PartnerId { get; set; }
    public int RequestedBy { get; set; }
    /// <summary>A brief becomes a reservation once the group picks its offer. One of: reservation, brief.</summary>
    public string Intent { get; set; } = "reservation";
    /// <summary>One of the values in RequestStatus. Change it with MoveTo, which also writes the history.</summary>
    public string Status { get; set; } = RequestStatus.New;
    public DateOnly RequestedDate { get; set; }
    public TimeOnly? RequestedTime { get; set; }
    public short GroupSize { get; set; }
    public decimal TotalBudget { get; set; }
    public int? SessionId { get; set; }
    public int? GuidePlaceId { get; set; }
    /// <summary>The guided tour, and its fixed date when it has one</summary>
    public int? TourId { get; set; }
    public int? DepartureId { get; set; }
    /// <summary>Preferred guide language, a tag</summary>
    public int? LanguageId { get; set; }
    public string? Note { get; set; }
    /// <summary>Restaurant: how long the group stays, as it was when the request was sent</summary>
    public short? VisitMinutes { get; set; }
    /// <summary>Restaurant: the average price per person when the request was sent, with the discount</summary>
    public decimal? UnitPrice { get; set; }
    /// <summary>The offer this group was promised. It stays, even when the restaurant ends the offer later.</summary>
    public string? DiscountTitle { get; set; }
    public byte? DiscountPercent { get; set; }
    /// <summary>Event offer: total price</summary>
    public decimal? OfferTotal { get; set; }
    public string? OfferIncludes { get; set; }
    public DateOnly? OfferDate { get; set; }
    public DateTime? OfferedAt { get; set; }
    public int? OfferVersion { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Room Room { get; set; } = null!;
    public Partner Partner { get; set; } = null!;
    public ApplicationUser RequestedByUser { get; set; } = null!;
    public ActivitySession? Session { get; set; }
    public TourPackage? Tour { get; set; }
    public TourDeparture? Departure { get; set; }
    public GuidePlace? GuidePlace { get; set; }
    public Tag? Language { get; set; }

    public ICollection<Notification> Notifications { get; set; } = [];
    public ICollection<Recommendation> Recommendations { get; set; } = [];
    public ICollection<OfferItem> OfferItems { get; set; } = [];
    public ICollection<RequestMessage> RequestMessages { get; set; } = [];
    public ICollection<RequestEvent> Events { get; set; } = [];
    public SessionBooking? SessionBooking { get; set; }
    /// <summary>Events only: the workspace, once the customer opened it, and every version sent in it.</summary>
    public EventStudio? Studio { get; set; }
    public ICollection<EventProposal> Proposals { get; set; } = [];

    /// <summary>Starts the history of a new request.</summary>
    public PartnerRequest Created(int actorId)
    {
        Events.Add(new RequestEvent { Kind = "created", ToStatus = Status, ActorId = actorId, Side = "group", CreatedAt = CreatedAt });
        return this;
    }

    /// <summary>Changes the status and returns the history line, which is saved with the request.</summary>
    public RequestEvent MoveTo(string status, int? actorId, string side, DateTime now, string? reason = null, string kind = "status")
    {
        var line = new RequestEvent
        {
            Kind = kind, FromStatus = Status, ToStatus = status, ActorId = actorId, Side = side, Reason = reason, CreatedAt = now
        };
        Status = status;
        UpdatedAt = now;
        Events.Add(line);
        return line;
    }
}
