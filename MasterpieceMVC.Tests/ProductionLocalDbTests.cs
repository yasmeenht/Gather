using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MasterpieceMVC.Tests;

/// <summary>The application started the way a real server starts it: Production, HTTPS and no developer pages.</summary>
public class ProductionLocalDbTests : IAsyncLifetime
{
    private const string Site = "https://gather.example";
    private readonly GatherWebApp app = new("Production");

    public Task InitializeAsync() => app.CreateDatabaseAsync();
    public Task DisposeAsync() { app.Dispose(); return Task.CompletedTask; }

    [Fact]
    public async Task OnlyHttpsOnTheRightAddressWithSafeCookies()
    {
        var page = await app.Visit(Site).GetAsync("/Account/Login");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.True(page.Headers.Contains("Strict-Transport-Security"));
        Assert.All(page.Headers.GetValues("Set-Cookie"), cookie =>
        {
            Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        });
        Assert.DoesNotContain("localhost", string.Join("", page.Headers.GetValues("Content-Security-Policy")));

        var plain = await app.Visit("http://gather.example").GetAsync("/Account/Login");
        Assert.Equal(HttpStatusCode.TemporaryRedirect, plain.StatusCode);
        Assert.StartsWith(Site, plain.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.BadRequest, (await app.Visit("https://other.example").GetAsync("/")).StatusCode);
        // A monitor inside the server's network calls by number and without HTTPS.
        Assert.Equal("Healthy", await app.Visit("http://10.0.0.4").ReadAsync("/health/ready"));
    }

    [Fact]
    public async Task MaintenanceIsNotAFault()
    {
        await app.DataAsync(db => db.SiteSettings.ExecuteUpdateAsync(set => set.SetProperty(item => item.MaintenanceMode, true)));
        var visitor = app.Visit(Site);
        var home = await visitor.GetAsync("/");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, home.StatusCode);
        Assert.Contains("down for maintenance", await home.Content.ReadAsStringAsync());
        Assert.Equal("Healthy", await visitor.ReadAsync("/health/ready"));
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync("/Account/Login")).StatusCode);
    }

    [Fact]
    public async Task WithoutItsDatabaseGatherSaysSoAndTheLogHasTheSameReference()
    {
        var visitor = app.Visit(Site);
        Assert.Equal("Healthy", await visitor.ReadAsync("/health/ready"));
        await app.DropDatabaseAsync();

        Assert.Equal("Healthy", await visitor.ReadAsync("/health/live"));
        var ready = await visitor.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
        Assert.Equal("Unhealthy", await ready.Content.ReadAsStringAsync());

        var broken = await visitor.GetAsync("/Partners?secret=private-value");
        Assert.Equal(HttpStatusCode.InternalServerError, broken.StatusCode);
        var html = WebUtility.HtmlDecode(await broken.Content.ReadAsStringAsync());
        Assert.DoesNotContain("SqlException", html);
        Assert.DoesNotContain("Gather_Tests_", html);
        var reference = Regex.Match(html, "<code>([^<]+)</code>").Groups[1].Value;
        Assert.NotEmpty(reference);
        var line = Assert.Single(app.Log.Lines, item => item.Level == LogLevel.Error && item.Text.Contains("Reference=" + reference));
        Assert.DoesNotContain("private-value", line.Text);
    }
}
