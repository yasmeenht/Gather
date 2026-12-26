namespace MasterpieceMVC.Models.Entities;

/// <summary>
/// The private workspace of one customer and one organiser for one event. It belongs to their request.
/// They take turns: only the side whose turn it is changes the basket.
/// </summary>
public class EventStudio
{
    public const string Customer = "customer", Organiser = "organiser";

    public int RequestId { get; set; }
    /// <summary>Whose turn it is: customer or organiser.</summary>
    public string Turn { get; set; } = Organiser;
    public DateTime TurnSince { get; set; } = DateTime.UtcNow;
    /// <summary>The unsent basket of the side whose turn it is, as JSON. The other side never sees it, only that work has started.</summary>
    public string? Draft { get; set; }
    public DateTime? DraftAt { get; set; }
    public DateTime OpenedAt { get; set; } = DateTime.UtcNow;
    /// <summary>Goes up with every change that both sides may see. An open page compares it to know that it is old.</summary>
    public int Stamp { get; set; } = 1;

    public PartnerRequest Request { get; set; } = null!;

    public static string Other(string side) => side == Customer ? Organiser : Customer;

    public void GiveTurn(string side, DateTime now)
    {
        (Turn, TurnSince, Draft, DraftAt) = (side, now, null, null);
        Stamp++;
    }
}

/// <summary>One sent version of the basket. Its lines are the offer_items with the same request and version. A sent version never changes.</summary>
public class EventProposal
{
    public int Id { get; set; }
    public int RequestId { get; set; }
    public int Version { get; set; }
    /// <summary>Who sent it: customer or organiser.</summary>
    public string Side { get; set; } = EventStudio.Organiser;
    public int AuthorId { get; set; }
    public decimal Total { get; set; }
    public string? Note { get; set; }
    /// <summary>The organiser's cancellation policy when the version was sent.</summary>
    public string? CancellationPolicy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    /// <summary>Sending is agreeing, so the sender's side is filled in at once. A new version starts again without the other side.</summary>
    public DateTime? OrganiserApprovedAt { get; set; }
    public DateTime? CustomerApprovedAt { get; set; }
    /// <summary>The prices hold until then. Set when the organiser agrees.</summary>
    public DateTime? ValidUntil { get; set; }
    /// <summary>The amount above the budget that the customer agreed to when confirming.</summary>
    public decimal? ExtraAccepted { get; set; }

    public PartnerRequest Request { get; set; } = null!;
    public ApplicationUser Author { get; set; } = null!;
}
