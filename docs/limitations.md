# Known limitations and open work

Status of every planned task: [master-plan-status.md](master-plan-status.md).

## Required, blocked from outside

| | What exists | What is missing |
|---|---|---|
| Real email, SMTP (X05) | Code, checks and settings | An SMTP account and a test with a real mailbox. No message was ever sent |
| Zoom meetings (X06) | A stored setting, shown as "Not active yet" | A Zoom account, its guide and a decision on who creates the meeting |
| Weekly digest (X06) | A stored setting, shown as "Not active yet" | Who receives it, on which day, with what; then real email |

## Not finished

- **Older partner photos (Q11):** the command that copies them to private storage is ready and tested by Codex; it has not been run on real data ([configuration.md](configuration.md#older-partner-photos)).
- **Open backend findings:** [final handoff to Codex](handoff-codex-final.md). None blocks the demo.
- **A listing hidden by an admin stays hidden.** No page and no address can show it again, and a review the owner asks for is saved but reaches nobody
  (R21-01). The dialog says so before hiding. A suspended *partner* can be restored.
- Describe-it search (Q10) is built but switched off. Public deployment has not started.

## AI

- Arabic wishes were not read reliably in the last measurement, and the improved version has not been measured; measured results in [ai-benchmark.md](ai-benchmark.md).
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

- `Views/Partners/Index.cshtml` is now a short frame; its code is in 22 files in `wwwroot/pages/partners/workspace/`. They share the global names `HubStore`,
  `HubUI`, `HubShell` and `HubWorkspace`, so their order in the view matters.
- `assets/shared-pages.css` still holds some rules that only one page uses.
- Some backend names could still be clearer: [backend-organization-proposal.md](backend-organization-proposal.md).
