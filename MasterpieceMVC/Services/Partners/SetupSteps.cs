namespace MasterpieceMVC.Services.Partners;

public sealed record SetupStep(string Title, string Text, string Section);

/// <summary>The five steps an approved partner takes before the workspace opens.</summary>
public static class SetupSteps
{
    public static IReadOnlyList<SetupStep> For(string type) =>
    [
        new("Introduce yourself", "Start with the story people will see on your card.", "intro"),
        type switch
        {
            "events" => new("Occasions", "Choose the occasions you plan.", "details"),
            "guide" => new("Languages and experience", "Tell travelers which languages you guide in.", "details"),
            _ => new("Set the practical details", "Choose your group sizes and opening hours.", "details")
        },
        new("Add your photos", "Choose at least three photos or Gather scenes. Set your favourite as the cover.", "gallery"),
        type switch
        {
            "restaurant" => new("Build your menu", "Add your first menu item. You will need 5 dishes before you can publish.", "menu"),
            "activity" => new("Describe your activities", "Describe what people can do, how pricing works, and whether booking is needed.", "activities"),
            "guide" => new("Create your first tour", "Choose the places, the length and the price. Groups see the full price before they vote.", "tours"),
            _ => new("Your planning service", "Tell groups where you work, what you help with and how you quote.", "services")
        },
        new("Review your listing", "Check your details and see what’s needed before publishing.", "review")
    ];
}
