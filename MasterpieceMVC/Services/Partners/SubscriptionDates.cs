namespace MasterpieceMVC.Services.Partners;

public static class SubscriptionDates
{
    public static DateOnly LastDay(DateOnly start, int months) => start.AddMonths(months).AddDays(-1);

    public static DateOnly StartFor(DateOnly today, DateOnly? currentEnd) =>
        currentEnd is { } end && end >= today ? end.AddDays(1) : today;
}