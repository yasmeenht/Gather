using System.Text.Json;
using MasterpieceMVC.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace MasterpieceMVC.Services.Partners;

/// <summary>Inspect or copy legacy photos using disposable SQL and filesystem copies. Runs before app startup.</summary>
internal static class LegacyHubPhotoCommand
{
    internal const string Flag = "--prepare-legacy-hub-photos";
    internal const string ConnectionVariable = "GATHER_LEGACY_PHOTO_COPY_DB";

    internal static async Task<int> RunAsync(string[] args, TextWriter output, TextWriter error,
        string? connection, CancellationToken token = default)
    {
        if (args.Length is < 2 or > 3 || (args.Length == 3 && args[2] != "--copy"))
        {
            await error.WriteLineAsync($"Usage: {Flag} <staging-directory> [--copy]");
            return 1;
        }

        if (!IsDisposableLocalDb(connection))
        {
            await error.WriteLineAsync($"Set {ConnectionVariable} to a separate LocalDB copy named Gather_Tests_<32-character GUID>.");
            return 1;
        }

        try
        {
            var root = Path.GetFullPath(args[1]);
            await using var db = new GatherDbContext(new DbContextOptionsBuilder<GatherDbContext>()
                .UseSqlServer(connection).Options);
            var results = await LegacyHubPhotos.PrepareAsync(db, Path.Combine(root, "legacy-hub"),
                Path.Combine(root, "protected-hub"), args.Length == 3, token);
            await output.WriteLineAsync(JsonSerializer.Serialize(results, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
            return results.Any(row => row.Status == "conflict") ? 2 : 0;
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException or SqlException)
        {
            await error.WriteLineAsync("The staging directories or disposable database could not be read. Review the inputs and any partial copies.");
            return 1;
        }
    }

    private static bool IsDisposableLocalDb(string? connection)
    {
        if (string.IsNullOrWhiteSpace(connection)) return false;
        try
        {
            var settings = new SqlConnectionStringBuilder(connection);
            const string prefix = "Gather_Tests_";
            var localDb = "(localdb)" + Path.DirectorySeparatorChar;
            if (!settings.DataSource.StartsWith(localDb, StringComparison.OrdinalIgnoreCase) ||
                !settings.InitialCatalog.StartsWith(prefix, StringComparison.Ordinal) ||
                !settings.IntegratedSecurity || settings.AttachDBFilename.Length != 0)
                return false;

            var instance = settings.DataSource[localDb.Length..];
            return instance.Length > 0 && instance.All(c => char.IsAsciiLetterOrDigit(c) || c == '_') &&
                Guid.TryParseExact(settings.InitialCatalog[prefix.Length..], "N", out _);
        }
        catch (ArgumentException) { return false; }
    }
}
