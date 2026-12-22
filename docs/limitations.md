# Known limitations and open work

## Decisions waiting for Yasmeen

| Topic | Question |
|---|---|
| Budget privacy | In a two-person room each person can work out the other's budget from the group limit. Hide it? |
| Event brief scope | Should a brief go only to organisers in the room's city? |
| Avatars (G-10) | Who may see a member's picture? |
| Email quota (G-11) | How many emails may one person trigger? |
| Unavailable plan | What happens when a saved option becomes unavailable before locking? |
| "Top 3 ready" notice | Members are told when voting opens, not when the top 3 is ready. Is that enough? |
| Old homepage and sample files | May they be deleted? See [regression-1.md](regression-1.md#files-waiting-for-approval) |

The full list, with every task: [master-plan-status.md](master-plan-status.md).

## Not finished

- Zoom meetings and the weekly digest (shown as pending in admin settings).
- Real SMTP delivery, and moving older photos to private storage.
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

- No distance or travel time is measured. The map on the final page is an illustration with a link to the real one.
- A place whose stored price is 0 is shown as "From 0 JD per person".
- No payment is taken anywhere; subscriptions are activated by an admin.

## Code

- Ten page scripts still have their own copies of small helpers.
- `Views/Partners/Index.cshtml` is over 3,000 lines with its script inside.
- `prototype.css` contains rules no page uses.
- Backend folder names could be clearer: [backend-organization-proposal.md](backend-organization-proposal.md).
