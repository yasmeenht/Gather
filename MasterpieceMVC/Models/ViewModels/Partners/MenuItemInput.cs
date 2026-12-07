using System.ComponentModel.DataAnnotations;

namespace MasterpieceMVC.Models.ViewModels.Partners;

public sealed record MenuItemInput(
    [Range(1, int.MaxValue)] int CategoryId,
    [Required, StringLength(80)] string Name,
    [StringLength(300)] string? Description,
    [Range(0.25, 500)] decimal Price,
    [StringLength(400)] string? PhotoUrl,
    bool IsPopular,
    bool IsSoldOut);