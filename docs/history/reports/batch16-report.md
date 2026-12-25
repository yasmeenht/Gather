# Batch 16: frontend completion

22 Dec 2026 · branch `claude/batch15` from `3e479d1` · recovery branch `backup/claude-batch15-before-batch16`.
Frontend and documents only. Nothing pushed. The demo, the development database and Rooms 20–22 are unchanged.

**Codex's backend (`49fe089`) is not merged here.** It was merged in a throwaway copy, without conflicts, and tested there.
The new screens need that backend. Merge both before showing them.

## What changed

| Task | Change | Commit |
|---|---|---|
| Q5, C15 | Seven unused files deleted. They stay in Git: `git show 3e479d1:MasterpieceMVC/wwwroot/rooms.json` | `17f06dd` |
| X16, C14 | Partner page: sample accounts, sample organisers, a "Request a quote" button that did nothing and pre-filled sample answers removed; today's date instead of a fixed one | `17e60ff` |
| C14, C15 | One shared file, `assets/page-helpers.js`, for names, photos, prices. Names and text from people are always shown as text; a missing photo shows initials; "too many requests" has a friendly message | `16abd05` |
| C06, C08, C10, C13, Q9 | Screens for Codex's new rules (table below) | `a0042a3` |
| C14 | "Over your budget" had a green tick; reasons against a place now get a cross. White text on white starting-point buttons fixed | `ad6d8fe` |
| C06, C14 | Rooms with one or two options also show distance and unavailable notices; only the manager's page asks for advice | `bd6fa96` |

## Screens for the new rules

| Rule | What people see | The server decides |
|---|---|---|
| Strict budget | "This is a strict maximum…" on the budget step | which places fit |
| Prices | "Free entry", "Price unavailable" or an amount; required fee fields for partners and admin | the price text |
| Areas and distance | An optional starting point, rounded to about 100 m; "About X km straight-line" | the distance, and who is left out |
| Organiser cities | "Cities you serve" in the organiser's workspace | who receives a brief |
| Unavailable option | Notice on the card; it cannot be voted for or locked | whether it is available, and why |
| Recovery | The manager gets "Restart the vote"; members read why they wait | whether a restart is allowed |
| Private photos | Initials when a photo may not be seen | who may see it |
| Email limit | "Invitation limit reached. Try again later." | the limit |

Match percentages come from the server's saved C# scores. Older results keep their old wording.

## Tests and next steps

Results: [regression-4.md](regression-4.md). How to join both branches: [integration-batch16.md](../reviews/integration-batch16.md).
