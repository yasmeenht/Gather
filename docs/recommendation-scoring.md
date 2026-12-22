# How the top 3 is calculated

Code: `CandidateService` (filter), `RuleScorer` (points), `RoomMaxima` (weights), `AiRanker` / `RuleRanker`
(final maximums and order), `RecommendationService` (save). Play with the numbers in [scoring-flow.html](scoring-flow.html).

> Since 22 Dec 2026 (Codex `98ffffc`) C# gives every point and decides the order. Results saved before that keep their old
> numbers and their old wording: see [Older saved results](#older-saved-results).

## Step 1: remove what cannot work

An option is removed when any of these is true:

- the partner is not public (approved, published, active subscription);
- it is the wrong type, or the group is too small or too large;
- the price per person, **including any required fee**, is above the **lowest budget** in the group. This is a strict limit;
- a member gave a starting point and a distance in km, and the place is further away in a **straight line**. A place without map
  coordinates cannot be checked, so it stays, without a distance;
- a restaurant or activity is in another city than the room (trips use the region instead);
- there is no day in the room's dates when **everyone** is free for the whole visit while it is open;
- it lacks a dietary need that **any** member chose.

A visit counts as 2 hours for a restaurant, the session's own length for an activity, and 4 or 8 hours for a trip.
A restaurant's price is the average of its visible, available dishes. Travel time is never measured.
Without a starting point nobody's distance filters anything. The imported demo places have no coordinates.

## Step 2: give points (0 to 100)

Everyone starts with **5 base points**. Six checks share the other **95**:

| Check | Normal maximum | Share of the maximum earned |
|---|---|---|
| Dates | 20 | all or nothing |
| Hours | 20 | members free for the whole visit ÷ members |
| Budget | 15 | see below; the member with the smallest budget decides |
| City | 15 | 0 in another city. Otherwise the members whose preferred area is the place's area ÷ members who gave one; everything when nobody did |
| Interests | 15 | members with at least one matching interest ÷ members |
| Setting | 10 | members whose indoor/outdoor wish fits ÷ members |

Someone who gave no interest or setting counts as happy.

**Budget.** With `used = price ÷ budget`, the share is `1 − 0.6 × used`: free earns 100%, exactly the budget earns 40%, above it 0
(step 1 has already removed those places).

**Area.** "Downtown" and "Downtown Amman" count as the same area. The known pairs are in `Geography.AreaAliases`; any other spelling must match exactly.

**Trips** compare regions instead of areas: the members whose region (north, central, south) is the place's region ÷ members who chose one.

### Worked example

Three friends, smallest budget 20 JD. A café costs 10 JD, everyone is free, it is in the right city, two of
three like the food, and all three are happy with the setting.

| Check | Calculation | Points |
|---|---|---|
| Base | | 5 |
| Dates | 20 × 1 | 20 |
| Hours | 20 × 1 | 20 |
| Budget | 15 × (1 − 0.6 × 0.5) = 15 × 0.7 = 10.5 | 11 |
| City | 15 × 1 | 15 |
| Interests | 15 × ⅔ | 10 |
| Setting | 10 × 1 | 10 |
| **Total** | | **91** |

(.5 is rounded up.)

## Step 3: wishes move the maximums

If a member writes a wish, `WishReader` turns it into labels such as `budget: high`. `RoomMaxima` then moves points
between the checks: `high` adds 10 and `medium` adds 5, but one member can add at most 10 in total; "don't care"
removes up to 5 per check and 10 in total. Every maximum stays between 5 and 35, and the six always add up to 95. A wish never adds or removes a place.

## Step 4: may the AI adjust the maximums?

Only if at least one member wrote a wish. `AiRanker` then sends the six maximums of this room and the wish sentences (no
names, places, prices or scores) and asks for six new maximums. C# accepts them only if:

- the answer contains the six maximums and nothing else, each once and a whole number;
- each is between 5 and 35, and at most 5 away from the room's maximum;
- they add up to 95.

Otherwise C# tries the backup model, and after that keeps the maximums from step 3. The AI cannot choose a place, give
points, write a reason or change the order.

## Step 4b: score all places and order them

`RuleRanker` scores **every** place left after step 1 with the final maximums, using the same calculation for all, and keeps the
first three. So a place that was ninth before the adjustment can still win.

Order: **highest score, then earliest date, then earliest time, then name A to Z.** The percentages on the page therefore never
go up from one option to the next.

**Example.** The normal maximums are interests 15 and setting 10, and the AI moves 5 points between them: interests 10, setting 15.
An indoor place that fits everyone's interests but nobody's setting falls from 81 to 76. An outdoor place that fits everyone's setting but
nobody's interests rises from 78 to 83 and moves to first. (Test: `AFormerNinthPlaceOptionWinsAfterTheSameWeightChangeForEveryone`.)

| What | Decided by |
|---|---|
| Which places are possible, their points and their order | C# |
| How much each part counts | C# from the wishes; the AI may move each part by up to 5 |

## What the group sees: the order, not the points

The points are saved in the database, but **the planning pages never show them and the top 3 answer does not contain them**. A score depends on the smallest budget and on
private answers, so in a small group it could reveal them. The page shows instead:

- the order (1st, 2nd, 3rd match);
- what C# saved about the match (`why`): a shared time was available for the full visit, and whether the price has changed since;
- facts everybody may know: the price, the day and time, the area and the price order of the options;
- a side-by-side table of these facts;
- "Why these": the rules came first, then the order, then your vote;
- one badge:

| Badge | Meaning |
|---|---|
| Ranked by Gather's rules | No AI answer was used: nobody wrote a wish, or the AI was off or unavailable |
| Ranked with AI help | The AI answered. In a new top 3 C# still gives every point; in results from before 22 Dec 2026 the AI gave them |

Saved results are never recalculated. If a price changes later, the saved price stays and the page adds today's price beside it.

## Step 5: save once

Before saving, C# locks the room, searches again, and refuses if an option changed meanwhile. After that the top 3
never changes for this room. If a saved option later stops fitting (price, availability, closed), it stays in the list marked
"No longer available" and cannot win or be locked; the manager can restart the vote with the others.

## Fairness note (manager only)

For each option and member C# measures four yes/no checks: free then, within **their own** budget, an interest, their setting. The result is
saved but **never sent to the page**, because it includes private budgets. Before the vote the manager reads one neutral sentence instead, such as
"Compare the options together and give everyone a chance to raise a concern before voting". No name, no AI.

## Check it yourself

1. Open [scoring-flow.html](scoring-flow.html) and move the sliders.
2. In the database: `SELECT title, match_score, rule_scores FROM recommendations WHERE room_id = …` shows the six parts of a saved result.
