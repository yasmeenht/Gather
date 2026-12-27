# Old and new scoring on the same groups (26 Dec 2026)

`ScoringComparisonTests` makes 600 invented groups (2 to 8 members, 0 to 8 wishes each, 200 per kind of Gather) with 15 invented places each, and lets
version 1 and version 2 choose. The random numbers are fixed, so every run gives the same result.

| Question | Version 1 | Version 2 |
|---|---|---|
| How satisfied is the **least** satisfied member with first place? | 57.1% | **60.8%** |
| How satisfied is the average member? | 73.4% | **76.0%** |
| Points between the best and the worst place | 15.6 | **23.1** |

The first place is the same in 290 of 600 groups. The least satisfied member is better off in 239 groups and worse off in 67.

**Read this carefully.** "Satisfaction" is the value that version 2 itself uses, so version 2 has an advantage in the first two rows. They show that the
new rules do what they promise, not that real people are happier. Only real groups could show that. The third row has no such advantage.

## Why version 1 was replaced

- Dates and hours gave 40 of 95 points to nearly every place, because places that do not fit the time were already removed. The scores were high and close together.
- One matching interest gave all the points, so it hid every missed one.
- A wish could only change how much a part counted, not what the member asked for.
- Nothing looked at the member who gets the least.
- The AI could move the weights. Now it only reads a text, and the member confirms the result.
