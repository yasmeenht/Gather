namespace MasterpieceMVC.Data.Seeding;

/// <summary>Invented names and sentences for the example history.</summary>
internal static class DemoWords
{
    public const int People = 170;
    private static readonly string[] First =
        ["Yara", "Omar", "Dana", "Khaled", "Noor", "Tareq", "Salma", "Zaid", "Rania", "Faris", "Leen", "Hamza", "Maya", "Yousef", "Tala",
         "Karim", "Jude", "Samer", "Hala", "Bashar", "Nadine", "Anas", "Reem", "Laith", "Farah", "Saif", "Ruba", "Majd", "Sireen", "Adam"];
    private static readonly string[] Last = ["Haddad", "Mansour", "Qasem", "Saleh", "Darwish", "Nimri", "Odeh", "Shami", "Awad", "Khoury", "Zureikat"];

    /// <summary>30 first names and 11 last names have no common factor, so no pair comes back within 330 people.</summary>
    public static (string First, string Last) Person(int index) => (First[index % First.Length], Last[index % Last.Length]);

    public static readonly string[] Lunches = ["Lunch after exams", "Team lunch", "Late brunch", "Family lunch with {0}", "Lunch with the cousins", "Old friends, long table", "{0}'s birthday lunch"];
    public static readonly string[] Dinners =
        ["{0}'s birthday dinner", "Dinner after work", "Old friends, long table", "Cousins' dinner", "Farewell dinner for {0}", "New job dinner", "Book club supper", "Dinner before the film",
         "Mezze night", "University friends"];
    public static readonly string[] Fun =
        ["Something new on Friday", "{0}'s birthday plan", "Team afternoon", "No phones evening", "Rainy day plan", "Friday with the cousins", "Office night out", "{0} picks the game",
         "Try it once", "After work plan", "Weekend energy", "Friends from school", "A slow Saturday", "Winner buys coffee"];
    public static readonly string[] Trips =
        ["Day trip with {0}", "Castles and coffee", "Visitors from abroad", "Weekend up north", "Long weekend walk", "Family day out", "Old stones, new shoes", "Exchange students' tour",
         "A day away from Amman", "Photo walk", "{0} has never been there", "Spring outing"];
    public static readonly string[] Notes =
        ["One of us uses a walking stick, so few stairs please.", "Two people do not eat meat.", "We may be ten minutes late because of traffic.", "It is a surprise, please do not call the group.",
         "Could we have a quiet corner?", "First time for all of us.", "We come by two cars. Is there parking?", "One of us is allergic to nuts.", "We would like to pay together."];
    public static readonly (string Ask, string Answer)[] Talk =
        [("Is there parking close by?", "Yes, there is a car park two minutes away."), ("Can we bring a small cake?", "Of course. We keep it cold for you."),
         ("Could we come fifteen minutes earlier?", "That works. We will be ready."), ("Is it fine if one person joins later?", "No problem, just tell them your group name."),
         ("Do you have something for a child of six?", "Yes, we do. Tell us when you arrive."), ("What should we bring with us?", "Comfortable shoes and good mood. We have the rest."),
         ("Can we pay separately?", "Yes, each of you can pay alone."), ("Thank you for the quick answer!", "With pleasure. See you soon.")];
    public static readonly string[] Welcome = ["We look forward to seeing you.", "Your place is ready. See you soon!", "Confirmed. Write here if anything changes.", "Lovely group size, we have kept a good spot for you."];
    public static readonly string[] Declined = ["We already have a large group at that time. The day after would work.", "Sorry, we are full on this day.", "A member of our team is away that day.", "We close earlier that evening for maintenance."];
    public static readonly string[] Cancelled = ["We have a water problem and must close that day. We are very sorry.", "Our host is ill, and we cannot replace them in time.", "The weather warning makes this unsafe, so we cancel early.", "The electricity company works in our street that day."];
    public static readonly string[] WalkIns = ["Phone booking, Samir", "Hotel guests", "Walk-in family", "School friends", "Instagram booking", "Regulars", "Phone booking, Mona", "Two tourists", "Birthday family"];
    public static readonly (string Occasion, string Name)[] Events =
        [("Birthday", "{0} turns thirty"), ("Birthday", "A garden birthday for {0}"), ("Graduation", "{0}'s graduation"), ("Graduation", "Class of 2026"), ("Family gathering", "Family reunion"),
         ("Engagement", "{0}'s engagement"), ("Wedding", "A small wedding"), ("Family gathering", "Grandparents' anniversary"), ("Birthday", "First birthday party"), ("Other celebration", "Opening day of our shop")];
    public static readonly string[] EventNotes = ["We like soft colours and nothing too loud.", "Half of the guests are children.", "The garden has two power sockets.", "Please keep it simple and warm.", "We bring the cake ourselves.", "Music only until ten."];
    public static readonly string[] OrganiserNotes = ["A first idea that fits your guests.", "We added what you asked for.", "This keeps you close to your budget.", "We can still change the colours later."];
    public static readonly string[] CustomerNotes = ["Fewer flowers, please, and one more hour.", "Looks great. We took out what we do not need.", "Can we stay a little lower?", "We changed the number of tables."];
    public static readonly string[] TooFar = ["We are already planning another event that day.", "This is more guests than we can serve well.", "Our team is on holiday that week."];
    public static readonly string[] Closures = ["Family holiday", "Kitchen repairs", "Team training", "Private event"];
    public static readonly (string Title, string Story)[] PastEvents =
        [("Garden birthday for sixty", "Long tables between the trees, warm lights and a dessert table that was empty by nine."),
         ("Graduation on a roof", "Forty friends, one stage and a photo wall with every name on it."),
         ("A quiet engagement", "White flowers, candles and live music for two families who met for the first time."),
         ("Reunion of three generations", "Round tables, old photos and enough space for the children to run.")];
}
