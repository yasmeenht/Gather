using MasterpieceMVC.Middleware;
using static MasterpieceMVC.Tests.PlanningScenario;

namespace MasterpieceMVC.Tests;

/// <summary>The security header, and the markup it depends on.</summary>
public class SecurityHeadersTests
{
    [Fact]
    public void OnlyGatherMayRunScriptsAndOnlyTheConfiguredCallServerMayBeFramed()
    {
        var without = SecurityHeaders.Content(null, development: false);
        Assert.Contains("script-src 'self';", without);
        Assert.DoesNotContain("unsafe-eval", without);
        Assert.Contains("frame-src 'none'", without);
        Assert.DoesNotContain("localhost", without);
        Assert.Contains("camera=()", SecurityHeaders.Permissions(null));
        Assert.Contains("geolocation=(self)", SecurityHeaders.Permissions(null));        // "Use my location" on two pages

        var calls = new Uri("https://calls.example.org/");
        Assert.Contains("frame-src https://calls.example.org;", SecurityHeaders.Content(calls, false));
        Assert.Contains("camera=(self \"https://calls.example.org\")", SecurityHeaders.Permissions(calls));
    }

    /// <summary>The browser silently ignores such code, so a page would lose a button without any error in a test.</summary>
    [Fact]
    public void NoViewContainsCodeTheHeaderWouldBlock()
    {
        var project = Path.GetDirectoryName(FindWebRoot())!;
        var views = Directory.EnumerateFiles(Path.Combine(project, "Views"), "*.cshtml", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(Path.Combine(project, "Areas"), "*.cshtml", SearchOption.AllDirectories));
        var blocked = views.Where(file => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(file),
            """\son[a-z]+\s*=\s*["']|href\s*=\s*["']javascript:|<script(?![^>]*\s(?:src=|type="application/json"))[^>]*>|fonts\.googleapis""")).Select(Path.GetFileName);
        Assert.Empty(blocked);
    }
}
