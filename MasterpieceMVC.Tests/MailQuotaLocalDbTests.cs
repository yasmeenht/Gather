using System.Net;
using MasterpieceMVC.Controllers;
using MasterpieceMVC.Models.ViewModels.Account;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using MasterpieceMVC.Services.Email;
using Microsoft.Extensions.Configuration;

namespace MasterpieceMVC.Tests;

[Collection(VotingLocalDbCollection.Name)]
public class MailQuotaLocalDbTests(VotingLocalDbFixture fixture)
{
    /// <summary>The form needs one link. Real routing would need the whole application.</summary>
    private sealed class FixedUrls(ActionContext context) : UrlHelper(context)
    {
        public override string Action(UrlActionContext actionContext) => $"/{actionContext.Controller}/{actionContext.Action}";
    }

    [Fact]
    public async Task ExhaustedRecipientStillChargesCallerWithoutTakingAnotherRecipientsQuota()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["MailQuota:Enabled"] = "true",
            ["MailQuota:Verification:WindowMinutes"] = "60",
            ["MailQuota:Verification:Recipient"] = "1",
            ["MailQuota:Verification:Ip"] = "2"
        }).Build();
        using var db = fixture.CreateContext();
        var quota = new MailQuota(db, configuration);
        var first = $"verify-{Guid.NewGuid():N}@example.test";
        var next = $"verify-{Guid.NewGuid():N}@example.test";
        var ip = IPAddress.IPv6Loopback;
        Assert.True(await quota.TakeAsync("Verification", null, first, ip));
        Assert.False(await quota.TakeAsync("Verification", null, " " + first.ToUpperInvariant(), ip));
        Assert.False(await quota.TakeAsync("Verification", null, next, ip));
        Assert.True(await quota.TakeAsync("Verification", null, next, IPAddress.Loopback.MapToIPv6()));
        Assert.False(await quota.TakeAsync("Verification", null, next, IPAddress.Loopback));
    }

    [Fact]
    public async Task OneOriginCannotUseAllRecipientAllowanceAndSignUpDenialStaysOnForm()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["MailQuota:Enabled"] = "true",
            ["MailQuota:Verification:WindowMinutes"] = "60",
            ["MailQuota:Verification:Recipient"] = "3",
            ["MailQuota:Verification:RecipientIp"] = "2",
            ["MailQuota:Verification:Ip"] = "12"
        }).Build();
        using var db = fixture.CreateContext();
        var quota = new MailQuota(db, config);
        var recipient = $"signup-{Guid.NewGuid():N}@example.test";
        var origin = IPAddress.Parse("192.0.2.80");
        Assert.True(await quota.TakeAsync("Verification", null, recipient, origin));
        Assert.True(await quota.TakeAsync("Verification", null, recipient, origin));

        var controller = new AccountController(null!, null!, quota);
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = origin;
        controller.ControllerContext = new ControllerContext { HttpContext = context };
        controller.Url = new FixedUrls(new ActionContext(context, new RouteData(), new ActionDescriptor()));
        var input = new RegisterViewModel { Email = recipient, Password = "not-processed", ConfirmPassword = "not-processed" };
        Assert.IsType<ViewResult>(await controller.Register(input, null));
        Assert.Equal(429, context.Response.StatusCode);
        Assert.Empty(input.Password);
        Assert.Single(controller.ModelState[string.Empty]!.Errors);
        Assert.True(await quota.TakeAsync("Verification", null, recipient, IPAddress.Parse("192.0.2.81")));
        Assert.False(await quota.TakeAsync("Verification", null, recipient, IPAddress.Parse("192.0.2.82")));
    }

    [Fact]
    public async Task ConcurrentRequestsAcrossContextsCannotBypassSharedRecipientLimit()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["MailQuota:Enabled"] = "true",
            ["MailQuota:Invitation:WindowMinutes"] = "60",
            ["MailQuota:Invitation:Sender"] = "10",
            ["MailQuota:Invitation:Recipient"] = "2",
            ["MailQuota:Invitation:Ip"] = "10"
        }).Build();
        string address = $"recipient-{Guid.NewGuid():N}@example.test";
        var attempts = await Task.WhenAll(Enumerable.Range(1, 8).Select(async sender =>
        {
            await using var db = fixture.CreateContext();
            return await new MailQuota(db, config).TakeAsync("Invitation", sender, address, IPAddress.Loopback);
        }));
        Assert.Equal(2, attempts.Count(result => result));
    }
}
