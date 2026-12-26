using System.Text;
using MasterpieceMVC.Services.Memories;

namespace MasterpieceMVC.Tests;

/// <summary>Photos made for this test. Each one says where it was taken, with which phone, and carries a hidden text.</summary>
public class PhotoPrivacyTests
{
    // A progressive JPG that lies on its side, with a second photo behind the first one.
    private const string Jpg = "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";
    private const string Png = "iVBORw0KGgoAAAANSUhEUgAAABgAAAAQCAIAAACDRijCAAAAE3RFWHRBdXRob3IAU2VjcmV0QXV0aG9yHJF3HwAAABVpVFh0UGxhY2UAAAAAAFNlY3JldFBsYWNl+u6pOAAAAKRlWElmTU0AKgAAAAgAAwEPAAIAAAAMAAAAMgESAAMAAAABAAYAAIglAAQAAAABAAAAPgAAAABTZWNyZXRQaG9uZQAABAABAAIAAAACTgAAAAACAAUAAAADAAAAdAADAAIAAAACRQAAAAAEAAUAAAADAAAAjAAAAAAAAAAfAAAAAQAAADkAAAABAAAAAAAAAAEAAAAjAAAAAQAAADcAAAABAAAAAAAAAAGcecEWAAAAZUlEQVR4nK3MOw6AIBRE0UHHH4oUGve/VCsNBpH3wOQUM801AOwfCA/A1OMVaioxCLU1+AyxGKNQV4Zvob4AE6FBi+nQqMLP0CSXDVkhSWiWEIaWLHnIpR2AU4XWyH5vbcgHtvCe1VkKsNRB4AAAAAAASUVORK5CYII=";
    private const string Webp = "UklGRh4BAABXRUJQVlA4WAoAAAAMAAAAFwAADwAAVlA4TDsAAAAvF8ADALkyRPQ/FuNf/+h/JA4jbSPVwft3fPDh4CgobhtJzS3vHn/5YgIS1wfB9ReQRmj8DYVZEwavCgBFWElGpAAAAE1NACoAAAAIAAMBDwACAAAADAAAADIBEgADAAAAAQAGAACIJQAEAAAAAQAAAD4AAAAAU2VjcmV0UGhvbmUAAAQAAQACAAAAAk4AAAAAAgAFAAAAAwAAAHQAAwACAAAAAkUAAAAABAAFAAAAAwAAAIwAAAAAAAAAHwAAAAEAAAA5AAAAAQAAAAAAAAABAAAAIwAAAAEAAAA3AAAAAQAAAAAAAAABWE1QIBAAAAA8eD5TZWNyZXRYbXA8L3g+";

    /// <summary>For tests that need any real photo.</summary>
    internal static byte[] SmallPhoto => Convert.FromBase64String(Jpg);

    [Theory]
    [InlineData(".jpg", Jpg)]
    [InlineData(".png", Png)]
    [InlineData(".webp", Webp)]
    public void HiddenNotesAreTakenOutAndAPhotoIsCleanedOnlyOnce(string extension, string photo)
    {
        var original = Convert.FromBase64String(photo);
        Assert.Contains("Secret", Encoding.Latin1.GetString(original));

        var clean = PhotoPrivacy.Clean(original, extension);

        Assert.NotNull(clean);
        Assert.True(clean.Length < original.Length);
        var text = Encoding.Latin1.GetString(clean);
        foreach (var secret in new[] { "Secret", "tEXt", "iTXt", "eXIf", "EXIF", "XMP " }) Assert.DoesNotContain(secret, text);
        Assert.Equal(clean, PhotoPrivacy.Clean(clean, extension));
    }

    [Fact]
    public void AJpgKeepsItsRotationAndItsPictureAndLosesTheSecondPhoto()
    {
        var clean = PhotoPrivacy.Clean(Convert.FromBase64String(Jpg), ".jpg")!;
        var text = Encoding.Latin1.GetString(clean);
        Assert.Equal(1, text.Split("Exif").Length - 1);
        Assert.Contains("\x01\x12\0\x03\0\0\0\x01\0\x06", text);
        Assert.Equal(1, text.Split("\u00FF\u00D8\u00FF").Length - 1);
        Assert.EndsWith("\u00FF\u00D9", text);
    }

    [Theory]
    [InlineData(".jpg", Jpg)]
    [InlineData(".png", Png)]
    [InlineData(".webp", Webp)]
    public void ABrokenFileNeverCausesAFault(string extension, string photo)
    {
        var original = Convert.FromBase64String(photo);
        for (var length = 0; length < original.Length; length++) _ = PhotoPrivacy.Clean(original.AsSpan(0, length), extension);
        for (var at = 0; at < original.Length; at++)
        {
            var broken = (byte[])original.Clone();
            broken[at] ^= 0xFF;
            _ = PhotoPrivacy.Clean(broken, extension);
        }
        Assert.Null(PhotoPrivacy.Clean(original.AsSpan(0, 12), extension));
    }
}
