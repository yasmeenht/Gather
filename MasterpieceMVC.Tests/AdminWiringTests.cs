using MasterpieceMVC.Middleware;
using System.Reflection;
using MasterpieceMVC.Controllers.Api;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Accounts;
using MasterpieceMVC.Services.Admin;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>Checkpoint 4: the X06 startup pieces Claude wired.</summary>
public class AdminWiringTests
{
    [Fact]
    public void RoomApiRejectsAdministratorsLikeTheRoomPages()
    {
        var filters = typeof(RoomsApiController).GetCustomAttributes<TypeFilterAttribute>();
        Assert.Contains(filters, f => f.ImplementationType == typeof(ParticipantFilter));
    }

    [Theory]
    [InlineData(true, "")]   // Status code pages present: the designed /error/503 page renders instead.
    [InlineData(false, "Gather is temporarily down for maintenance. Please try again later.")]
    public async Task MaintenancePageLeavesTheBodyToTheDesignedErrorPage(bool statusPages, string body)
    {
        using var s = new PlanningScenario();
        s.Db.SiteSettings.Add(new SiteSetting { SettingsId = 1, MaintenanceMode = true });
        await s.Db.SaveChangesAsync();
        var context = new DefaultHttpContext();
        context.Request.Path = "/pages/dashboard/dashboard.html";
        context.Response.Body = new MemoryStream();
        context.User = s.As(Member).User;
        if (statusPages) context.Features.Set<IStatusCodePagesFeature>(new StatusCodePagesFeature());

        await new MaintenanceMiddleware(_ => Task.CompletedTask).InvokeAsync(context, s.Db);

        Assert.Equal(503, context.Response.StatusCode);
        Assert.Equal("300", context.Response.Headers.RetryAfter.ToString());
        context.Response.Body.Position = 0;
        Assert.Equal(body, await new StreamReader(context.Response.Body).ReadToEndAsync());
    }
}
