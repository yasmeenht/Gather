namespace MasterpieceMVC.Services.Matching;

/// <summary>
/// One true fact about why a group is stuck. Numbers are C# values; Title/Text are the template wording.
/// Adds = how many more places would pass if this one thing changed (null when it cannot be counted).
/// </summary>
public sealed record ConflictFact(string Id, string Type, string Title, string Text, IReadOnlyList<int> Numbers, int? Adds);

/// <summary>C09: finds the conflicts in a candidate funnel. Pure, no database, never names a member.</summary>
public static class ConflictFinder
{
    public static IReadOnlyList<ConflictFact> Find(CandidateFunnel funnel)
    {
        var facts = new List<ConflictFact>();
        var group = funnel.Set.Group;
        if (group.Facts.MemberSlots.Count != group.GroupSize) return facts;

        bool shared = SharedAvailability.Intersect(group.Facts.MemberSlots)
            .Any(window => window.Date >= group.Facts.StartDate && window.Date <= group.Facts.EndDate);
        if (!shared)
            facts.Add(new ConflictFact("time", "noSharedTime", "No shared time is available",
                "Ask the group to agree on a new planning window before starting another Gather.", [], null));

        int count = funnel.Set.Candidates.Count;
        if (count == 0 && shared)
            facts.Add(new ConflictFact("requirements", "requirements", "Review the room requirements",
                "The current catalogue has no option that meets all the requirements. Agree on any changes together.", [], null));
        else if (count is > 0 and < 3)
            facts.Add(new ConflictFact("few", "fewCandidates", "There are fewer than three options",
                "Compare the available options together before voting.", [], null));

        return facts;
    }
}
