using MasterpieceMVC.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Areas.Admin.Controllers;

/// <summary>Admin review previews, including photos a report has removed.</summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AdminPhotoMediaController(GatherDbContext db, IWebHostEnvironment environment) : AdminControllerBase
{
    private static readonly FileExtensionContentTypeProvider Types = new();

    [HttpGet("/media/photos/{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        var url = await db.Photos.AsNoTracking().Where(photo => photo.Id == id).Select(photo => photo.Url).SingleOrDefaultAsync(ct);
        if (url is null || (!url.StartsWith("/uploads/", StringComparison.Ordinal) && !url.StartsWith("/assets/img/", StringComparison.Ordinal))
            || url.Split('/').Any(segment => segment is "." or "..") || url.Contains('\\')
            || !Types.TryGetContentType(url, out var type) || type is not ("image/jpeg" or "image/png" or "image/webp" or "image/gif"))
            return NotFound();

        var file = environment.WebRootFileProvider.GetFileInfo(url[1..]);
        return file.Exists && !file.IsDirectory ? File(file.CreateReadStream(), type) : NotFound();
    }
}
