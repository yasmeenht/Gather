# Browser regression 6 (C13): Batch 18

22 Dec 2026. **Automated** Playwright runs by Claude in Microsoft Edge, not Yasmeen's own verification.
Code: `claude/batch15` with Codex's `14684a9`. Database `GatherBatch18Test` (port 5322), restored from the demo backup, 11 migrations. The demo
checks ran on `GatherBatch18Demo` (port 5323).

| Part | Passed | Failed |
|---|---|---|
| All 15 business cycles, including both sides of every reservation | 452 | 2 old steps, see below |
| New screens: locked date and time, old votes, invitation limit, neutral sign-up | 45 | 0 |
| Loading errors with "Try again", admin errors, keyboard | 40 | 0 |
| Photos, prices, limit messages, homepage | 23 | 0 |
| Updated demo, from start to finish, on the final code | 37 | 0 |
| Unit tests (without `LocalDb`) | 432, 3 skipped | 0 |

- **47 pages at 375, 768 and 1440 px (141 views), final code:** no script errors, sideways scrolling or broken images,
  and one main heading on every page. In the last run two of the 141 views (invite at 768, preferences at 375) timed out while taking the picture;
  both were opened again and were fine. Seven phone pages still have one or two links lower than 24 px.
- **Order:** the How and Features headings were added after the cycles and unit tests. Only the page check was repeated for them.
- **Script text in stored names and texts:** never ran on the 47 pages.
- **Every page with its API failing (47):** no script errors.
- **Contrast at 375 and 1440 px (94 views):** no real failures left. Still reported: white text on the photo of the final page, and the faint
  decorative "gather" in the footer. Both are false alarms.

**Old steps:** the script votes on three options in demo room 3 and books its restaurant, but the strict budget leaves one option. The same steps
passed in other rooms. Some small page fixes were made while the cycles ran; the pages, messages, vote and demo checks were repeated afterwards.

## Providers and admin

| Role | Checked from start to finish |
|---|---|
| Restaurant | apply, approve, free month, profile, menu, photos, publish; a table requested, declined, asked again, confirmed; members notified |
| Activity | sessions and capacity; request, start, confirm; a changed session refused |
| Guide | places and rates, request with the locked time, start, confirm |
| Event organiser | service cities, brief, offer, new version, old version refused, accepted, room locked |
| Admin | users, rooms, places (free entry, unknown price, fee), partners, subscriptions, reports with triage, statistics, settings that apply |

## Fixed in this batch

| # | Sev. | Was |
|---|---|---|
| B30 | S2 | The guide form let the manager change the date and time, which the server now refuses |
| B31 | S3 | A vote on an old page showed a three-second message only, far from the pressed button on a phone |
| B32 | S3 | In a tie, "Restart the vote" was offered when only an option outside the tie was lost; the server refuses that |
| B33 | S3 | "We sent a six-digit code" was shown even when no email was sent. No help for people who already have an account |
| B34 | S3 | Loading errors had different wording, and seven pages had no "Try again" |
| B35 | S3 | Pale labels: coral, green and purple with white text (2.8 to 3.2, now 5.2 to 5.4) and ten smaller ones. The "All" filter on Features was white on light grey |
| B36 | S4 | The How and Features pages had no main heading for screen readers |

## Not tested

- **Real AI answers:** the free Groq limit was used up all evening (HTTP 429), so the new Arabic reading was checked only by unit tests.
- Scoring with priorities and the fresh install were not repeated: this merge does not change them. The new email limits do apply to a fresh install.
- Real email, a phone, another browser, a screen reader.
