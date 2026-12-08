using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Admin;

namespace MasterpieceMVC.Tests;

public class SubscriptionStatsTests
{
    private static readonly DateOnly Today = new(2026, 12, 15);

    private static PartnerSubscription Sub(string plan, string status = "active", int startOffset = -10, int endOffset = 20) => new()
    {
        PlanCode = plan,
        Status = status,
        StartsOn = Today.AddDays(startOffset),
        EndsOn = Today.AddDays(endOffset)
    };

    private static IReadOnlyDictionary<string, int> Run(params PartnerSubscription[] subscriptions) =>
        SubscriptionStats.WithAllPlans(SubscriptionStats.ActivePerPlan(subscriptions.AsQueryable(), Today).ToList());

    [Fact]
    public void Counts_active_subscriptions_per_plan()
    {
        var result = Run(Sub("yearly"), Sub("yearly"), Sub("monthly"));
        Assert.Equal(2, result["yearly"]);
        Assert.Equal(1, result["monthly"]);
    }

    [Fact]
    public void Pending_and_rejected_are_not_counted() =>
        Assert.Equal(0, Run(Sub("monthly", "pending"), Sub("monthly", "rejected"))["monthly"]);

    [Fact]
    public void An_ended_subscription_is_not_counted() =>
        Assert.Equal(0, Run(Sub("yearly", endOffset: -1))["yearly"]);

    [Fact]
    public void A_future_subscription_is_not_counted() =>
        Assert.Equal(0, Run(Sub("monthly", startOffset: 1))["monthly"]);

    [Fact]
    public void The_first_day_counts() =>
        Assert.Equal(1, Run(Sub("monthly", startOffset: 0))["monthly"]);

    [Fact]
    public void The_last_day_still_counts() =>
        Assert.Equal(1, Run(Sub("trial", endOffset: 0))["trial"]);

    [Fact]
    public void Missing_plans_are_zero()
    {
        var result = Run(Sub("yearly"));
        Assert.Equal(3, result.Count);
        Assert.Equal(0, result["trial"]);
        Assert.Equal(0, result["monthly"]);
        Assert.Equal(1, result["yearly"]);
    }
}
