# Known limitations and open work

Status of every planned task: [master-plan-status.md](master-plan-status.md).

## Required, blocked from outside

| | What exists | What is missing |
|---|---|---|
| Real email, SMTP (X05) | Code, checks and settings | An SMTP account and a test with a real mailbox. No message was ever sent |
| Video calls with Jitsi (X06) | Complete, switched off until a protected host is set | A protected Jitsi server, checked admission rules and a real call between two people. Until then managers paste their own meeting link |
| Weekly digest (X06) | Complete, switched off. Tested with emails written to files | Real email, then the two switches in [configuration.md](configuration.md#weekly-digest-x06) |

## Not finished

- **Older partner photos (Q11):** the command that copies them to private storage is ready and tested by Codex; it has not been run on real data ([configuration.md](configuration.md#legacy-partner-photos-q11)).
- **Open backend findings:** [final handoff to Codex](handoff-codex-final.md). None blocks the demo.
- Describe-it search (Q10) is built but switched off. Public deployment has not started.

## AI

- The AI reads most wishes correctly, not all: 92% precision and 88.5% recall on a small held-out set. Jordanian Arabic and budget wishes are the weakest. Results: [ai-benchmark.md](ai-benchmark.md).
- The free Groq limit is reached easily. Rule and template answers are then normal.
- Equal scores are common when places are similar. They are ordered by date, time and name.
- Limits and caches are in memory: they reset on restart and are not shared between servers.

## Planning

- Distance is a straight line, never travel time, and needs map coordinates. The imported demo places have none, so a chosen
  distance filters nothing there. The map on the final page is an illustration with a link to the real one.
- Preferred areas match the known spellings of the current places. A new spelling must be added to `Geography.AreaAliases`.
- A saved option that no longer fits shows "No longer available", and a changed price is shown beside the saved one. Saved results are not changed.
- No payment is taken anywhere; subscriptions are activated by an admin.

## Code

- The pages are drawn by Razor. JavaScript is left for movement, dialogs and for changing one part of a page without a reload
  (`gather-forms.js`). Without JavaScript the forms still post, but dialogs and those partial updates do not work.
- `assets/shared-pages.css` still holds some rules that only one page uses.
- Some backend names could still be clearer: [backend-organization-proposal.md](backend-organization-proposal.md).
