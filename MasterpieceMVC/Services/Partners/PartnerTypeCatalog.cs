namespace MasterpieceMVC.Services.Partners;

/// <summary>A question of the application's "Details" step. Multi: more than one answer is allowed.</summary>
public sealed record PartnerQuestion(string Key, string Label, bool Multi, string[] Options)
{
    /// <summary>The applicant may add an own answer to these questions.</summary>
    public bool AllowsOwnAnswer => Key is "cuisine" or "category" or "languages" or "eventTypes";
}

/// <summary>A document or a line of text Gather checks before it approves a partner.</summary>
public sealed record PartnerProofField(string Key, string Label, bool IsDocument, string Placeholder = "");

public sealed record PartnerTypeInfo(string Id, string Name, string Short, string Color, string Color2, string Art, string Hand,
    string Blurb, string[] Perks, PartnerQuestion[] Questions, PartnerProofField[] Proofs)
{
    public string Style => $"--tc:{Color};--tc2:{Color2}";
}

/// <summary>The four kinds of partner: their texts, colours, application questions and requested proofs.</summary>
public static class PartnerTypeCatalog
{
    public static readonly IReadOnlyList<PartnerTypeInfo> All =
    [
        new("restaurant", "Restaurant Owner", "Restaurant", "#C43E22", "#FFB199", "picnic", "fill the table",
            "Be the table a hungry group votes for.",
            ["Menu and group dining offers", "Featured as a “best match” for food plans", "Inquiries straight from planning rooms"],
            [
                new("cuisine", "What do you serve?", true, ["Levantine", "Italian", "Burgers", "Seafood", "Café & desserts", "Grill"]),
                new("dietary", "Dietary options you can accommodate", true, ["Vegetarian options", "Vegan", "Gluten-free", "Allergy requests"]),
                new("atmosphere", "Atmosphere", true, ["Quiet", "Lively", "Rooftop", "Garden"]),
                new("environment", "Seating", true, ["Indoor", "Outdoor"]),
                new("price", "Price range", false, ["$ · under 8 JD", "$$ · 8–18 JD", "$$$ · 18 JD+"])
            ],
            [new("registration", "Commercial registration", true), new("permit", "Health permit", true)]),
        new("activity", "Activity Provider", "Activity", "#3347FF", "#8E9BFF", "games", "make it a night",
            "Help groups discover what they can do at your place.",
            ["Activity details and flexible booking options", "Group packages and offers", "Participation requests from friend groups"],
            [
                new("category", "What kind of activity?", false, ["Padel", "Football", "Basketball", "Tennis", "Bowling", "Escape rooms",
                    "Board games", "Workshops", "Hiking", "Cycling", "Climbing", "Water activities", "Music & entertainment"]),
                new("environment", "Setting", true, ["Indoor", "Outdoor"]),
                new("intensity", "Intensity", true, ["Chill", "Moderate", "Intense"]),
                new("groupSize", "Biggest group you can host", false, ["Up to 6", "7–15", "16+"])
            ],
            [new("license", "Business license", true), new("insurance", "Proof of insurance", true)]),
        new("guide", "Tour Guide", "Tour guide", "#267A58", "#9BE3C4", "castle", "show them around",
            "Help groups explore the places in their plan.",
            ["Guiding services for a group’s chosen itinerary", "Licensed-guide badge on every card", "Trip requests with dates and languages"],
            [new("languages", "Languages you guide in", true, ["Arabic", "English", "French", "German", "Spanish", "Russian"])],
            [new("license", "Tourism license", true), new("authority", "Issuing authority", false, "e.g. Ministry of Tourism")]),
        new("events", "Event Organizer", "Event organizer", "#6656D6", "#C9C2FF", "friends", "make it a moment",
            "Plan the birthdays and graduations groups dream up.",
            ["Event packages and a portfolio gallery", "Custom requests with budget and guest count", "Quotations you build and send"],
            [new("eventTypes", "Events you plan", true, ["Birthday", "Graduation", "Wedding", "Engagement", "Family gathering", "Study session", "Other celebration"])],
            [new("registration", "Business registration", true), new("portfolio", "Portfolio link", false, "instagram.com/yourstudio")])
    ];

    public static PartnerTypeInfo? Find(string? id) => All.FirstOrDefault(type => type.Id == id);
}
