using MasterpieceMVC.Models.Entities;

namespace MasterpieceMVC.Services.Admin;

public static class SubscriptionStats
{
    public static IQueryable<PlanCount> ActivePerPlan(IQueryable<PartnerSubscription> subscriptions, DateOnly today) =>
        subscriptions.Take(0).Select(s => new PlanCount(s.PlanCode, 0));

    public static IReadOnlyDictionary<string, int> WithAllPlans(IEnumerable<PlanCount> counts) =>
        new Dictionary<string, int>();

    public record PlanCount(string Plan, int Count);
}
