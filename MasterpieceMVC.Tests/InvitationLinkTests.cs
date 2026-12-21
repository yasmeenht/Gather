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
        var api = s.As(Manager);
        api.HttpContext.Request.Scheme = "http";
        api.HttpContext.Request.Host = new Microsoft.AspNetCore.Http.HostString("attacker.example");

        var response = await api.InviteEmail(s.Room.Id, new("friend@example.test"));

        Assert.IsNotType<ObjectResult>(response);
        var mail = Assert.Single(s.Mail.Sent);
        Assert.Contains($"https://gather.example.test/pages/room/room.html?room={s.Room.Id}", mail.Body);
        Assert.DoesNotContain("attacker.example", mail.Body);
    }
}
