namespace MasterpieceMVC.Services.Partners;

public sealed record ProofFileType(string Extension, string ContentType);

public static class PartnerProofFile
{
    public const int MaxBytes = 1024 * 1024;

    public static async Task<ProofFileType?> InspectAsync(IFormFile file, CancellationToken token)
    {
        if (file.Length is < 1 or > MaxBytes) return null;
        using var stream = file.OpenReadStream();
        var header = new byte[8];
        var length = await stream.ReadAtLeastAsync(header, header.Length, false, token);
        var prefix = header.AsSpan(0, length);
        if (prefix.StartsWith("%PDF"u8)) return new(".pdf", "application/pdf");
        if (prefix.StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a }))
            return new(".png", "image/png");
        return prefix.StartsWith(new byte[] { 0xff, 0xd8, 0xff }) ? new(".jpg", "image/jpeg") : null;
    }

    public static string? ContentType(string extension) => extension switch
    {
        ".pdf" => "application/pdf",
        ".png" => "image/png",
        ".jpg" => "image/jpeg",
        _ => null
    };
}
