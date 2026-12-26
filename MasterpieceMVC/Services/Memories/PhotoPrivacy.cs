using System.Buffers.Binary;
using System.Text;

namespace MasterpieceMVC.Services.Memories;

/// <summary>
/// Takes the hidden notes out of a photo before it is stored: where it was taken (GPS), when, with which phone, comments and
/// embedded previews. The picture itself is copied byte for byte, so it loses no quality. Only the rotation and the colour profile stay,
/// because without them a photo would lie on its side or change its colours.
/// </summary>
public static class PhotoPrivacy
{
    private static readonly string[] PngKept =
        ["tRNS", "gAMA", "cHRM", "sRGB", "iCCP", "cICP", "sBIT", "bKGD", "pHYs", "acTL", "fcTL", "fdAT"];
    private static readonly string[] WebpKept = ["VP8 ", "VP8L", "VP8X", "ALPH", "ANIM", "ANMF", "ICCP"];

    /// <summary>The photo without hidden notes, or null when the file is not a readable photo of this kind.</summary>
    public static byte[]? Clean(ReadOnlySpan<byte> photo, string extension) => extension switch
    {
        ".jpg" => Jpeg(photo),
        ".png" => Png(photo),
        ".webp" => Webp(photo),
        _ => null
    };

    private static byte[]? Jpeg(ReadOnlySpan<byte> photo)
    {
        if (photo.Length < 4 || photo[0] != 0xFF || photo[1] != 0xD8) return null;
        using var clean = new MemoryStream(photo.Length);
        clean.Write(photo[..2]);
        var at = 2;
        var hasPicture = false;
        while (at + 1 < photo.Length)
        {
            if (photo[at] != 0xFF) return null;
            var marker = photo[at + 1];
            if (marker == 0xFF) { at++; continue; }
            // Everything behind the end of the picture (a second photo, a short film) is left out.
            if (marker == 0xD9) { clean.Write(photo.Slice(at, 2)); return hasPicture ? clean.ToArray() : null; }

            if (at + 4 > photo.Length) return null;
            var length = BinaryPrimitives.ReadUInt16BigEndian(photo[(at + 2)..]) + 2;
            if (length < 4 || at + length > photo.Length) return null;
            var part = photo.Slice(at, length);
            var content = part[4..];
            at += length;

            if (marker == 0xE1 && content.StartsWith("Exif\0\0"u8))
            {
                if (Rotation(content[6..]) is >= 2 and <= 8 and var rotation) clean.Write(RotationOnly(rotation));
            }
            else if (marker is 0xE0 or 0xEE || (marker == 0xE2 && content.StartsWith("ICC_PROFILE\0"u8)) || marker is not (>= 0xE0 and <= 0xEF or 0xFE))
                clean.Write(part);

            if (marker != 0xDA) continue;
            // The picture data runs until the next real marker. FF 00 and FF D0 to D7 belong to the data.
            hasPicture = true;
            var end = at;
            while (end + 1 < photo.Length && (photo[end] != 0xFF || photo[end + 1] is 0x00 or 0xFF or (>= 0xD0 and <= 0xD7))) end++;
            if (end + 1 >= photo.Length) end = photo.Length;
            clean.Write(photo[at..end]);
            at = end;
        }
        // A photo that was cut off while it was sent still shows its first part.
        return hasPicture ? clean.ToArray() : null;
    }

    private static int? Rotation(ReadOnlySpan<byte> tiff)
    {
        if (tiff.Length < 8) return null;
        var little = tiff[0] == 'I';
        int Short(ReadOnlySpan<byte> from) => little ? BinaryPrimitives.ReadUInt16LittleEndian(from) : BinaryPrimitives.ReadUInt16BigEndian(from);
        var start = little ? BinaryPrimitives.ReadUInt32LittleEndian(tiff[4..]) : BinaryPrimitives.ReadUInt32BigEndian(tiff[4..]);
        if (start > tiff.Length - 2) return null;
        var list = tiff[(int)start..];
        var count = Short(list);
        for (var index = 0; index < count && 2 + (index + 1) * 12 <= list.Length; index++)
        {
            var entry = list.Slice(2 + index * 12, 12);
            if (Short(entry) == 0x0112) return Short(entry[8..]);
        }
        return null;
    }

    private static byte[] RotationOnly(int rotation) =>
    [
        0xFF, 0xE1, 0x00, 0x22, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0,
        (byte)'M', (byte)'M', 0, 42, 0, 0, 0, 8, 0, 1,
        0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, (byte)rotation, 0, 0,
        0, 0, 0, 0
    ];

    private static byte[]? Png(ReadOnlySpan<byte> photo)
    {
        if (photo.Length < 8) return null;
        using var clean = new MemoryStream(photo.Length);
        clean.Write(photo[..8]);
        var at = 8;
        var hasPicture = false;
        while (at + 12 <= photo.Length)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(photo[at..]);
            if (length > photo.Length - at - 12) break;
            var part = photo.Slice(at, (int)length + 12);
            var name = Encoding.ASCII.GetString(part.Slice(4, 4));
            // A capital first letter means: the picture cannot be drawn without this part.
            if (char.IsAsciiLetterUpper(name[0]) || PngKept.Contains(name)) clean.Write(part);
            hasPicture |= name == "IDAT";
            if (name == "IEND") break;
            at += part.Length;
        }
        return hasPicture ? clean.ToArray() : null;
    }

    private static byte[]? Webp(ReadOnlySpan<byte> photo)
    {
        if (photo.Length < 12) return null;
        using var clean = new MemoryStream(photo.Length);
        clean.Write(photo[..12]);
        var at = 12;
        var hasPicture = false;
        while (at + 8 <= photo.Length)
        {
            var length = BinaryPrimitives.ReadUInt32LittleEndian(photo[(at + 4)..]);
            if (length > photo.Length - at - 8) break;
            var name = Encoding.ASCII.GetString(photo.Slice(at, 4));
            var part = photo.Slice(at, 8 + (int)length).ToArray();
            at += part.Length + part.Length % 2;
            if (!WebpKept.Contains(name)) continue;
            // The first byte says which parts the file has: no Exif (8) and no XMP (4) any more.
            if (name == "VP8X" && length > 0) part[8] &= 0b1111_0011;
            clean.Write(part);
            if (part.Length % 2 == 1) clean.WriteByte(0);
            hasPicture |= name is "VP8 " or "VP8L" or "ANMF";
        }
        if (!hasPicture) return null;
        var result = clean.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4), (uint)result.Length - 8);
        return result;
    }
}
