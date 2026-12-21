using Microsoft.AspNetCore.Identity;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Tests;

[Collection(VotingLocalDbCollection.Name)]
public class SubscriptionLocalDbTests(VotingLocalDbFixture database)
{
    [Fact]
    public async Task ActivatingAnEarlyRenewalTwiceSavesOnePeriodAndOneNotice()
    {
        var token = CancellationToken.None;
        await using var db = database.CreateContext();
        var today = PartnerVisibility.AmmanToday();
        var currentEnd = today.AddDays(10);
        var now = DateTime.UtcNow;
        var owner = TestUser("owner");
        var reviewers = new[] { TestUser("reviewer-one"), TestUser("reviewer-two") };
        var partner = new Partner
        {
            Owner = owner, PartnerType = "restaurant", CityId = 1, Name = "Subscription test",
            Email = owner.Email!, Phone = "0790000000",
            Application = new PartnerApplication
            {
                User = owner, PartnerType = "restaurant", Status = "approved", CityId = 1,
                OwnerName = owner.FullName, BusinessName = "Subscription test", Email = owner.Email!,
                Phone = "0790000000", Area = "Test area", MapUrl = "https://example.test/map",
                Answers = "{}", ConsentedAt = now, ReviewedAt = now, ReviewedByUser = reviewers[0]
            }
        };
        var current = new PartnerSubscription
        {
            Partner = partner, PlanCode = "trial", Status = "active",
            StartsOn = today.AddDays(-20), EndsOn = currentEnd, ReviewedAt = now, ReviewedByUser = reviewers[0]
        };
        var renewal = new PartnerSubscription
        {
            Partner = partner, PlanCode = "yearly", Price = 150, PaymentReference = "EXERCISE12", Status = "pending"
        };
        db.Users.AddRange(reviewers);
        db.PartnerSubscriptions.AddRange(current, renewal);
        await db.SaveChangesAsync(token);

        var roleId = await db.Roles.Where(r => r.Name == MasterpieceMVC.Models.AppRoles.Admin).Select(r => r.Id).SingleAsync(token);
        foreach (var reviewer in reviewers)
            db.UserRoles.Add(new IdentityUserRole<int> { UserId = reviewer.Id, RoleId = roleId });
        await db.SaveChangesAsync(token);

        await using var first = database.CreateContext();
        await using var second = database.CreateContext();
        var outcomes = await Task.WhenAll(
            new SubscriptionService(first).ActivateAsync(renewal.Id, reviewers[0].Id, token),
            new SubscriptionService(second).ActivateAsync(renewal.Id, reviewers[1].Id, token));

        var winner = Assert.Single(Enumerable.Range(0, outcomes.Length), index => outcomes[index].Outcome == RoomOutcome.Ok);
        Assert.Equal(RoomResult.Conflict("This request was already handled."), outcomes[1 - winner]);

        var saved = await db.PartnerSubscriptions.AsNoTracking().SingleAsync(row => row.Id == renewal.Id, token);
        Assert.Equal("active", saved.Status);
        Assert.Equal(currentEnd.AddDays(1), saved.StartsOn);
        Assert.Equal(currentEnd.AddDays(1).AddYears(1).AddDays(-1), saved.EndsOn);
        Assert.Equal(reviewers[winner].Id, saved.ReviewedBy);
        Assert.NotNull(saved.ReviewedAt);

        var notice = Assert.Single(await db.Notifications.AsNoTracking().Where(row => row.PartnerId == partner.Id).ToListAsync(token));
        Assert.Equal(owner.Id, notice.UserId);
        Assert.Equal(reviewers[winner].Id, notice.ActorId);
        Assert.Equal("partner_notice", notice.Kind);
        Assert.StartsWith("Your subscription is active from ", notice.Title);

        var repeat = await new SubscriptionService(second).ActivateAsync(renewal.Id, reviewers[1 - winner].Id, token);
        Assert.Equal(RoomResult.Conflict("This request was already handled."), repeat);
        Assert.Equal(1, await db.Notifications.CountAsync(row => row.PartnerId == partner.Id, token));
    }

    private static ApplicationUser TestUser(string role)
    {
        var email = $"{role}-{Guid.NewGuid():N}@example.test";
        return new ApplicationUser { FullName = role, UserName = email, Email = email, EmailConfirmed = true };
    }
}