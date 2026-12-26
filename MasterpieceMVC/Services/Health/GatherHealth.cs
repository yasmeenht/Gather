using MasterpieceMVC.Data;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace MasterpieceMVC.Services.Health;

/// <summary>
/// Two questions a server or a monitor may ask, without signing in:
/// <c>/health/live</c> = does the program answer, <c>/health/ready</c> = can it do its work now.
/// The answer is one word. The reason goes only to the log, so a stranger learns nothing about the server.
/// </summary>
internal static class GatherHealth
{
    private const string Ready = "ready";

    public static void AddGatherHealth(this IServiceCollection services) => services.AddHealthChecks()
        .AddCheck<DatabaseCheck>("database", tags: [Ready], timeout: TimeSpan.FromSeconds(5))
        .AddCheck<PrivateFilesCheck>("private files", tags: [Ready], timeout: TimeSpan.FromSeconds(5));

    /// <summary>Early in the pipeline: a monitor calls by IP address, and maintenance mode is not a fault.</summary>
    public static void UseGatherHealth(this WebApplication app)
    {
        app.UseHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        app.UseHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains(Ready) });
    }
}

/// <summary>The database answers and has every migration this version needs.</summary>
internal sealed class DatabaseCheck(GatherDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken token = default)
    {
        if (!await db.Database.CanConnectAsync(token)) return HealthCheckResult.Unhealthy("The database does not answer.");
        var waiting = (await db.Database.GetPendingMigrationsAsync(token)).Count();
        return waiting == 0 ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy($"{waiting} database migration(s) are missing.");
    }
}

/// <summary>Photos and partner documents can be saved.</summary>
internal sealed class PrivateFilesCheck(IWebHostEnvironment environment) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken token = default)
    {
        try
        {
            var folder = Directory.CreateDirectory(Path.Combine(environment.ContentRootPath, "App_Data")).FullName;
            // The file disappears as soon as it is closed.
            await using var file = new FileStream(Path.Combine(folder, $".health-{Guid.NewGuid():N}"), FileMode.CreateNew,
                FileAccess.Write, FileShare.None, 16, FileOptions.DeleteOnClose);
            await file.WriteAsync(new byte[] { 1 }, token);
            return HealthCheckResult.Healthy();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return HealthCheckResult.Unhealthy("App_Data cannot be written.", error);
        }
    }
}
