using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Partners;

namespace MasterpieceMVC.Tests;

public class PartnerVisibilityTests
{
    [Theory]
    [InlineData("pending", "active", true, "active", -1, 1)]
    [InlineData("approved", "suspended", true, "active", -1, 1)]
    [InlineData("approved", "active", false, "active", -1, 1)]
    [InlineData("approved", "active", true, null, -1, 1)]
    [InlineData("approved", "active", true, "pending", -1, 1)]
    [InlineData("approved", "active", true, "active", 1, 2)]
    [InlineData("approved", "active", true, "active", -2, -1)]
    [InlineData("approved", "active", true, "active", null, 1)]
    [InlineData("approved", "active", true, "active", -1, null)]
    public void MissingConditionHidesPartner(
        string approval, string status, bool published, string? subscription, int? starts, int? ends)
    {
        var today = PartnerVisibility.AmmanToday();
        var visible = CreatePartner(today);
        var hidden = CreatePartner(today, approval, status, published, subscription, starts, ends);
        var partners = new List<Partner> { hidden, visible };

        // A subscription that both starts and ends today still covers today in Amman.
        Assert.Same(visible, Assert.Single(partners.AsQueryable().Where(PartnerVisibility.IsVisible(today))));
    }

    private static Partner CreatePartner(DateOnly today, string approval = "approved", string status = "active",
        bool published = true, string? subscription = "active", int? starts = 0, int? ends = 0) => new()
    {
        Application = new PartnerApplication { Status = approval },
        Status = status,
        IsPublished = published,
        PartnerSubscriptions = subscription is null ? [] :
        [
            new PartnerSubscription
            {
                Status = subscription,
                StartsOn = starts is int firstDay ? today.AddDays(firstDay) : null,
                EndsOn = ends is int lastDay ? today.AddDays(lastDay) : null
            }
        ]
    };
}
