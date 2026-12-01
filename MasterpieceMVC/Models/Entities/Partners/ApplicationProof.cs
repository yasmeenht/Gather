namespace MasterpieceMVC.Models.Entities;

/// <summary>Verification documents, or a typed answer such as a portfolio link.</summary>
public class ApplicationProof
{
    public int Id { get; set; }
    public int ApplicationId { get; set; }
    /// <summary>One of: registration, permit, license, insurance, authority, portfolio.</summary>
    public string Kind { get; set; } = "";
    public string? TextValue { get; set; }
    public string? FileName { get; set; }
    /// <summary>Private storage, never a public URL</summary>
    public string? FilePath { get; set; }
    public int? SizeBytes { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    public PartnerApplication Application { get; set; } = null!;
}
