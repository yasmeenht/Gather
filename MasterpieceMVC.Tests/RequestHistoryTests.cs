using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Partners;
using MasterpieceMVC.Services.Requests;
using MasterpieceMVC.Services.Rooms;
using Microsoft.EntityFrameworkCore;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

public class RequestHistoryTests
{
    [Fact]
    public async Task EveryEndingKeepsItsOwnStatusActorAndReason()
    {
        using var scenario = new PlanningScenario();
        var (partner, request) = await RequestAsync(scenario);
        var service = new RequestService(scenario.Db);

        Assert.Equal(RoomResult.Ok, await service.MoveAsync(partner, request, Member, ReservationAction.Start, default));
        Assert.Equal(RoomResult.Ok, await service.MoveAsync(partner, request, Member, ReservationAction.Decline, default, "Fully booked."));
        Assert.Equal(RoomOutcome.Invalid, (await service.MoveAsync(partner, request, Member, ReservationAction.Cancel, default, "Late.")).Outcome);

        var lines = await scenario.Db.RequestEvents.AsNoTracking().OrderBy(row => row.Id).ToListAsync();
        Assert.Equal([("new", "in_progress"), ("in_progress", "declined")], lines.Select(row => (row.FromStatus!, row.ToStatus)));
        Assert.All(lines, row => { Assert.Equal("partner", row.Side); Assert.Equal(Member, row.ActorId); });
        Assert.Equal("Fully booked.", lines[1].Reason);
    }

    [Fact]
    public async Task CancellingAConfirmationNeedsAReasonAndLetsTheGroupAskAgain()
    {
        using var scenario = new PlanningScenario();
        var (partner, id) = await RequestAsync(scenario, RequestStatus.Confirmed);
        var service = new RequestService(scenario.Db);

        Assert.Equal(RoomOutcome.Invalid, (await service.MoveAsync(partner, id, Member, ReservationAction.Cancel, default, "  ")).Outcome);
        Assert.Equal("confirmed", (await scenario.Db.PartnerRequests.AsNoTracking().SingleAsync()).Status);
        Assert.Equal(RoomResult.Ok, await service.MoveAsync(partner, id, Member, ReservationAction.Cancel, default, "A burst pipe."));

        Assert.Equal("cancelled", (await scenario.Db.PartnerRequests.AsNoTracking().SingleAsync()).Status);
        Assert.Contains(await scenario.Db.Notifications.ToListAsync(), row => row.UserId == Manager && row.Title == "Reservation cancelled");
    }

    [Fact]
    public async Task HistoryCannotBeRewritten()
    {
        using var scenario = new PlanningScenario();
        var (partner, id) = await RequestAsync(scenario);
        await new RequestService(scenario.Db).MoveAsync(partner, id, Member, ReservationAction.Decline, default);
        var line = await scenario.Db.RequestEvents.SingleAsync();
        line.Reason = "Something else";
        await Assert.ThrowsAsync<InvalidOperationException>(() => scenario.Db.SaveChangesAsync());
        scenario.Db.Entry(line).State = EntityState.Deleted;
        await Assert.ThrowsAsync<InvalidOperationException>(() => scenario.Db.SaveChangesAsync());
    }

    private static PartnerRequest NewRequest(PlanningScenario scenario, int partner, string status) => new()
    {
        RoomId = scenario.Room.Id, PartnerId = partner, RequestedBy = Manager, RequestedDate = Day,
        GroupSize = 3, TotalBudget = 60m, Status = status
    };

    private static async Task<(int Partner, int Request)> RequestAsync(PlanningScenario scenario, string status = RequestStatus.New)
    {
        var partner = new Partner
        {
            OwnerId = Member, PartnerType = "restaurant", IsPublished = true, Name = "Test partner",
            Application = new PartnerApplication { UserId = Member, Status = "approved", PartnerType = "restaurant" }
        };
        scenario.Db.Partners.Add(partner);
        await scenario.Db.SaveChangesAsync();
        var request = NewRequest(scenario, partner.Id, status);
        scenario.Db.PartnerRequests.Add(request);
        await scenario.Db.SaveChangesAsync();
        return (partner.Id, request.Id);
    }
}
