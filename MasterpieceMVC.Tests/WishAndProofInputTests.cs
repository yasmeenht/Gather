using MasterpieceMVC.Services.Ai;
using MasterpieceMVC.Services.Partners;
using Microsoft.AspNetCore.Http;

namespace MasterpieceMVC.Tests;

public class WishAndProofInputTests
{
    [Theory]
    [InlineData("""{"setting":"high","interests":"dont_care"}""", true)]
    [InlineData("{}", true)]
    [InlineData("[]", false)]
    [InlineData("""{"noise":"high"}""", false)]
    [InlineData("""{"setting":"strong"}""", false)]
    [InlineData("""{"setting":"high","setting":"medium"}""", false)]
    [InlineData("""{"setting":4}""", false)]
    public void WishLabelsOnlyAcceptTheKnownShape(string text, bool expected) =>
        Assert.Equal(expected, WishLabels.Parse(text) is not null);

    [Fact]
    public async Task RenamedHtmlCannotPassAsAProof()
    {
        var content = "<html>document</html>"u8.ToArray();
        using var stream = new MemoryStream(content);
        Assert.Null(await PartnerProofFile.InspectAsync(new FormFile(stream, 0, content.Length, "registration", "fake.pdf"), default));
    }

    [Fact]
    public async Task ProofLargerThanOneMegabyteIsRejected()
    {
        using var stream = new MemoryStream("%PDF-1.7"u8.ToArray());
        Assert.Null(await PartnerProofFile.InspectAsync(
            new FormFile(stream, 0, PartnerProofFile.MaxBytes + 1, "registration", "large.pdf"), default));
    }

    [Fact]
    public async Task FileSignatureDecidesTheType()
    {
        using var stream = new MemoryStream("%PDF-1.7"u8.ToArray());
        var result = await PartnerProofFile.InspectAsync(new FormFile(stream, 0, 8, "registration", "proof.png"), default);
        Assert.Equal(new ProofFileType(".pdf", "application/pdf"), result);
    }
}
