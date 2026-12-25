# Batch 18: locked reservations, limits, review and updated demo

22 Dec 2026 · `claude/batch15` from `c526ab8` · recovery branch `backup/claude-batch15-before-batch18`.
Nothing pushed. The running demo, `finish/day-v2`, the development database, Rooms 20–22 and all backend files are unchanged by Claude.

| Commit | What |
|---|---|
| `c954e64` | Merge of Codex's Batch 17, exactly `14684a9`. No conflicts |
| `b47269d` | Reservation, vote, invitation and sign-up screens; darker labels |
| `6071720` | Same loading errors everywhere, darker admin text, unused partner settings removed, history folder, review |
| `aa824be` | Main heading for screen readers on How and Features |
| `9194941` and later | Documents |

| Asked for | Tasks | Result |
|---|---|---|
| 1–3. New screens, fixed dates, limits, old votes | C08, C14, Q11 | Done: [regression-6.md](regression-6.md) |
| 4. Review of Codex's work | C11, X17 | Five new findings, one S2. Four earlier ones confirmed fixed: [review](../reviews/review-claude-on-codex-batch17.md) |
| 5. Accessibility | C12 | Labels darkened in the same colours. No real contrast failure left on 94 views |
| 6. Placeholders and messages | C04, C14 | Loading errors made the same; partner texts about email alerts and auto-replies removed (never shown, never worked) |
| 7. Providers and admin | X11, C13 | All four provider types and admin passed |
| 8. Folders and documents | X18 | 28 old files moved to `history/`. README has exact setup commands, a first visit and a help table |
| 9. Updated demo | M03 | Ready on `GatherBatch18Demo` with its own backup: [demo-update.md](demo-setup.md) |
| 10. Tracker and checklist | X19 | [master-plan-status.md](../planning/master-plan-status.md), [manual-test-checklist.md](manual-test-checklist.md) (six new rows) |

## Contract requests for Codex

1. A sign-up over the limit must not end on "check your inbox" without an account (R18-01).
2. Take from the invitation limit only after the address and "already invited" are checked (R18-02).
3. Tell the owner of an existing account that someone tried to sign up with it (R18-03).

## Folder structure

The backend is one folder per area and easy to follow. Name improvements are proposed, not applied: [backend-organization-proposal.md](../planning/backend-organization-proposal.md).
In the front end two things still surprise a newcomer: the partner page is one file of about 3,000 lines, and it loads a sample file that is not shown.

## Still required

| | State |
|---|---|
| Real email, SMTP (X05) | Code ready. No account, no message ever sent |
| Zoom (X06) | A stored setting only, shown as "Not active yet" |
| Weekly digest (X06) | A stored setting only, shown as "Not active yet" |

Databases left for checking: `GatherBatch18Demo` (ready state), `GatherBatch18Test` (contains injected test text).
