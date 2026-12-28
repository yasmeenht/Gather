using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using MasterpieceMVC.Data;
using MasterpieceMVC.Data.Seeding;
using MasterpieceMVC.Services.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MasterpieceMVC.Tests;

/// <summary>
/// The whole application, started from the real Program.cs on its own new SQL Server database, answering real HTTP requests.
/// Only three things differ from a normal start: no AI call, no background worker, and emails stay in memory.
/// </summary>
public class GatherWebApp(string environment = "Development") : WebApplicationFactory<Program>
{
    public const string Password = "Web-Tests-Only-1", Admin = "admin@example.test";
    private readonly string connection = TestDatabase.NewConnection();
    private bool created;

    public MemoryMail Mail { get; } = new();
    public MemoryLog Log { get; } = new();

    private GatherDbContext Context() => new(new DbContextOptionsBuilder<GatherDbContext>().UseSqlServer(connection).Options);

    public async Task CreateDatabaseAsync()
    {
        await using var db = Context();
        await db.GetService<IRelationalDatabaseCreator>().CreateAsync();
        created = true;
        await db.Database.MigrateAsync();
    }

    public async Task DropDatabaseAsync()
    {
        if (!created) return;
        created = false;
        await using var db = Context();
        await db.Database.EnsureDeletedAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        // These win over the settings files and over the developer's own user secrets.
        foreach (var (name, value) in new Dictionary<string, string>
        {
            ["ConnectionStrings:Gather"] = connection, ["App:PublicOrigin"] = environment == "Development" ? "http://localhost" : "https://gather.example",
            ["Ai:Enabled"] = "false", ["Ai:Groq:ApiKey"] = "", ["Digest:Run"] = "false", ["MailQuota:Enabled"] = "false", ["Smtp:Enabled"] = "false",
            ["Smtp:Host"] = "mail.example", ["Smtp:Port"] = "587", ["Smtp:Username"] = "tests", ["Smtp:Password"] = "not-a-real-one", ["Smtp:From"] = "gather@example.test",
            ["AdminSeed:Email"] = Admin, ["AdminSeed:Password"] = Password, ["AdminSeed:FullName"] = "Test Admin", ["Demo:Password"] = Password
        }) builder.UseSetting(name, value);
        builder.ConfigureLogging(logging => logging.ClearProviders().AddProvider(Log));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>().AddSingleton<IEmailSender>(Mail);
            foreach (var worker in services.Where(service => service.ServiceType == typeof(IHostedService) &&
                service.ImplementationType?.Assembly == typeof(Program).Assembly).ToList()) services.Remove(worker);
        });
    }

    /// <summary>A visitor with their own cookies. Redirects are not followed, so a test sees each answer.</summary>
    public Visitor Visit(string origin = "http://localhost") =>
        new(CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri(origin) }));

    public async Task<Visitor> SignInAsync(string email)
    {
        var visitor = Visit();
        var answer = await visitor.SendFormAsync("/Account/Login", new() { ["Email"] = email, ["Password"] = Password });
        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        return visitor;
    }

    public async Task<T> DataAsync<T>(Func<GatherDbContext, Task<T>> read)
    {
        await using var scope = Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<GatherDbContext>());
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) DropDatabaseAsync().GetAwaiter().GetResult();
    }
}

/// <summary>A browser without a screen: it keeps cookies and sends the hidden form token, like a real page does.</summary>
public sealed partial class Visitor(HttpClient http)
{
    public Task<HttpResponseMessage> GetAsync(string address) => http.GetAsync(address);

    /// <summary>As when somebody types the address or opens it in a new tab.</summary>
    public Task<HttpResponseMessage> NavigateAsync(string address)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Add("Sec-Fetch-Mode", "navigate");
        return http.SendAsync(request);
    }

    public async Task<string> ReadAsync(string address)
    {
        var answer = await http.GetAsync(address);
        Assert.True(answer.StatusCode == HttpStatusCode.OK, $"{address} answered {(int)answer.StatusCode} {answer.Headers.Location}");
        return WebUtility.HtmlDecode(await answer.Content.ReadAsStringAsync());
    }

    public async Task<HttpResponseMessage> SendFormAsync(string page, Dictionary<string, string> fields, string? action = null)
    {
        var token = Token().Match(await ReadAsync(page));
        Assert.True(token.Success, $"{page} has no form token.");
        fields["__RequestVerificationToken"] = token.Groups[1].Value;
        return await http.PostAsync(action ?? page, new FormUrlEncodedContent(fields));
    }

    public Task<HttpResponseMessage> PostAsync(string address, HttpContent body) => http.PostAsync(address, body);

    public Task<HttpResponseMessage> PostWithoutTokenAsync(string address) => http.PostAsync(address, new FormUrlEncodedContent([]));

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex Token();
}

public sealed class MemoryMail : IEmailSender
{
    public ConcurrentQueue<(string To, string Subject, string Body)> Sent { get; } = new();
    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default)
    {
        Sent.Enqueue((to, subject, htmlBody));
        return Task.CompletedTask;
    }
}

public sealed class MemoryLog : ILoggerProvider
{
    public ConcurrentQueue<(string Category, LogLevel Level, string Text)> Lines { get; } = new();
    public ILogger CreateLogger(string categoryName) => new Writer(this, categoryName);
    public void Dispose() { }

    private sealed class Writer(MemoryLog log, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> format) =>
            log.Lines.Enqueue((category, level, format(state, error)));
    }
}

/// <summary>One started application with the example partners, shared by the tests that only read or use their own accounts.</summary>
public sealed class WebAppFixture : IAsyncLifetime
{
    public GatherWebApp App { get; } = new();

    public async Task InitializeAsync()
    {
        await App.CreateDatabaseAsync();
        var root = App.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        await DemoProviderImporter.RunAsync(App.Services, root);
        await DemoPartnerAccess.RunAsync(App.Services);
        await DemoDataSeeder.SeedAsync(App.Services, [DemoDataSeeder.Flag]);
    }

    public Task DisposeAsync() { App.Dispose(); return Task.CompletedTask; }
}
