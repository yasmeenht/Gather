# Session B: comparison tests

The tests live outside the repository in `%USERPROFILE%\GatherMvc\compare`. They only use the isolated copies (5400 original, 5401 A, 5402 B).
Run them from that folder. Default target is `http://localhost:5401`; add `--target http://localhost:5400` to compare the original with itself.
Each run takes a lock (`LOCK-A`, `LOCK-ORIGINAL`), waits for others, and restores the database it changed.

| Script | What it does |
|---|---|
| `visual.py <page…>` | Same page, same person, 375/768/1440 px: picture, text, positions, styles, links |
| `outcome.py <journey…>` | Plays the same clicks on identical data and compares all saved rows, letters and what people read |
| `motion.py [--only regex]` | Animations, transitions, page wipe, confetti, home story, reduced motion |
| `access.py [pages actions private]` | Roles, refused actions, missing antiforgery token, hidden votes, budgets, wishes and scores |

Journeys (recorded once from the original, in `recordings/`):

1. `voting_recover voting_ties guide_trip event memories hub_activity`
2. `hub_restaurant hub_guide_events administration`
3. `account` (waits up to 62 s for the server's mail cooldown)
4. `partner` (same wait)
5. `plan` (about 105 s: one long plan that cannot be split)

A subset can only be compared when the same subset was recorded: keep these five commands as they are, or add `--record` first.

Results and findings: see the last section, updated after every full run.
