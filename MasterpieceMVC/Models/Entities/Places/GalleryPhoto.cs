namespace MasterpieceMVC.Models.Entities;

/// <summary>Gallery pictures of a place or a partner: an uploaded photo or a drawn Gather scene.</summary>
public class GalleryPhoto
{
    public int Id { get; set; }
    public int? PlaceId { get; set; }
    public int? PartnerId { get; set; }
    public int? PartnerEventId { get; set; }
    public int? EventPackageId { get; set; }
    public string? Url { get; set; }
    public string? Scene { get; set; }
    public string? Palette { get; set; }
    public string? Caption { get; set; }
    public bool IsCover { get; set; }
    public short SortOrder { get; set; }

    public Place? Place { get; set; }
    public Partner? Partner { get; set; }
    public PartnerEvent? PartnerEvent { get; set; }
    public EventPackage? EventPackage { get; set; }
}
