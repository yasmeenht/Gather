using MasterpieceMVC.Services.Rooms;

namespace MasterpieceMVC.Tests;

/// <summary>rooms.stage only moves forward, along the listed moves.</summary>
public class RoomStageGuardTests
{
    [Theory]
    [InlineData("setup", "prefs")]
    [InlineData("setup", "recs")]
    [InlineData("prefs", "recs")]
    [InlineData("recs", "recs")]
    [InlineData("recs", "vote")]
    [InlineData("vote", "final")]
    [InlineData("setup", "final")]
    [InlineData("prefs", "final")]
    [InlineData("final", "done")]
    public void AllowedMove_IsTrue(string from, string to) =>
        Assert.True(RoomStageGuard.CanMove(from, to));

    [Theory]
    [InlineData("final", "vote")]     // backwards
    [InlineData("done", "final")]     // backwards
    [InlineData("vote", "recs")]      // backwards
    [InlineData("setup", "vote")]     // skips recommendations
    [InlineData("banana", "prefs")]   // unknown stage
    public void OtherMove_IsFalse(string from, string to) =>
        Assert.False(RoomStageGuard.CanMove(from, to));
}
