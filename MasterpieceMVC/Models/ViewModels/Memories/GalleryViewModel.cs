using MasterpieceMVC.Models.ViewModels.Shared;
using MasterpieceMVC.Services.Memories;

namespace MasterpieceMVC.Models.ViewModels.Memories;

/// <summary>The shared gallery of one finished Gather.</summary>
public class GalleryViewModel
{
    public GalleryAlbumRow Album { get; set; } = null!;
    public List<AvatarViewModel> People { get; set; } = [];
    public bool CanReport { get; set; }
    /// <summary>How many photos the last upload saved, so the upload dialog can remove them from its list.</summary>
    public int? JustAdded { get; set; }

    public GalleryStyle Style => Album.Cfg;

    /// <summary>The classes that switch the texture and the decorations on.</summary>
    public string PageClass
    {
        get
        {
            var css = "page flush gpage tx-" + Style.Tex;
            if (Style.Deco.Tape) css += " d-tape";
            if (Style.Deco.Pins) css += " d-pins";
            if (Style.Deco.Doodles) css += " d-doodles";
            if (Style.Deco.Extras) css += " d-extras";
            return css;
        }
    }

    public string PageColors => $"--gb:{Style.Bg};--gi:{GalleryChoices.TextOn(Style.Bg)};--ga:{Style.Acc}";

    /// <summary>Polaroids and collage bring their own frame.</summary>
    public string Frame => Style.Layout switch { "polaroid" => "pola", "collage" => "bare", _ => Style.Frame };
    public bool FrameSetByLayout => Style.Layout is "polaroid" or "collage";
}

/// <summary>One photo with its place in the album. Used by the wall, the Photo panel and the large view.</summary>
public class GalleryPhotoViewModel
{
    public GalleryViewModel Gallery { get; set; } = null!;
    public GalleryPhotoRow Photo { get; set; } = null!;
    public int Index { get; set; }

    /// <summary>Only the person who added a photo may change it, and only while the room is active.</summary>
    public bool CanEdit => Photo.Mine && !Gallery.Album.ReadOnly;

    /// <summary>Width divided by height.</summary>
    public string Ratio
    {
        get
        {
            var ratio = Photo.Ar ?? (Photo.Lay == "ls" ? 1.5m : Photo.Lay == "p" ? 0.8m : 1m);
            return Helpers.PageText.Number(ratio);
        }
    }
}

/// <summary>The "Tag people" dialog of one photo.</summary>
public class TagPeopleViewModel
{
    public int PhotoId { get; set; }
    public int RoomId { get; set; }
    public List<TagChoice> People { get; set; } = [];
    /// <summary>Tags this dialog does not offer, such as the uploader's own tag. They are kept.</summary>
    public List<int> OtherTags { get; set; } = [];
}

public record TagChoice(int UserId, string Name, bool Tagged);

/// <summary>The "Report photo" dialog.</summary>
public record ReportPhotoViewModel(int PhotoId, int RoomId);

/// <summary>The "Add to the scrapbook" dialog.</summary>
public record AddPhotosViewModel(int AlbumId, int RoomId, List<TagChoice> People);
