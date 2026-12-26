# Final regression, 26 December 2026

The complete application after improvement batches 0 to 11, on a published copy with a **new, empty database** (20 migrations, example data). Microsoft Edge, driven by Playwright.

| Area | What was done | Result |
|---|---|---|
| Automated | 607 tests with SQLite in memory, 36 tests on SQL Server LocalDB | passed (2 tests that call the real AI are skipped by default) |
| Restaurant, activity, trip | Create, join by link, answers of two people, top 3, secret vote, lock, calendar file, request, the partner confirms | passed |
| Event | Brief to two organisers, two studios, versions in turns, above the budget, confirm, guest, cancel with a reason, plan again | passed |
| Album | Finish a plan, add a photo, report it; strangers cannot open the photo | passed |
| Accounts | Sign-up with a weak password and a wrong code, then the right one | passed |
| New partner | Application with documents, approval, free month, first setup | passed |
| Access | 20 addresses opened with a role that may not see them | all refused |
| Phone and tablet | 88 views of the partner portal and the administration | no page wider than the screen |
| Security header | Every page as seven roles | nothing of Gather is blocked |
| Real AI | Three invented wishes, English and Arabic | read correctly |

Corrected during this run: the button edge in the partner's colour, the space under two headings, and a missing icon in the administration.

Not covered: real email delivery, real video calls and a public server. They need an outside service ([limitations](../limitations.md)).
