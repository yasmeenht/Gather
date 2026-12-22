using MasterpieceMVC.Services.Ai;

namespace MasterpieceMVC.Tests;

public class AiResponseValidatorTests
{
    [Theory]
    [InlineData("Email someone@example.test", false)]
    [InlineData("Call +962 79 123 4567", false)]
    [InlineData("Open https://example.test", false)]
    [InlineData("Invite member id 7", false)]
    [InlineData("Ask [redacted]", false)]
    [InlineData("Within the group's budget.", true)]
    public void PublicTextKeepsContactDetailsOut(string text, bool expected) =>
        Assert.Equal(expected, AiResponseValidator.IsSafeText(text));
}
