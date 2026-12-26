using MasterpieceMVC.Data;
using MasterpieceMVC.Data.Seeding;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Partners;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MasterpieceMVC.Tests;

/// <summary>The invented year must follow the rules of the app, or the dashboards would show numbers that cannot happen.</summary>
public class DemoHistoryLocalDbTests(WebAppFixture web) : IClassFixture<WebAppFixture>
{
    [WindowsLocalDbFact]
    public async Task TheExampleYearFollowsTheRulesAndIsAddedOnce()
    {
        using var scope = web.App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GatherDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var now = DateTime.UtcNow;
        var today = PartnerVisibility.AmmanToday();
        var (roomsBefore, sessionsBefore) = (await db.Rooms.AsNoTracking().OrderBy(row => row.Id).Select(row => new { row.Id, row.Name, row.Stage, row.CreatedAt }).ToListAsync(),
            await db.ActivitySessions.AsNoTracking().OrderBy(row => row.Id).Select(row => new { row.Id, row.SeatsBooked, row.SessionDate }).ToListAsync());

        Assert.NotNull(await DemoHistory.SeedAsync(db, users, GatherWebApp.Password, now));
        db.ChangeTracker.Clear();
        Assert.Null(await DemoHistory.SeedAsync(db, users, GatherWebApp.Password, now));

        // What was there before is the same.
        var (lastRoom, lastSession) = (roomsBefore.Max(row => row.Id), sessionsBefore.Max(row => row.Id));
        Assert.Equal(roomsBefore, await db.Rooms.Where(row => row.Id <= lastRoom).OrderBy(row => row.Id).Select(row => new { row.Id, row.Name, row.Stage, row.CreatedAt }).ToListAsync());
        Assert.Equal(sessionsBefore, await db.ActivitySessions.Where(row => row.Id <= lastSession).OrderBy(row => row.Id).Select(row => new { row.Id, row.SeatsBooked, row.SessionDate }).ToListAsync());

        // The history of every request leads to its status, step by step, and nothing happens in the future.
        var requests = await db.PartnerRequests.AsNoTracking().AsSplitQuery().Include(row => row.Events).Include(row => row.Proposals).Include(row => row.OfferItems).Include(row => row.Partner).ToListAsync();
        Assert.All(requests, request =>
        {
            var steps = request.Events.OrderBy(step => step.CreatedAt).ThenBy(step => step.Id).ToList();
            Assert.Equal(("created", request.Status), (steps[0].Kind, steps[^1].ToStatus));
            Assert.All(steps.Zip(steps.Skip(1)), pair => Assert.Equal(pair.First.ToStatus, pair.Second.FromStatus));
            Assert.True(steps[^1].CreatedAt <= now);
            Assert.True(!RequestStatus.IsPending(request.Status) || request.RequestedDate >= today);
            Assert.All(request.Proposals, proposal => Assert.Equal(proposal.Total, request.OfferItems.Where(line => line.Version == proposal.Version).Sum(line => line.LineTotal)));
        });
        foreach (var type in new[] { "restaurant", "activity", "guide", "events" })
        {
            var mine = requests.Where(row => row.Partner.PartnerType == type).ToList();
            foreach (var status in new[] { RequestStatus.New, RequestStatus.Confirmed, RequestStatus.Declined, RequestStatus.Withdrawn }) Assert.Contains(mine, row => row.Status == status);
            Assert.Contains(mine, row => row.Status == RequestStatus.Confirmed && row.RequestedDate > today);
            Assert.True(mine.Select(row => (row.CreatedAt.Year, row.CreatedAt.Month)).Distinct().Count() >= 12);
        }

        // Seats, tour days and event days are never given twice.
        Assert.Empty(await db.ActivitySessions.Where(row => row.Id > lastSession && row.SeatsBooked != (row.SessionBookings.Where(booking => booking.ReleasedAt == null).Sum(booking => (int?)booking.Seats) ?? 0)).ToListAsync());
        var confirmed = requests.Where(row => row.Status == RequestStatus.Confirmed).ToList();
        Assert.False(await db.PartnerHours.AnyAsync(row => row.Partner.PartnerType == "guide" && row.Partner.PartnerHours.All(day => day.IsClosed)));
        Assert.All(confirmed.Where(row => row.TourId != null).GroupBy(row => (row.PartnerId, row.RequestedDate)), day => Assert.True(day.Count() == 1 || day.All(row => row.DepartureId == day.First().DepartureId && row.DepartureId != null)));
        Assert.All(confirmed.Where(row => row.Partner.PartnerType == "events").GroupBy(row => (row.PartnerId, row.RequestedDate)), day => Assert.Single(day));

        // The page counts the same rows.
        var partner = await db.Partners.AsNoTracking().SingleAsync(row => row.Owner.Email == "restaurant-0@gather.demo");
        var page = await new InsightsService(db).BuildAsync(partner, "year", default);
        var from = InsightMath.Period("year", today).From;
        Assert.Equal(requests.Count(row => row.PartnerId == partner.Id && DateOnly.FromDateTime(PartnerVisibility.ToAmman(row.CreatedAt)) >= from), page.Requests);
    }
}
