namespace MasterpieceMVC.Models.Entities;

/// <summary>One line of a request's history. Rows are added and never changed, so the reports can rely on them.</summary>
public class RequestEvent
{
    public int Id { get; set; }
    public int RequestId { get; set; }
    /// <summary>One of: created, status, offer, opened, approved, taken_back, imported. The middle ones belong to an event studio; "imported" marks a request that is older than this table.</summary>
    public string Kind { get; set; } = "status";
    public string? FromStatus { get; set; }
    public string ToStatus { get; set; } = RequestStatus.New;
    /// <summary>Who did it. Null when the system did.</summary>
    public int? ActorId { get; set; }
    /// <summary>One of: group, partner, system.</summary>
    public string Side { get; set; } = "system";
    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public PartnerRequest Request { get; set; } = null!;
    public ApplicationUser? Actor { get; set; }
}
