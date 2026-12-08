using MasterpieceMVC.Models.Entities;

namespace MasterpieceMVC.Services.Admin;

public static class SubscriptionStats
{
    private static readonly string[] Plans = ["trial", "monthly", "yearly"];

    public static IQueryable<PlanCount> ActivePerPlan(IQueryable<PartnerSubscription> subscriptions, DateOnly today) =>
        subscriptions
            .Where(subscription => subscription.Status == "active" &&
                subscription.StartsOn <= today && subscription.EndsOn >= today)
            .GroupBy(subscription => subscription.PlanCode)
            .Select(plan => new PlanCount(plan.Key, plan.Count()));

    public static IReadOnlyDictionary<string, int> WithAllPlans(IEnumerable<PlanCount> counts)
    {
        var result = Plans.ToDictionary(plan => plan, _ => 0);
        foreach (var count in counts)
            result[count.Plan] = count.Count;
        return result;
    }

    public record PlanCount(string Plan, int Count);
}
