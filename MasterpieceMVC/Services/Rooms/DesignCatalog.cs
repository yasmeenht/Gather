using System.Text.Json;
using MasterpieceMVC.Models.ViewModels.Shared;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>Gather types and photo keys from wwwroot/design-data.json, read once when the site starts.</summary>
public class DesignCatalog
{
    private readonly Dictionary<string, GatherTypeInfo> _types;
    private readonly Dictionary<string, string[]> _photos;

    public DesignCatalog(IWebHostEnvironment environment)
    {
        var json = File.ReadAllText(Path.Combine(environment.WebRootPath, "design-data.json"));
        var data = JsonSerializer.Deserialize<DesignFile>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        _types = data.Types;
        _photos = data.Photos;
    }

    /// <summary>Label, icon and photo of a room type. An unknown type looks like "other".</summary>
    public GatherTypeInfo Type(string key) => _types.GetValueOrDefault(key) ?? _types["other"];

    /// <summary>The colours and the drawing behind a photo.</summary>
    public PhotoLook Look(string? key)
    {
        var photo = _photos.GetValueOrDefault(key ?? "") ?? _photos["hike1"];
        return new PhotoLook(photo[0], photo[1], photo[2], photo[3]);
    }

    /// <summary>The room types in the order of design-data.json.</summary>
    public IReadOnlyDictionary<string, GatherTypeInfo> Types => _types;

    /// <summary>The photo of a key from this site's own files.</summary>
    public PhotoViewModel LocalPhoto(string key)
    {
        var look = Look(key);
        var url = key == "sunset" ? "/assets/img/sunset.jpg" : $"/assets/img/providers/{key}.jpg";
        return new PhotoViewModel(url, look.Scene, look.From, look.To);
    }

    /// <summary>A stock photo in the wanted width, with the drawing that shows while it loads.</summary>
    public PhotoViewModel Photo(string key, int width)
    {
        var look = Look(key);
        var url = $"https://images.unsplash.com/photo-{look.UnsplashId}?auto=format&fit=crop&w={width}&q=70";
        return new PhotoViewModel(url, look.Scene, look.From, look.To);
    }

    private sealed record DesignFile(Dictionary<string, GatherTypeInfo> Types, Dictionary<string, string[]> Photos);
}

/// <summary>Ic is the icon name and Ph the photo key, as in design-data.json.</summary>
public record GatherTypeInfo(string Label, string Short, string Ic, string Ph, string Blurb, string Color);

public record PhotoLook(string UnsplashId, string Scene, string From, string To);
