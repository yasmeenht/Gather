using MasterpieceMVC.Models.Dtos.Rooms;
using MasterpieceMVC.Models.ViewModels.Preferences;
using MasterpieceMVC.Services.Matching;
using MasterpieceMVC.Services.Partners;

namespace MasterpieceMVC.Services.Rooms;

/// <summary>Fills the preferences page. Reading and saving the answers stays in PreferenceService.</summary>
public class PreferencesPageService(PreferenceService preferences, ReplanService replan, DesignCatalog design, ProviderDetailsService providers)
{
    private static readonly MapArea[] AmmanAreas =
    [
        new("Anywhere in Amman", 44, 86), new("Jabal Amman", 48, 42), new("Abdoun", 28, 60), new("Downtown", 64, 64),
        new("Jabal Weibdeh", 62, 30), new("Sweifieh", 18, 76), new("Khalda", 16, 28)
    ];

    private static readonly MapArea[] TripAreas =
    [
        new("Anywhere in Jordan", 45, 48), new("North Jordan", 30, 22), new("Central Jordan", 48, 50), new("South Jordan", 60, 82)
    ];

    /// <summary>The page with my saved answers. Null when I'm not a joined member.</summary>
    public async Task<PreferencesPageViewModel?> PageAsync(RoomDto room, int userId, CancellationToken token)
    {
        var roomId = int.Parse(room.Id);
        var saved = await preferences.GetAsync(roomId, userId, token);
        if (saved is null) return null;

        var mine = saved.Mine;
        var submitted = mine?.Submitted == true;
        var model = new PreferencesPageViewModel
        {
            RoomId = roomId,
            RoomName = room.Name,
            GatherType = room.Type,
            TypeName = design.Type(room.Type).Short,
            StartDate = room.StartDate,
            EndDate = room.EndDate,
            Submitted = submitted,
            Locked = submitted || room.Stage is not ("setup" or "prefs"),
            Questions = Questions(room.Type, saved),
            Areas = Areas(room),
            Wishes = Wishes(room.Type, saved),
            Others = room.Members.Where(member => member.Joined && member.Id != "me")
                .Select(member => new GroupMember(member.Name, member.Name.Length > 0 ? member.Name[..1] : "?", member.Prefs)).ToList()
        };

        if (!model.Locked && mine is not null) model.Earlier = (await replan.ReplacedAsync(roomId, userId, token))?.Name;

        // A trip starts at the room's region.
        if (model.IsTrip) model.Area = room.Region switch { "north" => "North Jordan", "central" => "Central Jordan", "south" => "South Jordan", _ => "" };
        if (mine is not null)
        {
            model.Days = mine.Av.Select(day => new FreeDay(DateOnly.Parse(day.Key), day.Value[0], day.Value[1])).OrderBy(day => day.Date).ToList();
            model.Budget = mine.Budget;
            if (!string.IsNullOrEmpty(mine.Area)) model.Area = mine.Area;
            model.MaxDistance = mine.Radius;
            model.OriginLatitude = mine.OriginLatitude;
            model.OriginLongitude = mine.OriginLongitude;
            model.Wish = mine.Wish ?? "";
            model.NeedsStepFree = mine.NeedsStepFree;
            model.Matters = mine.Matters.ToList();
        }
        // An area this city doesn't offer becomes "no preference". Submitted answers are shown exactly as they were saved.
        if (!model.Locked && model.Areas.All(area => area.Name != model.Area)) model.Area = "";
        if (!model.Locked && model.IsTrip) model.Guides = await providers.GuidesAsync(roomId, null, null, null, null, token);
        return model;
    }

    /// <summary>True when everybody was invited, joined and submitted.</summary>
    public async Task<bool> EverybodyDoneAsync(int roomId, int userId, CancellationToken token) =>
        (await preferences.GetAsync(roomId, userId, token))?.Progress is { PendingInvites: 0 } progress && progress.Submitted >= progress.Joined;

    /// <summary>The attributes of this kind of Gather, in the groups of the catalogue, with what I want and avoid.</summary>
    private static List<WishGroupViewModel> Wishes(string gatherType, PreferencesPayloadDto saved) =>
        WishCatalogue.For(gatherType).Select(group => new WishGroupViewModel(group.Title, saved.Traits.Where(trait => trait.Kind == group.Kind)
            .Select(trait => new WishTraitViewModel(trait.Id, trait.Name,
                saved.Mine?.Wants.Contains(trait.Id) == true ? "want" : saved.Mine?.Avoids.Contains(trait.Id) == true ? "avoid" : "",
                saved.Mine?.FromText.Contains(trait.Id) == true)).ToList())).ToList();

    private List<QuestionViewModel> Questions(string gatherType, PreferencesPayloadDto saved)
    {
        var questions = new List<QuestionViewModel>();
        foreach (var look in PreferenceQuestions.For(gatherType))
        {
            if (!saved.Options.TryGetValue(look.Key, out var options)) continue;
            var chosen = saved.Mine?.Sel.GetValueOrDefault(look.Key) ?? [];
            var question = new QuestionViewModel
            {
                Key = look.Key,
                Title = look.Title,
                Photos = look.Photos,
                AllowsMany = options[0].AllowsMany,
                Answers = options.Select(option => new AnswerViewModel
                {
                    Id = option.Id,
                    Label = option.Label,
                    Icon = look.LookOf(option.Label),
                    Photo = look.Photos ? design.LocalPhoto(look.LookOf(option.Label)) : null,
                    Chosen = chosen.Contains(option.Label)
                }).ToList()
            };
            // A skipped question stays empty. An empty answer never counts as a wish.
            questions.Add(question);
        }
        return questions;
    }

    /// <summary>Neighbourhoods are known only for Amman. Every other city gets "Anywhere in …" and the room's own area.</summary>
    private static List<MapArea> Areas(RoomDto room)
    {
        if (room.Type == "tourism") return [.. TripAreas];
        if (room.City == "Amman") return [.. AmmanAreas];
        var city = string.IsNullOrEmpty(room.City) ? "the city" : room.City;
        var area = (room.Area ?? "").Trim();
        List<MapArea> areas = [new("Anywhere in " + city, 50, 50)];
        if (area != "" && area != city) areas.Add(new(area, 50, 28));
        return areas;
    }
}
