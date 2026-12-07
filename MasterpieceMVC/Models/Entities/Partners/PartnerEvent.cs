namespace MasterpieceMVC.Models.Entities;

public class PartnerEvent
{
    public int Id { get; set; }
    public int PartnerId { get; set; }
    public string Title { get; set; } = "";
    public DateOnly HeldOn { get; set; }
    public string Description { get; set; } = "";

    public Partner Partner { get; set; } = null!;
    public ICollection<GalleryPhoto> GalleryPhotos { get; set; } = [];
}