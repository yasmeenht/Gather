using MasterpieceMVC.Middleware;
using System.Text.Json;
using System.Security.Claims;
using MasterpieceMVC.Models;
using MasterpieceMVC.Models.Entities;
using MasterpieceMVC.Services.Admin;
using MasterpieceMVC.Services.Rooms;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

public class AdministratorSettingsTests
{
    internal static async Task MakeAdminAsync(PlanningScenario s, int user)
    {
        s.Db.Roles.Add(new IdentityRole<int> { Id = 10, Name = AppRoles.Admin, NormalizedName = "ADMIN" });
        s.Db.UserRoles.Add(new IdentityUserRole<int> { UserId = user, RoleId = 10 });
        await s.Db.SaveChangesAsync();
        s.Db.ChangeTracker.Clear();
    }

    [Fact]
    public void SettingsFormCanOmitObsoleteFieldsButCannotSilentlyTurnOffActiveRules()
    {
        const string form = """
            { "maintenance":false, "signups":true, "maxParticipants":null,
              "galleries":true, "photoReporting":true, "reviewPlaces":false }
            """;
        var input = JsonSerializer.Deserialize<SiteSettingsData>(form, JsonSerializerOptions.Web);
        Assert.True(input!.Signups);
        Assert.Null(input.MaxParticipants);
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<SiteSettingsData>("{}", JsonSerializerOptions.Web));
    }

    [Fact]
    public async Task SettingsPreserveMandatoryRulesAndDoNotOverwriteUnusedFields()
    {
        using var s = new PlanningScenario();
        s.Db.SiteSettings.Add(new SiteSetting { SettingsId = 1, HeroTitle = "Original", SiteName = "Gather" });
        await MakeAdminAsync(s, Third);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var settings = new SiteSettingsService(s.Db, cache);
        var current = await settings.GetAsync(default);
        var change = current with { MaxParticipants = null, Signups = false, SealedVoting = false,
            Verification = false, Maintenance = true, HeroTitle = "Ignored", Name = null };
        Assert.Equal(403, (await settings.SaveAsync(change, Member, default)).StatusCode);
        Assert.Equal(400, (await settings.SaveAsync(change with { MaxParticipants = 1 }, Third, default)).StatusCode);
        Assert.Equal(204, (await settings.SaveAsync(change, Third, default)).StatusCode);
        var result = await settings.GetAsync(default);
        Assert.True(result.Maintenance);
        Assert.False(result.Signups);
        Assert.Null(result.MaxParticipants);
        Assert.True(result.Verification && result.SealedVoting);
        Assert.Equal("Original", result.HeroTitle);
        Assert.Equal("Gather", result.Name);
        var row = await s.Db.SiteSettings.AsNoTracking().SingleAsync();
        Assert.True(row.RequireVerification && row.SealedVoting);
        Assert.Equal(Third, row.UpdatedBy);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task JoinedMembersIncludingManagerUseSeatsAndRejectedInvitesStayPending(bool byCode)
    {
        using var s = new PlanningScenario(pending: true);
        s.Db.SiteSettings.Add(new SiteSetting { SettingsId = 1, MaxParticipants = 2 });
        await s.Db.SaveChangesAsync();
        Task<RoomResult> Join(int user) => byCode
            ? s.Membership.JoinAsync(s.Room.JoinCode, user)
            : s.Membership.AcceptAsync(s.Room.Id, user);
        Assert.Equal(RoomOutcome.Ok, (await Join(Member)).Outcome);
        Assert.Equal("This Gather is full.", (await Join(Third)).Message);
        Assert.Equal("invited", await s.Db.RoomMembers.Where(m => m.UserId == Third).Select(m => m.Status).SingleAsync());
        await s.Db.SiteSettings.ExecuteUpdateAsync(u => u.SetProperty(row => row.MaxParticipants, (short)3));
        s.Db.ChangeTracker.Clear();
        Assert.Equal(RoomOutcome.Ok, (await Join(Third)).Outcome);
        Assert.Equal(3, await s.Db.RoomMembers.CountAsync(m => m.Status == "joined"));
    }

    [Theory]
    [InlineData("/api/rooms", true, false, 503)]
    [InlineData("/pages/dashboard/dashboard.html", true, false, 503)]
    [InlineData("/pages/register/register.html", true, false, 503)]
    [InlineData("/pages/login/login.html", true, false, 204)]
    [InlineData("/account/logout", true, false, 204)]
    [InlineData("/pages/reset/reset.html", true, false, 204)]
    [InlineData("/Account/Login", true, false, 204)]
    [InlineData("/Account/Reset", true, false, 204)]
    [InlineData("/Account/Register", true, false, 503)]
    [InlineData("/admin/api/settings", true, true, 204)]
    [InlineData("/api/rooms", false, false, 204)]
    public async Task MaintenanceProtectsPagesAndApisWhilePreservingAdminAccess(
        string path, bool maintenance, bool admin, int expected)
    {
        using var s = new PlanningScenario();
        s.Db.SiteSettings.Add(new SiteSetting { SettingsId = 1, MaintenanceMode = maintenance });
        await MakeAdminAsync(s, Third);
        using var provider = new ServiceCollection().AddLogging().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = provider };
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();
        context.User = RequestOf(admin ? Third : Member).User;
        // A stale role claim alone must not bypass maintenance.
        ((ClaimsIdentity)context.User.Identity!).AddClaim(new Claim(ClaimTypes.Role, AppRoles.Admin));
        var middleware = new MaintenanceMiddleware(ctx => { ctx.Response.StatusCode = 204; return Task.CompletedTask; });
        await middleware.InvokeAsync(context, s.Db);
        Assert.Equal(expected, context.Response.StatusCode);
    }
}
