namespace MasterpieceMVC.Models.Entities;

/// <summary>The conversation between the group and the partner about one request.</summary>
public class RequestMessage
{
    public int Id { get; set; }
    public int RequestId { get; set; }
    public int SenderId { get; set; }
    /// <summary>One of: group, partner.</summary>
    public string Side { get; set; } = "";
    public string Body { get; set; } = "";
    public int? OfferVersion { get; set; }
    public DateTime? ReadAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public PartnerRequest Request { get; set; } = null!;
    public ApplicationUser Sender { get; set; } = null!;
}
