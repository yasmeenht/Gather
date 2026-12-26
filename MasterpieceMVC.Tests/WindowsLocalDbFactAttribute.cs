namespace MasterpieceMVC.Tests;

/// <summary>For a test of a tool that accepts LocalDB only. LocalDB exists on Windows, so the test is skipped on the GitHub server.</summary>
public sealed class WindowsLocalDbFactAttribute : FactAttribute
{
    public WindowsLocalDbFactAttribute()
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("GATHER_TEST_SQLSERVER") is { Length: > 0 })
            Skip = "This tool accepts LocalDB only, which exists on Windows.";
    }
}
