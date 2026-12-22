# Known limitations and open work

## Decisions waiting for Yasmeen

| Topic | Question |
|---|---|
| Budget privacy | In a two-person room each person can work out the other's budget from the group limit. Hide it? |
| "Top 3 ready" notice | Members are told when voting opens, not when the top 3 is ready. Is that enough? |
| Zoom, weekly digest | What should they do exactly? See the last table of the status page |

The full list, with every task: [master-plan-status.md](master-plan-status.md).

## Not finished

- **Required, not built:** Zoom meetings (X06) and the weekly digest (X06). Admin settings show both as "Not active yet".
- **Required, not configured:** real SMTP delivery (X05). Moving older photos to private storage (Q11).
- Open backend defects: [Batch 17 review](review-claude-on-codex-batch17.md) and [Batch 16 review](review-claude-on-codex-batch16.md). Most important:
  on one network only 12 people an hour can sign up, and the next ones are not told (R18-01).
- Describe-it search (Q10) is built but switched off.
- Public deployment has not started.

## AI

- Arabic wishes were not read reliably in the last measurement, and the improved version has not been measured; measured results in [ai-benchmark.md](ai-benchmark.md).
- The free Groq limit is reached easily. Rule and template answers are then normal.
- Rooms ranked by the AI before 22 Dec 2026 keep the AI's own points, so their first option can show a lower percentage than
  the second. New results cannot.
- Equal scores are common when places are similar. They are ordered by date, time and name.
- Limits and caches are in memory: they reset on restart and are not shared between servers.

## Planning

- Distance is a straight line, never travel time, and needs map coordinates. The imported demo places have none, so a chosen
  distance filters nothing there. The map on the final page is an illustration with a link to the real one.
- A preferred area must be written exactly like the place's area to count.
- Saved options above the lowest budget now show "No longer available". Saved results are not changed.
- No payment is taken anywhere; subscriptions are activated by an admin.

## Code

- The partner pages still load `providers-data.js` (sample listings, 10,700 lines). A real partner's page never shows them, but the file should go
  together with the clean-up of the partner page.
- `Views/Partners/Index.cshtml` is over 3,000 lines with its script inside.
- `prototype.css` contains rules no page uses.
- Backend folder names could be clearer: [backend-organization-proposal.md](backend-organization-proposal.md).
