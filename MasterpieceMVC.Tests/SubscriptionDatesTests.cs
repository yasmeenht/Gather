using MasterpieceMVC.Services.Partners;

namespace MasterpieceMVC.Tests;

public class SubscriptionDatesTests
{
    [Fact]
    public void JanuaryTrialEndsInFebruary()
    {
        Assert.Equal(new DateOnly(2026, 2, 27), SubscriptionDates.LastDay(new DateOnly(2026, 1, 31), 1));
    }

    [Fact]
    public void YearlyPeriodEndsTheDayBeforeItsAnniversary()
    {
        Assert.Equal(new DateOnly(2027, 3, 14), SubscriptionDates.LastDay(new DateOnly(2026, 3, 15), 12));
    }

    [Theory]
    [InlineData(14, 15)]
    [InlineData(15, 16)]
    [InlineData(20, 21)]
    public void StartForUsesTheDayAfterAValidEndOrToday(int currentEndDay, int expectedStartDay)
    {
        var today = new DateOnly(2026, 3, 15);
        Assert.Equal(new DateOnly(2026, 3, expectedStartDay),
            SubscriptionDates.StartFor(today, new DateOnly(2026, 3, currentEndDay)));
    }
}