namespace MasterpieceMVC.Models.Entities;

public class EventPackage
{
    public int Id { get; set; }
    public int PartnerId { get; set; }
    public string Title { get; set; } = "";
    public string Included { get; set; } = "";
    public decimal Price { get; set; }
    public short SortOrder { get; set; }
    public bool IsHidden { get; set; }

    public Partner Partner { get; set; } = null!;
    public ICollection<GalleryPhoto> GalleryPhotos { get; set; } = [];
}