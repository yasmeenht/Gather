using Microsoft.AspNetCore.Html;

namespace MasterpieceMVC.Helpers;

/// <summary>A small drawing for each kind of event service. It stands in when the organiser has no photo of an item.</summary>
public static class EventArt
{
    // f = filled with the colour of the category, w = white. Lines take the text colour (studio.css).
    private static readonly Dictionary<string, string> Drawings = new()
    {
        ["furniture"] = """<ellipse class="f" cx="32" cy="27" rx="20" ry="7"/><path d="M32 34v17M24 53h16"/><path class="w" d="M7 29v12h9M57 29v12h-9"/><path d="M7 41v11M16 41v11M48 41v11M57 41v11"/>""",
        ["chair"] = """<path class="f" d="M20 8h24l-2 25H22z"/><path d="M27 9l1 23M37 9l-1 23"/><path class="w" d="M16 33h32v8H16z"/><path d="M19 41l-3 16M45 41l3 16M27 41v9M37 41v9"/>""",
        ["decoration"] = """<path d="M6 16c17 13 35 13 52 0"/><path class="f" d="M12 20l2 16 9-11zM27 26l5 16 6-16z"/><path class="w" d="M42 25l8 11 3-16z"/><path d="M16 49l2 4M31 51v5M47 47l-2 5"/>""",
        ["flowers"] = """<path d="M32 58V36M32 50c-7 0-10-4-11-9M32 46c6 0 9-3 10-8"/><path class="f" d="M32 36c-9 0-14-6-13-15 4 0 7 2 8 4 0-5 2-9 5-12 3 3 5 7 5 12 1-2 4-4 8-4 1 9-4 15-13 15z"/><circle class="w" cx="18" cy="38" r="4"/><circle class="w" cx="45" cy="35" r="4"/>""",
        ["balloons"] = """<path d="M23 38c0 8 8 9 8 20M42 32c0 12-10 12-11 26"/><ellipse class="f" cx="22" cy="23" rx="12" ry="14"/><ellipse class="w" cx="43" cy="19" rx="10" ry="12"/><path d="M20 38l3-2 2 2M41 32l2-2 2 2"/><path d="M16 19c1-3 3-4 5-5"/>""",
        ["lighting"] = """<path d="M5 14c18 12 36 12 54 0M17 20v5M32 23v6M47 20v5"/><path class="f" d="M12 32a5 5 0 1110 0c0 4-3 5-5 9-2-4-5-5-5-9zM42 32a5 5 0 1110 0c0 4-3 5-5 9-2-4-5-5-5-9z"/><path class="w" d="M26 37a6 6 0 1112 0c0 5-4 7-6 12-2-5-6-7-6-12z"/>""",
        ["sound"] = """<rect class="f" x="10" y="8" width="26" height="48" rx="6"/><circle class="w" cx="23" cy="20" r="5"/><circle class="w" cx="23" cy="40" r="9"/><circle cx="23" cy="40" r="2.5"/><path d="M43 26c4 4 4 9 0 13M49 20c8 8 8 17 0 25"/>""",
        ["photography"] = """<path class="f" d="M8 22a5 5 0 015-5h8l4-7h14l4 7h8a5 5 0 015 5v25a5 5 0 01-5 5H13a5 5 0 01-5-5z"/><circle class="w" cx="32" cy="34" r="11"/><circle cx="32" cy="34" r="5"/><path d="M48 24h3"/>""",
        ["catering"] = """<path class="f" d="M10 42a22 22 0 0144 0z"/><path d="M5 42h54M32 20v-5"/><circle class="w" cx="32" cy="13" r="3"/><path class="w" d="M10 48h44l-4 6H14z"/><path d="M19 36c2-5 5-8 9-9"/>""",
        ["entertainment"] = """<path class="f" d="M8 14c8 3 16 3 24 0v18c0 9-5 14-12 16-7-2-12-7-12-16z"/><path class="w" d="M34 22c7 2 14 2 21-1v16c0 8-4 13-10 15-5-1-9-5-11-11"/><path d="M14 25h3M23 25h3M14 34c3 5 9 5 12 0M41 31h2M49 30h2M41 44c2-4 7-4 9 0"/>""",
        ["staff"] = """<circle class="w" cx="32" cy="17" r="9"/><path class="f" d="M12 56c0-14 8-22 20-22s20 8 20 22z"/><path class="w" d="M26 35l6 9 6-9"/><path d="M32 47v1M32 52v1M23 15c4-1 7-3 9-6"/>""",
        ["delivery"] = """<path class="f" d="M5 16h32v29H5z"/><path class="w" d="M37 25h11l10 11v9H37z"/><circle class="w" cx="17" cy="48" r="6"/><circle class="w" cx="47" cy="48" r="6"/><path d="M45 25v10h12M13 24h16"/>""",
        ["other"] = """<path class="f" d="M32 7l6.5 16.5L56 25 42.500 36.500 47 54 32 44 17 54l4.500-17.500L8 25l17.500-1.500z"/><path class="w" d="M32 21l3 7 7 .5-5.500 4.500 2 7.500-6.500-4.500"/>""",
        ["package"] = """<path class="f" d="M9 27h46v29H9z"/><path class="w" d="M6 17h52v11H6z"/><path d="M32 17v39M32 17c-5-11-17-10-14-3 2 4 9 3 14 3 5 0 12 1 14-3 3-7-9-8-14 3z"/>"""
    };

    /// <summary>Tables and chairs share a category, but a chair should not look like a table.</summary>
    public static IHtmlContent Draw(string category, string name = "")
    {
        var key = category == "furniture" && name.Contains("chair", StringComparison.OrdinalIgnoreCase) ? "chair" : category;
        return new HtmlString($"""<svg class="eArt" viewBox="0 0 64 64" aria-hidden="true">{Drawings.GetValueOrDefault(key, Drawings["other"])}</svg>""");
    }
}
