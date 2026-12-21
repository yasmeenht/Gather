using MasterpieceMVC.Services.Email;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MasterpieceMVC.Tests;

internal sealed class MailEnvironment(string name) : IWebHostEnvironment
{
    public string EnvironmentName { get; set; } = name;
    public string ContentRootPath { get; set; } = Path.Combine(Path.GetTempPath(), "gather-test-" + Guid.NewGuid().ToString("N"));
    public string ApplicationName { get; set; } = "Tests";
    public string WebRootPath { get; set; } = "";
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
}

public class EmailSecurityTests
{
    private static IConfiguration Config(string? origin, string port = "587") =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["App:PublicOrigin"] = origin, ["Smtp:Host"] = "smtp.example.test",
            ["Smtp:From"] = "sender@example.test", ["Smtp:Username"] = "test",
            ["Smtp:Password"] = "test-only", ["Smtp:Port"] = port
        }).Build();

    [Theory]
    [InlineData(null)]
    [InlineData("http://localhost:5224")]
    [InlineData("http://example.test")]
    [InlineData("https://admin@example.test")]
    [InlineData("https://example.test/other")]
    [InlineData("https://example.test/?q=x")]
    [InlineData("https://example.test/#test")]
    [InlineData("//example.test")]
    public void RejectInvalidProductionOrigins(string? origin) =>
        Assert.Throws<InvalidOperationException>(() => new PublicLinks(Config(origin), new MailEnvironment("Production")));

    [Fact]
    public void BothLinksUseTheConfiguredOriginAndEncodeQueryValues()
    {
        var links = new PublicLinks(Config("https://gather.example.test:9443/"), new MailEnvironment("Production"));
        var reset = new Uri(links.Reset("user+test@example.test", "abc&next=//other.test"));
        Assert.Equal("https://gather.example.test:9443/pages/reset/reset.html", reset.GetLeftPart(UriPartial.Path));
        var query = QueryHelpers.ParseQuery(reset.Query);
        Assert.Equal("user+test@example.test", query["email"].ToString());
        Assert.Equal("abc&next=//other.test", query["token"].ToString());
        Assert.Equal(2, query.Count);
        Assert.Equal("https://gather.example.test:9443/pages/room/room.html?room=21", links.Invitation(21));
    }

    [Theory]
    [InlineData("465")]
    [InlineData("587")]
    public void SecureHostSelectsSmtpAndSecureIdentityCookiesWithoutConnecting(string port)
    {
        var services = new ServiceCollection();
        services.AddOptions();
        services.AddGatherSecurity(Config("https://gather.example.test", port), new MailEnvironment("Production"));
        using var provider = services.BuildServiceProvider();
        Assert.IsType<SmtpEmailSender>(provider.GetRequiredService<IEmailSender>());
        var settings = provider.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(IdentityConstants.ApplicationScheme);
        Assert.Equal(CookieSecurePolicy.Always, settings.Cookie.SecurePolicy);
        Assert.True(settings.Cookie.HttpOnly);
        Assert.Equal(SameSiteMode.Lax, settings.Cookie.SameSite);
    }

    [Theory]
    [InlineData("http", "gather.example.test", "GET", 307)]
    [InlineData("http", "gather.example.test", "POST", 400)]
    [InlineData("http", "other.example.test", "GET", 400)]
    [InlineData("https", "gather.example.test", "POST", 204)]
    public async Task ProductionTransportRejectsBadHostsAndCleartextWrites(string scheme, string host, string method, int expected)
    {
        var config = Config("https://gather.example.test");
        var services = new ServiceCollection().AddLogging().AddSingleton<IConfiguration>(config);
        services.AddGatherSecurity(config, new MailEnvironment("Production"));
        using var provider = services.BuildServiceProvider();
        var app = new ApplicationBuilder(provider);
        app.UseGatherTransport();
        app.Run(context => { context.Response.StatusCode = 204; return Task.CompletedTask; });
        var context = new DefaultHttpContext { RequestServices = provider };
        context.Request.Scheme = scheme;
        context.Request.Method = method;
        context.Request.Host = new HostString(host);
        context.Request.Path = "/login";
        await app.Build()(context);
        Assert.Equal(expected, context.Response.StatusCode);
        if (expected == 307) Assert.Equal("https://gather.example.test/login", context.Response.Headers.Location.ToString());
    }

    [Fact]
    public void InsecureMailSettingsFailClosed()
    {
        var config = Config("https://gather.example.test", "25");
        Assert.Throws<InvalidOperationException>(() => new SmtpEmailSender(config));
        config["Smtp:Port"] = "587";
        config["Smtp:Password"] = "";
        Assert.Throws<InvalidOperationException>(() => new SmtpEmailSender(config));
        Assert.Throws<InvalidOperationException>(() => new PublicLinks(Config("http://public.example.test"), new MailEnvironment("Development")));
    }

    [Fact]
    public async Task CaptureIsPrivateExpiresOnlyOwnedFilesAndDoesNotLogRecipients()
    {
        var env = new MailEnvironment("Development");
        var log = new CaptureLog();
        var sender = new FileEmailSender(env, log);
        var links = new PublicLinks(Config("http://localhost:5224"), env);
        var body = links.Reset("user@example.test", "dummy-token");
        await sender.SendAsync("user@example.test", "Test", body);
        var folder = Path.Combine(env.ContentRootPath, "App_Data", "mail");
        var file = Assert.Single(Directory.GetFiles(folder));
        Assert.Matches(@"^gather-[0-9a-f]{32}\.html$", Path.GetFileName(file));
        Assert.Contains(body, await File.ReadAllTextAsync(file));
        Assert.Equal("Development mail saved as " + Path.GetFileName(file), log.Text);
        if (OperatingSystem.IsWindows())
        {
            var acl = new FileInfo(file).GetAccessControl();
            using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
            var rules = acl.GetAccessRules(true, true, typeof(System.Security.Principal.SecurityIdentifier));
            Assert.NotEmpty(rules);
            foreach (System.Security.AccessControl.FileSystemAccessRule rule in rules)
                Assert.Equal(identity.User, rule.IdentityReference);
        }
        else Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file));
        var unrelated = Path.Combine(folder, "gather-other.html");
        await File.WriteAllTextAsync(unrelated, "keep");
        File.SetLastWriteTimeUtc(unrelated, DateTime.UtcNow.AddHours(-1));
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddHours(-1));
        await sender.SendAsync("user@example.test", "Test", "synthetic");
        Assert.False(File.Exists(file));
        Assert.True(File.Exists(unrelated));
        env.EnvironmentName = "Production";
        await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendAsync("user@example.test", "Test", body));
        Directory.Delete(env.ContentRootPath, recursive: true);
    }

    private sealed class CaptureLog : ILogger<FileEmailSender>
    {
        public string? Text { get; private set; }
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Text = formatter(state, exception);
    }
}
