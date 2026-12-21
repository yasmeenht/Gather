using MasterpieceMVC.Services.Ai;
using Microsoft.Extensions.Caching.Memory;

namespace MasterpieceMVC.Tests;

public class AiQuotaTests
{
    [Fact]
    public void LimitIsPerUserAndFeature_AndFreesUpAfterAnHour()
    {
        var quota = new AiQuota(new MemoryCache(new MemoryCacheOptions()));
        var start = new DateTimeOffset(2030, 5, 10, 12, 0, 0, TimeSpan.Zero);
        for (var i = 0; i < 3; i++) Assert.True(quota.TryTake(1, "x", 3, start.AddMinutes(i)));
        Assert.False(quota.TryTake(1, "x", 3, start.AddMinutes(10)));
        Assert.True(quota.TryTake(2, "x", 3, start.AddMinutes(10)));       // another user
        Assert.True(quota.TryTake(1, "y", 3, start.AddMinutes(10)));       // another feature
        Assert.True(quota.TryTake(1, "x", 3, start.AddMinutes(61)));       // the first use is over an hour old
    }
}
