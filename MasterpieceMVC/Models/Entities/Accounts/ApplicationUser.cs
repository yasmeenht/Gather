using Microsoft.AspNetCore.Identity;

namespace MasterpieceMVC.Models.Entities;

/// <summary>Everyone who signs in: members, partner owners and administrators.</summary>
public class ApplicationUser : IdentityUser<int>
{
    public string FullName { get; set; } = "";
    /// <summary>Chosen later, on the profile page</summary>
    public string? Handle { get; set; }
    /// <summary>One of: active, inactive, suspended.</summary>
    public string Status { get; set; } = "active";
    public string? StatusReason { get; set; }
    public DateTime? StatusChangedAt { get; set; }
    public int? CityId { get; set; }
    public string? Bio { get; set; }
    public string? AvatarUrl { get; set; }
    /// <summary>JSON list, up to ten</summary>
    public string? Interests { get; set; }
    public bool PushEnabled { get; set; } = true;
    /// <summary>Email me when it is my turn</summary>
    public bool EmailMyTurn { get; set; } = true;
    /// <summary>Show me in friends’ invite suggestions</summary>
    public bool ShowInSuggestions { get; set; }
    public bool WeeklyDigestOptIn { get; set; }
    public DateOnly? LastDigestWeek { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public City? City { get; set; }
}
