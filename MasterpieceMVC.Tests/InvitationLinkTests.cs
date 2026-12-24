using MasterpieceMVC.Controllers;
using Microsoft.AspNetCore.Mvc;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>X05: an invitation email links to the configured public origin, whatever Host header the request used.</summary>
public class InvitationLinkTests
{
    [Fact]
    public async Task InvitationEmailUsesThePublicOriginNotTheRequestHost()
    {
        using var s = new PlanningScenario();
        var page = s.Page<RoomsController>(Manager);
        page.HttpContext.Request.Scheme = "http";
        page.HttpContext.Request.Host = new Microsoft.AspNetCore.Http.HostString("attacker.example");

        await page.Invite(s.Room.Id, "friend@example.test", null, default);

        var mail = Assert.Single(s.Mail.Sent);
        Assert.Contains($"https://gather.example.test/pages/room/room.html?room={s.Room.Id}", mail.Body);
        Assert.DoesNotContain("attacker.example", mail.Body);
    }
}
