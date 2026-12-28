using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using MasterpieceMVC.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace MasterpieceMVC.Services.Ai;

/// <summary>The facts of a finished gathering, built by C#.</summary>
public sealed record RecapFacts(int AlbumId, string RoomName, string Place, DateOnly Date, IReadOnlyList<string> FirstNames,
    int PhotoCount, IReadOnlyList<string> Captions);

/// <summary>The recap of a gallery. Source is "ai" or "template".</summary>
public sealed record MemoryRecapDto(string Story, string Source);

/// <summary>
/// Q3: a short story of a completed gathering for its joined members. The AI gets only which facts exist and
/// writes with placeholders; names, the place, the date and captions are filled in by C# and never sent.
/// </summary>
public sealed partial class MemoryRecapWriter(GatherDbContext db, AiTextClient ai, IMemoryCache cache)
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");
    public const int StoryLimit = 400, MaxCaptions = 3;

    // Around the placeholders the story may use only PlainWording's words, so it cannot invent
    // weather, food, activities or feelings the album does not show.
    private static readonly string Instructions = $$"""
        Write a friendly two or three sentence memory of a group outing. Return only a JSON object: {"story":"..."}
        Use these placeholders instead of facts: {place}, {date}, {names}, {photos}, {captions}. Never write
        names, digits, dates, places or links yourself. The story must contain {place} and {names}. Use
        {captions} only when "hasCaptions" is true. At most 300 characters before the placeholders are filled.
        Apart from the placeholders, use only these words: {{PlainWording.ForPrompt}}.
        """;

    /// <summary>Null unless the user is a joined member of the album's completed room.</summary>
    public async Task<RecapFacts?> FactsAsync(int albumId, int userId, CancellationToken token = default)
    {
        var album = await db.Albums.AsNoTracking()
            .Where(a => a.Id == albumId && a.Room.Stage == "done" && a.Room.Moderation == "active" &&
                a.Room.RoomMembers.Any(m => m.UserId == userId && m.Status == "joined"))
            .Select(a => new
            {
                a.Room.Name,
                Plan = a.Room.Recommendations.Where(r => r.IsFinal).Select(r => new { r.Title, r.PlannedDate }).FirstOrDefault(),
                a.Room.CompletedAt, a.Room.StartDate, a.Room.GatherType,
                Names = a.Room.RoomMembers.Where(m => m.Status == "joined" && m.User != null).OrderBy(m => m.Id).Select(m => m.User!.FullName).ToList(),
                Photos = a.Photos.Where(p => p.RemovedAt == null).OrderBy(p => p.SortOrder).ThenBy(p => p.Id).Select(p => p.Caption).ToList()
            })
            .FirstOrDefaultAsync(token);
        if (album is null) return null;

        var date = album.Plan?.PlannedDate ?? (album.GatherType != "other" && album.CompletedAt is { } done ? DateOnly.FromDateTime(done) : album.StartDate);
        var firstNames = album.Names.Select(n => (n ?? "").Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault())
            .OfType<string>().Distinct().ToList();
        var captions = album.Photos.Select(c => c?.Trim()).OfType<string>()
            .Where(c => c.Length is > 0 and <= 60 && !IsFileName().IsMatch(c) && !AiResponseValidator.HasPrivateDetails(c)).Distinct().Take(MaxCaptions).ToList();
        return new RecapFacts(albumId, album.Name, album.Plan?.Title ?? album.Name, date, firstNames, album.Photos.Count, captions);
    }

    public async Task<MemoryRecapDto?> RecapAsync(int albumId, int userId, CancellationToken token = default)
    {
        var facts = await FactsAsync(albumId, userId, token);
        if (facts is null) return null;
        // A name change or a replacement member can leave the head count unchanged.
        var fingerprint = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(facts));
        var key = ("Gather.Recap", albumId, Convert.ToHexString(fingerprint));
        if (cache.TryGetValue<MemoryRecapDto>(key, out var cached) && cached is not null) return cached;
        var prompt = JsonSerializer.Serialize(new { hasCaptions = facts.Captions.Count > 0, people = facts.FirstNames.Count, hasPhotos = facts.PhotoCount > 0 });
        var recap = await ai.AskAsync(Instructions, prompt, reply => Accept(reply, facts), token, AiFeature.Recap) ?? Template(facts);
        return cache.Set(key, recap, TimeSpan.FromHours(1));
    }

    public static MemoryRecapDto Template(RecapFacts facts)
    {
        var v = Values(facts);
        var story = $"{v["{place}"]} on {v["{date}"]} with {v["{names}"]}.";
        if (facts.PhotoCount > 0) story += $" {v["{photos}"]} kept in this album";
        if (facts.Captions.Count > 0) story += $", including {v["{captions}"]}";
        if (facts.PhotoCount > 0) story += ".";
        return new MemoryRecapDto(Cut(story), "template");
    }

    /// <summary>Checks an AI reply and fills the placeholders. Null when any rule is broken.</summary>
    public static MemoryRecapDto? Accept(string reply, RecapFacts facts)
    {
        using var document = JsonDocument.Parse(reply);
        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            !document.RootElement.TryGetProperty("story", out var storyJson) || storyJson.ValueKind != JsonValueKind.String)
            return null;
        var story = storyJson.GetString()!.Trim();
        var values = Values(facts);
        var bare = Placeholder().Replace(story, "");
        if (story.Length is 0 or > 300 || !story.Contains("{place}") || !story.Contains("{names}") ||
            Digit().IsMatch(bare) || bare.Contains('{') || bare.Contains('}') || AiResponseValidator.HasPrivateDetails(bare) ||
            !PlainWording.UsesOnlyPlainWords(story) ||
            Placeholder().Matches(story).Any(m => !values.ContainsKey(m.Value)))
            return null;
        return new MemoryRecapDto(Cut(Placeholder().Replace(story, m => values[m.Value])), "ai");
    }

    private static Dictionary<string, string> Values(RecapFacts facts)
    {
        var names = facts.FirstNames.Count switch
        {
            0 => "the group",
            1 => facts.FirstNames[0],
            _ => string.Join(", ", facts.FirstNames.Take(facts.FirstNames.Count - 1)) + " and " + facts.FirstNames[^1]
        };
        var values = new Dictionary<string, string>
        {
            ["{place}"] = facts.Place,
            ["{date}"] = facts.Date.ToString("MMMM d, yyyy", En),
            ["{names}"] = names
        };
        if (facts.PhotoCount > 0) values["{photos}"] = facts.PhotoCount == 1 ? "1 photo" : $"{facts.PhotoCount} photos";
        if (facts.Captions.Count > 0) values["{captions}"] = string.Join(" and ", facts.Captions.Select(c => $"“{c}”"));
        return values;
    }

    private static string Cut(string value) => value.Length <= StoryLimit ? value : value[..(StoryLimit - 1)] + "…";

    [GeneratedRegex(@"\{[a-z]+\}")] private static partial Regex Placeholder();
    /// <summary>Older photos carry the name of their file as a caption. That is no description.</summary>
    [GeneratedRegex(@"\.(jpe?g|png|webp|heic|gif)$|^(img|dsc|pxl|screenshot|whatsapp image|photo)[ _-]?\d|^[\d _-]+$", RegexOptions.IgnoreCase)] private static partial Regex IsFileName();
    [GeneratedRegex(@"\d")] private static partial Regex Digit();
}
