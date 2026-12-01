namespace MasterpieceMVC.Models.Entities;

/// <summary>Facts people can filter by: cuisine, setting, languages, occasions and more.</summary>
public class PartnerTag
{
    public int PartnerId { get; set; }
    public int TagId { get; set; }

    public Partner Partner { get; set; } = null!;
    public Tag Tag { get; set; } = null!;
}
