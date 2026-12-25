# How the top 3 is calculated

Code: `CandidateService` (filter), `GroupScorer` (points), `OptionRanking` (order), `RecommendationService` (save), `WishCatalogue` (the words that can
be compared). Play with the numbers in [scoring-flow.html](scoring-flow.html). Why the rules changed: [scoring-comparison.md](scoring-comparison.md).

> This is **version 2**, since 26 Dec 2026. Saved results of version 1 keep their numbers and their wording. `"Matching": {"Scoring": 1}` in the settings
> brings version 1 (`RuleScorer`, `RoomMaxima`) back until the final review.

## Step 1: remove what cannot work

An option is removed when any of these is true:

- the partner is not public (approved, published, active subscription);
- it is the wrong type, or the group is too small or too large;
- the price per person, **including any required fee**, is above the **lowest budget** in the group. This is a strict limit;
  for a restaurant this is the average dish price, less the best offer on the whole bill that applies to the group at that time;
- a restaurant has too few free seats for Gather during the whole visit. Among the possible times, the cheapest one is suggested, then the earliest;
- a member gave a starting point and a distance in km, and the place is further away in a **straight line**. A place without map
  coordinates cannot be checked, so it stays, without a distance;
- a restaurant or activity is in another city than the room (trips use the region instead);
- there is no day in the room's dates when **everyone** is free for the whole visit while it is open;
- it lacks a dietary need that **any** member chose;
- a member needs step-free access and the place says it has stairs. A place that says nothing stays, and the page shows "Not stated".

A visit counts as 2 hours for a restaurant, the session's own length for an activity, the tour's own length for a guided tour, and 4 or 8 hours for a trip without a guide (4 when nobody chose a length).
A restaurant's price is the average of its visible, available dishes. Travel time is never measured.
Without a starting point nobody's distance filters anything. The imported demo places have no coordinates.

## Step 2: from words to attributes

A member can write a wish. `WishReader` asks the AI which attributes of `WishCatalogue` the text **wants** and **avoids**, and which category matters most.
The member sees the result **before** submitting, and moves, adds or removes words. Only what they submit counts.

- The AI sees only the text, without emails and phone numbers. It never sees a place, a price, a score or another member.
- A word that is not in the catalogue is dropped, so the AI cannot invent an attribute.
- AI off or not answering: the member picks the words by hand. Nothing else changes.
- "Quiet" chosen in the questions and "quiet" in the text are one entry, so nothing counts twice.
- A skipped question adds nothing.

## Step 3: one value per member

For one place, each member gets a **satisfaction value from 0 to 1**. It is the weighted average of four checks:

| Check | Weight | Value |
|---|---|---|
| Price | 25 | `1 − 0.6 × price ÷ own budget`: free = 1, exactly the budget = 0.4 |
| Area (trips: region) | 15 | 1 in the wanted area or without a wish, otherwise 0 |
| What the place offers | 40 | see below |
| Indoor or outdoor | 15 | 1 when it fits or the member gave no wish, otherwise 0. Not stated: 0 for "I want outdoor", 0.5 for "please not outdoor" |

**What the place offers.** The wishes are grouped by kind (food, style, effort, …). For food, activity, effort and walking one match is enough. For
the other kinds the first match gives 0.5 and the rest is the share that matched, so one match never hides two misses. The check is the average of the kinds.
Something the member wants to avoid takes away up to half. It lowers a place and never removes it.

**What counts most.** A member can mark categories. 20 extra points go to them, inside that member's **own** weights, which are then scaled back to the same total.

So ten wishes and one wish give the same thing: one value.

## Step 4: one score for the group

`score = 5 + 95 × (0.7 × average + 0.3 × lowest value)`

The 30% for the least satisfied member stops a place that two people love and one person hates. Dates and hours give no points: a place that does not fit
everybody's time was removed in step 1.

### Worked example

Three friends, each with a budget of 20 JD. A café costs 10 JD, so price gives 0.7. Nobody asked for an area or a setting. Two like the food, one wants grill
and does not get it.

| Member | Price 25 | Area 15 | Offers 40 | Setting 15 | Value |
|---|---|---|---|---|---|
| 1 and 2 | 17.5 | 15 | 40 | 15 | 87.5 ÷ 95 = 0.921 |
| 3 | 17.5 | 15 | 0 | 15 | 47.5 ÷ 95 = 0.5 |

Average 0.781, lowest 0.5. Score = 5 + 95 × (0.547 + 0.15) = **71**.

Order: **highest score, then earliest date, then earliest time, then name A to Z.**

| What | Decided by |
|---|---|
| What a text means | the AI proposes, the member confirms |
| Which places are possible, their points and their order | C# |

## What the group sees: the order, not the points

The points are saved in the database, but **the planning pages never show them and the top 3 answer does not contain them**. A score depends on the smallest budget and on
private answers, so in a small group it could reveal them. The page shows instead:

- the order (1st, 2nd, 3rd match);
- what C# saved about the match (`why`): a shared time was available for the full visit, and whether the price has changed since;
- facts everybody may know: the price, the day and time, the area and the price order of the options;
- a side-by-side table of these facts;
- what each place states about itself (style, effort or walking, atmosphere, setting, step-free access), or "Not stated". These rows are the same
  whatever the members asked for;
- "Why these": the musts, one score per person, the 70/30 rule, then your vote;
- one badge:

| Badge | Meaning |
|---|---|
| Ranked by Gather's rules | Every new top 3 |
| Ranked with AI help | Only on older results, where the AI adjusted the weights |

Saved results are never recalculated. If a price changes later, the saved price stays and the page adds today's price beside it.

## Step 5: save once

C# locks the room, reads the answers and the places once, scores them and saves the three, all in one transaction. A second click waits and gets the
saved result. After that the top 3
never changes for this room. If a saved option later stops fitting (price, availability, closed), it stays in the list marked
"No longer available" and cannot win or be locked; the manager can restart the vote with the others.

## Fairness note (manager only)

For each of the three options C# keeps the average and the lowest satisfaction of the members. The result is
saved but **never sent to the page**, because it includes private budgets. Before the vote the manager reads one neutral sentence instead, such as
"Compare the options together and give everyone a chance to raise a concern before voting". No name, no AI.

## Check it yourself

1. Open [scoring-flow.html](scoring-flow.html) and move the sliders.
2. In the database: `SELECT title, match_score, rule_scores FROM recommendations WHERE room_id = …` shows the parts of a saved result. `version` says which rules made it.
