using MasterpieceMVC.Helpers;
using MasterpieceMVC.Models.ViewModels.Providers;
using MasterpieceMVC.Models.ViewModels.Shared;
using MasterpieceMVC.Services.Rooms;

namespace MasterpieceMVC.Models.ViewModels.Preferences;

/// <summary>The preferences page: my answers in six steps, or the read-only summary after I submitted.</summary>
public class PreferencesPageViewModel
{
    public const int MinBudget = 5, MaxBudget = 60;

    public required int RoomId { get; init; }
    /// <summary>The cancelled Gather these answers were copied from, while they are still a draft.</summary>
    public string? Earlier { get; set; }
    public required string RoomName { get; init; }
    public required string GatherType { get; init; }
    public required string TypeName { get; init; }
    public required DateOnly StartDate { get; init; }
    public required DateOnly EndDate { get; init; }

    /// <summary>1–6.</summary>
    public int Step { get; set; }

    /// <summary>True when the person went back: the page then slides in from the other side.</summary>
    public bool GoingBack { get; set; }

    public bool Submitted { get; init; }

    /// <summary>Answers can change until I submit, and only while the room is collecting preferences.</summary>
    public required bool Locked { get; init; }

    public List<FreeDay> Days { get; set; } = [];

    /// <summary>A new answer starts in the middle of the slider.</summary>
    public decimal Budget { get; set; } = 33;

    public List<QuestionViewModel> Questions { get; init; } = [];

    /// <summary>The places on the drawn map. The first one means "no preference".</summary>
    public List<MapArea> Areas { get; init; } = [];
    public string Area { get; set; } = "";
    public MapArea ChosenArea => Areas.FirstOrDefault(area => area.Name == Area) ?? Areas[0];

    /// <summary>Kilometres, or minutes for a trip. Null = any distance.</summary>
    public int? MaxDistance { get; set; }
    public decimal? OriginLatitude { get; set; }
    public decimal? OriginLongitude { get; set; }

    public string Wish { get; set; } = "";

    /// <summary>What Gather can match, and what I said about it.</summary>
    public List<WishGroupViewModel> Wishes { get; init; } = [];
    public IEnumerable<WishTraitViewModel> Wants => Wishes.SelectMany(group => group.Traits).Where(trait => trait.State == "want");
    public IEnumerable<WishTraitViewModel> Avoids => Wishes.SelectMany(group => group.Traits).Where(trait => trait.State == "avoid");
    public List<string> Matters { get; set; } = [];
    public bool NeedsStepFree { get; set; }

    /// <summary>Set right after my text was read, so the page can say what happened.</summary>
    public WishReadingResult? JustRead { get; set; }
    /// <summary>The member's own words that Gather cannot compare.</summary>
    public string[] Unmatched { get; set; } = [];

    public List<GroupMember> Others { get; init; } = [];
    public GuideListViewModel? Guides { get; set; }

    public bool IsTrip => GatherType == "tourism";
    public (int Min, int Max, int Step) DistanceScale => IsTrip ? (30, 300, 15) : (2, 40, 1);
    public string BudgetText => PageText.Number(Budget);

    /// <summary>"Downtown · within 5 km"</summary>
    public string AreaSummary
    {
        get
        {
            var area = Area.Trim() != "" ? Area.Trim() : IsTrip ? "Anywhere in Jordan" : "No area preference";
            if (MaxDistance is null) return area;
            return area + (IsTrip ? $" · up to {TravelTime(MaxDistance.Value)} away" : $" · within {MaxDistance} km");
        }
    }

    /// <summary>90 → "1 h 30 min". preferences.js writes the same text while the slider moves.</summary>
    private static string TravelTime(int minutes) =>
        minutes % 60 == 0 ? $"{minutes / 60} h" : minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60} min";
}

public record WishGroupViewModel(string Title, List<WishTraitViewModel> Traits);

/// <summary>State is "want", "avoid" or empty. FromText: the AI read it in my own words.</summary>
public record WishTraitViewModel(int Id, string Name, string State, bool FromText);

public record FreeDay(DateOnly Date, int FromHour, int ToHour);

/// <summary>X and Y are percentages of the map's width and height.</summary>
public record MapArea(string Name, int X, int Y);

public record GroupMember(string Name, string Initial, bool Answered);

public class QuestionViewModel
{
    public required string Key { get; init; }
    public required string Title { get; init; }
    public required bool Photos { get; init; }
    public required bool AllowsMany { get; init; }
    public required List<AnswerViewModel> Answers { get; init; }
    public string ChosenText(string separator) => string.Join(separator, Answers.Where(answer => answer.Chosen).Select(answer => answer.Label));
}

public class AnswerViewModel
{
    public required int Id { get; init; }
    public required string Label { get; init; }
    public string Icon { get; init; } = "";
    public PhotoViewModel? Photo { get; init; }
    public bool Chosen { get; set; }
}
