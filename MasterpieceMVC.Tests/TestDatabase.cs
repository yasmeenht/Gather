using Microsoft.Data.SqlClient;

namespace MasterpieceMVC.Tests;

/// <summary>
/// Where the tests with a real SQL Server make their temporary databases. Never read from appsettings or user secrets.
/// Normal: LocalDB, the instance in GATHER_TEST_LOCALDB_INSTANCE or MSSQLLocalDB. On GitHub: the server in GATHER_TEST_SQLSERVER.
/// </summary>
internal static class TestDatabase
{
    public static string NewConnection()
    {
        var connection = new SqlConnectionStringBuilder(Server()) { InitialCatalog = $"Gather_Tests_{Guid.NewGuid():N}", TrustServerCertificate = true };
        return connection.ConnectionString;
    }

    private static string Server()
    {
        if (Environment.GetEnvironmentVariable("GATHER_TEST_SQLSERVER") is { Length: > 0 } server) return server;
        var instance = Environment.GetEnvironmentVariable("GATHER_TEST_LOCALDB_INSTANCE") ?? "MSSQLLocalDB";
        if (instance.Length is 0 or > 64 || !instance.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'))
            throw new InvalidOperationException("Expected a LocalDB instance name.");
        return $@"Server=(localdb)\{instance};Integrated Security=True";
    }
}
