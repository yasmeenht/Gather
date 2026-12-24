using MasterpieceMVC.Services.Partners;

namespace MasterpieceMVC.Models.ViewModels.Partners;

/// <summary>The subscription page. ChosenPlan, Reference and Error keep a refused form as it was sent.</summary>
public sealed record SubscriptionViewModel(int PartnerId, PartnerSubscriptionsDto Partner, string? ChosenPlan = null,
    string? Reference = null, string? Error = null)
{
    public SubscriptionStateDto State => Partner.State;
    public bool ShowForm => State.Pending is null && Partner.Status != "suspended";
    public string Plan => ChosenPlan is not null && Partner.Plans.ContainsKey(ChosenPlan) && (ChosenPlan != "trial" || State.CanTry)
        ? ChosenPlan : State.CanTry ? "trial" : "monthly";
    public string PlanName(string? id) => id is not null && Partner.Plans.TryGetValue(id, out var plan) ? plan.Name : id ?? "";
}
