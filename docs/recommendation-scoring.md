# How the top 3 is calculated

Code: `CandidateService` (filter), `RuleScorer` (points), `RoomMaxima` (weights), `AiRanker` / `RuleRanker`
(order), `RecommendationService` (save). Play with the numbers in [scoring-flow.html](scoring-flow.html).

> This page describes the code on this branch. Codex is preparing a safer scoring step on another branch. Step 4
> must be rewritten when that is merged, not before.

## Step 1: remove what cannot work

An option is removed when any of these is true:

- the partner is not public (approved, published, active subscription);
- it is the wrong type, or the group is too small or too large;
- the price is more than **1.5 × the lowest budget** in the group;
- a restaurant or activity is in another city than the room (trips use the region instead);
- there is no day in the room's dates when **everyone** is free for the whole visit while it is open;
- it lacks a dietary need that **any** member chose.

A visit counts as 2 hours for a restaurant, the session's own length for an activity, and 4 or 8 hours for a trip.
A restaurant's price is the average of its visible, available dishes. Gather does not measure distance or travel time.

## Step 2: give points (0 to 100)

Everyone starts with **5 base points**. Six checks share the other **95**:

| Check | Normal maximum | Share of the maximum earned |
|---|---|---|
| Dates | 20 | all or nothing |
| Hours | 20 | members free for the whole visit ÷ members |
| Budget | 15 | see below; the member with the smallest budget decides |
| City | 15 | all or nothing |
| Interests | 15 | members with at least one matching interest ÷ members |
| Setting | 10 | members whose indoor/outdoor wish fits ÷ members |

Someone who gave no interest or setting counts as happy.

**Budget.** With `used = price ÷ budget`:

- up to the budget: `1 − 0.6 × used` → free earns 100%, exactly the budget earns 40%;
- above it: falls from 40% to 0% at 50% over.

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

## Step 4: order the best eight

C# sorts by score and keeps the best **eight**.

- **Rules (`ranked_by = rules`)**: the first three are used.
- **AI (`ranked_by = groq`)**: the model picks and orders up to three of those eight **and gives the points for each
  check itself**. It may move each maximum by at most 5. C# rejects the whole answer if an id was not sent, a part is above
  its maximum, or the maximums do not add up to 95. C# adds up the total.

So, precisely:

| Shown on the page | Rule ranking | AI ranking |
|---|---|---|
| Which places are possible | C# | C# |
| Order of the three | C# | AI |
| Match percentage | C# | AI's points, checked and added by C# |
| Short reasons | C# | **C#** (the AI's reasons are not shown) |
| Price, date, city | C# | C# |

Both sets of points are saved, so "Why these options" can show where they differ.

## Step 5: save once

Before saving, C# locks the room, searches again, and refuses if an option changed meanwhile. After that the top 3
never changes for this room.

## Fairness meter (manager only)

For each option and member, four yes/no checks: free then, within **their own** budget, an interest, their setting. Fit
is the percentage of yes answers. The page shows the average and the lowest fit, never a name. No AI.
