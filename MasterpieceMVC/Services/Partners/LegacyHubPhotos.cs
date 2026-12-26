using System.Security.Cryptography;
using MasterpieceMVC.Data;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Partners;

internal sealed record HubPhotoOwner(int PartnerId, bool Visible);
internal sealed record LegacyPhotoCopy(string FileName, int? PartnerId, string Status);

internal static class LegacyHubPhotos
{
    internal static string? ContentType(string file)
    {
        var extension = Path.GetExtension(file);
        if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "N", out var key) ||
            file != key.ToString("N") + extension) return null;
        return extension switch { ".jpg" => "image/jpeg", ".png" => "image/png", ".webp" => "image/webp", _ => null };
    }

    internal static async Task<HubPhotoOwner?> OwnerAsync(GatherDbContext db, string file, CancellationToken token)
    {
        var url = HubService.PhotoPrefix + file;
        var gallery = await db.GalleryPhotos.AsNoTracking().Where(p => p.Url == url)
            .Select(p => new { PartnerId = p.PartnerId ?? (int?)p.EventPackage!.PartnerId ?? (int?)p.PartnerEvent!.PartnerId,
                Visible = p.EventPackage == null || !p.EventPackage.IsHidden }).ToListAsync(token);
        var menu = await db.MenuItems.AsNoTracking().Where(p => p.PhotoUrl == url)
            .Select(p => new { p.PartnerId, Visible = p.Listing.Moderation == "visible" }).ToListAsync(token);
        var items = await db.EventFeatures.AsNoTracking().Where(p => p.ImageUrl == url)
            .Select(p => new { p.PartnerId, Visible = !p.IsHidden }).ToListAsync(token);
        var owners = gallery.Select(photo => (photo.PartnerId, photo.Visible))
            .Concat(items.Select(photo => (PartnerId: (int?)photo.PartnerId, photo.Visible)))
            .Concat(menu.Select(photo => (PartnerId: (int?)photo.PartnerId, photo.Visible))).ToList();
        if (owners.Count == 0 || owners[0].PartnerId is not int id || owners.Any(photo => photo.PartnerId != id))
            return null;
        return new(id, owners.Any(photo => photo.Visible));
    }

    // Operate on verified isolated source/target directories supplied by the caller. No database updates.
    internal static async Task<IReadOnlyList<LegacyPhotoCopy>> PrepareAsync(GatherDbContext db,
        string source, string target, bool copy, CancellationToken token)
    {
        source = Path.GetFullPath(source);
        target = Path.GetFullPath(target);
        if (!Directory.Exists(source) || !Directory.Exists(target) || Path.GetRelativePath(source, target) == "." ||
            HasReparseDirectory(source) || HasReparseDirectory(target))
            throw new ArgumentException("Use separate existing source and protected target directories without links.");

        var result = new List<LegacyPhotoCopy>();
        foreach (var path in Directory.EnumerateFiles(source).Order(StringComparer.Ordinal))
        {
            token.ThrowIfCancellationRequested();
            var name = Path.GetFileName(path);
            if (ContentType(name) is null || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            {
                result.Add(new(name, null, "unsupported"));
                continue;
            }
            var owner = await OwnerAsync(db, name, token);
            if (owner is null || !await db.Partners.AnyAsync(p => p.Id == owner.PartnerId, token))
            {
                result.Add(new(name, null, "unverifiedOwner"));
                continue;
            }

            var destination = Path.Combine(target, name);
            var status = "ready";
            if (File.Exists(destination))
                status = (File.GetAttributes(destination) & FileAttributes.ReparsePoint) == 0 &&
                         await SameContentsAsync(path, destination, token)
                    ? "alreadyCopied" : "conflict";
            else if (copy)
            {
                File.Copy(path, destination, overwrite: false);
                status = await SameContentsAsync(path, destination, token)
                    ? "copied" : "conflict";
            }
            result.Add(new(name, owner.PartnerId, status));
        }
        return result;
    }

    private static bool HasReparseDirectory(string path)
    {
        for (var folder = new DirectoryInfo(path); folder != null; folder = folder.Parent)
            if ((folder.Attributes & FileAttributes.ReparsePoint) != 0) return true;
        return false;
    }

    private static async Task<bool> SameContentsAsync(string source, string destination, CancellationToken token)
    {
        var original = await Digest(source, token);
        var copy = await Digest(destination, token);
        return original.SequenceEqual(copy);
    }

    private static async Task<byte[]> Digest(string path, CancellationToken token)
    {
        await using var stream = File.OpenRead(path);
        return await SHA256.HashDataAsync(stream, token);
    }
}
