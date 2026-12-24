using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.ViewModels.Memories;

public sealed record AlbumUpload(IFormFile? File, [StringLength(60)] string? Caption, [StringLength(140)] string? Location);
public sealed record SharePhotoInput(int SourcePhotoId);

/// <summary>One photo of the "Add photos" dialog.</summary>
public class NewPhotoInput
{
    public IFormFile? File { get; set; }
    [StringLength(60)] public string? Caption { get; set; }
    /// <summary>User ids of the people in the photo.</summary>
    public int[] TagIds { get; set; } = [];
}

public sealed record PhotoTagsInput([Required] int[] UserIds);
public sealed record PhotoOrderInput([Required] int[] PhotoIds);
public sealed record PhotoReportInput([Required(ErrorMessage = "Choose a reason."), RegularExpression("no_permission|inappropriate|harassment|spam|other")] string Reason,
    [StringLength(300)] string? Context);
public sealed record AlbumPhotoInput([StringLength(60)] string? Caption, [StringLength(140)] string? Location,
    [Required, RegularExpression("none|warm|fade|bw|pop")] string Look,
    [Required, RegularExpression("s|m|l")] string Size, [Range(-14,14)] short Rotation);
public sealed record AlbumStyleInput(
    [Required, StringLength(100)] string Title, [StringLength(70)] string? StickyNote,
    [Required, RegularExpression("scrapbook|sunny|lilac|midnight|garden|cobalt")] string Theme,
    [Required, RegularExpression("scrap|collage|polaroid|wall")] string Layout,
    [Required, RegularExpression("#[0-9a-fA-F]{6}")] string Background,
    [Required, RegularExpression("#[0-9a-fA-F]{6}")] string Accent,
    [Required, RegularExpression("paper|dots|grid|lines|stars|none")] string Texture,
    [Required, RegularExpression("pola|print|bare")] string Frame,
    bool ShowTape, bool ShowPins, bool ShowDoodles, bool ShowExtras);
