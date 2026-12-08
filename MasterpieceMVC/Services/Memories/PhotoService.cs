using System.Globalization;

namespace MasterpieceMVC.Services.Memories;

public sealed record StoredPhoto(string Key, string Path, string ContentType);
public sealed record PhotoUpload(StoredPhoto? Photo, string? Error);

public class PhotoService(IWebHostEnvironment environment, ILogger<PhotoService> logger)
{
    public const int MaxBytes = 5 * 1024 * 1024;
    private const string TooLarge = "Photos can be up to 5 MB.";
    private const string Unsupported = "Photos can be JPG, PNG or WebP.";
    private string Root => Path.Combine(environment.ContentRootPath, "App_Data", "photos");

    public Task<PhotoUpload> StoreAsync(IFormFile? file, int? albumId, CancellationToken ct) =>
        StoreFileAsync(file, albumId?.ToString(CultureInfo.InvariantCulture) ?? "posts", ct);

    public Task<PhotoUpload> StoreAvatarAsync(IFormFile? file, int userId, long version, CancellationToken ct) =>
        StoreFileAsync(file, $"avatars/{userId}/{version}", ct);

    private async Task<PhotoUpload> StoreFileAsync(IFormFile? file, string folder, CancellationToken ct)
    {
        if (file is null || file.Length <= 0) return new(null, Unsupported);
        if (file.Length > MaxBytes) return new(null, TooLarge);

        await using var input = file.OpenReadStream();
        var header = new byte[12];
        var read = await input.ReadAtLeastAsync(header, header.Length, false, ct);
        var extension = Detect(header.AsSpan(0, read));
        if (extension is null) return new(null, Unsupported);

        var name = Guid.NewGuid().ToString("N") + extension;
        var path = Path.Combine(Root, folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try
        {
            await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                bufferSize: 81920, useAsync: true);
            await output.WriteAsync(header.AsMemory(0, read), ct);
            var remaining = MaxBytes - read;
            var buffer = new byte[81920];
            while ((read = await input.ReadAsync(buffer.AsMemory(), ct)) != 0)
            {
                if (read > remaining) break;
                await output.WriteAsync(buffer.AsMemory(0, read), ct);
                remaining -= read;
            }
            if (read == 0) return new(new(folder + "/" + name, path, ContentType(extension)!), null);
        }
        catch
        {
            DeleteFile(path);
            throw;
        }
        DeleteFile(path);
        return new(null, TooLarge);
    }

    public StoredPhoto? Resolve(string key)
    {
        var segments = key.Split('/');
        if (segments.Length != 2 || (segments[0] != "posts" && !PositiveInt(segments[0]))) return null;
        return Find(segments[0], segments[1]);
    }

    public StoredPhoto? ResolveAvatar(int userId, string? url)
    {
        var prefix = $"/media/avatars/{userId}?v=";
        if (url is null || !url.StartsWith(prefix, StringComparison.Ordinal) ||
            !long.TryParse(url.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var version) || version <= 0)
            return null;

        var folder = $"avatars/{userId}/{version}";
        var directory = Path.Combine(Root, folder);
        if (!Directory.Exists(directory)) return null;
        foreach (var path in Directory.EnumerateFiles(directory))
            if (Find(folder, Path.GetFileName(path)) is { } photo) return photo;
        return null;
    }

    public void Delete(StoredPhoto? photo)
    {
        if (photo is not null) DeleteFile(photo.Path);
    }

    private StoredPhoto? Find(string folder, string name)
    {
        var extension = Path.GetExtension(name);
        var type = ContentType(extension);
        if (type is null || !Guid.TryParseExact(Path.GetFileNameWithoutExtension(name), "N", out _)) return null;
        var path = Path.Combine(Root, folder, name);
        return File.Exists(path) ? new(folder + "/" + name, path, type) : null;
    }

    private void DeleteFile(string path)
    {
        try { File.Delete(path); }
        catch (IOException ex) { logger.LogWarning(ex, "Could not remove uploaded photo {Name}", Path.GetFileName(path)); }
        catch (UnauthorizedAccessException ex) { logger.LogWarning(ex, "Could not remove uploaded photo {Name}", Path.GetFileName(path)); }
    }

    private static bool PositiveInt(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0;

    private static string? Detect(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF })) return ".jpg";
        if (bytes.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return ".png";
        if (bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8)) return ".webp";
        return null;
    }

    private static string? ContentType(string extension) => extension switch
    {
        ".jpg" => "image/jpeg",
        ".png" => "image/png",
        ".webp" => "image/webp",
        _ => null
    };
}
