namespace MasterpieceMVC.Models.Entities;

/// <summary>The five-step form a business or guide sends. Edited and resent after a rejection.</summary>
public class PartnerApplication
{
    public int Id { get; set; }
    /// <summary>Null until the applicant has an account</summary>
    public int? UserId { get; set; }
    /// <summary>One of: restaurant, activity, guide, events.</summary>
    public string PartnerType { get; set; } = "";
    /// <summary>One of: pending, approved, rejected.</summary>
    public string Status { get; set; } = "pending";
    public string OwnerName { get; set; } = "";
    /// <summary>For a guide, the guide’s own name</summary>
    public string BusinessName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Whatsapp { get; set; }
    public int CityId { get; set; }
    public string? Area { get; set; }
    public string? StreetAddress { get; set; }
    public string? MapUrl { get; set; }
    /// <summary>Restaurants. One of: low, medium, high.</summary>
    public string? PriceRange { get; set; }
    /// <summary>Activities. One of: up_to_6, 7_to_15, 16_plus.</summary>
    public string? GroupSize { get; set; }
    /// <summary>JSON of the multiple-choice answers; copied to partner_tags on approval</summary>
    public string Answers { get; set; } = "";
    public DateTime ConsentedAt { get; set; }
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
    /// <summary>What the applicant sees</summary>
    public string? DecisionReason { get; set; }
    public int? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }

    public ApplicationUser? User { get; set; }
    public City City { get; set; } = null!;
    public ApplicationUser? ReviewedByUser { get; set; }

    public ICollection<ApplicationProof> ApplicationProofs { get; set; } = [];
    public Partner? Partner { get; set; }
}
