# Batch 12 report: frontend honesty fixes, guide and event journeys, demo scenario

Branch `finish/day-v2`. Safety branch `backup/finish-day-v2-before-batch12` at `72b183e`. Nothing pushed, no Codex work
merged, no co-author trailers. Backend and AI files were not changed; this batch only touched frontend files and docs.
All browser results below come from **automated** Playwright runs (Edge) against isolated databases. They are not
Yasmeen's personal verification.

## Commits

| Commit | What |
|---|---|
| `a02eabb` | Preferences: only the real group budget limit, no invented distance or region, honest claims |
| `8d5757e` | Room wizard and event offers: choose a city, real guest count, no prefilled budget, readable offer board |
| (this commit) | `docs/demo-scenario.md` and this report |

## What was wrong and what changed

**Preferences wizard (BC05)**
- The budget step showed invented numbers for other members, a fixed 20 JD group cap and sample "places that fit".
  It now shows only the server's group limit: the lowest submitted budget, or your own while no one has answered.
  It adds "n of m answered" and answered/waiting markers with no numbers. Moving your own slider never changes the
  group limit (checked: slider at 40, limit stays 15).
- The claims now match matching: "The lowest budget in the group sets the limit. Places above it score lower, and
  nothing over 1.5× that limit is suggested." The loading text no longer says "everyone can afford".
- Distance defaulted to 12 km and was presented as a filter. It now starts at "Any distance", trips use a
  30 min – 5 h travel-time scale, and the note says Gather doesn't measure distances, so distance doesn't filter places.
- Trips forced "North Jordan" in two places (the wizard default and the preferences fallback). Both are gone. A trip
  with no region starts at "Anywhere in Jordan".
- The area pills on the Location map were white text on white (this predates Batch 12). They now have dark text.

**Room wizard (BC03) and event rooms (BC10)**
- The wizard preselected Amman. A city must now be chosen; for trips, the region list starts with "Anywhere in Jordan".
- The event steps sent every organiser a hidden guest count of 3 and a pre-filled 300 JD budget. They now ask for
  guests (1–100) and the budget with nothing filled in, and both show on the review. The review text no longer
  promises "up to three offers" or a group vote: only the manager accepts.
- Offers board: "1 offer" / "1 guest" (was "1 offers") and readable dates (was "2026-12-31").

## Automated journeys (isolated database GatherBatch11Test)

| Run | Result | Covers |
|---|---|---|
| Tour guide journey (`t12_guide`) | 36/36 pass | BC11 sign-up → guide application with licence → admin approval → free month → profile, 3 gallery photos, languages, 14 destinations, service → publish → public directory · BC03 tourism room through the wizard · BC05 trip preferences · BC06 AI top 3 (Groq) in North Jordan · BC07 vote and lock · BC09 guide request with place and language → duplicate refused (409) → guide confirms → message → manager sees "confirmed" and the reply → outsider gets 404 · final page at 375/768/1440 |
| Event organiser journey (`t13_events`) | 31/31 pass | BC11 organiser application → approval → free month → package and feature → publish → listed · BC03 event wizard (no pre-filled budget or guests, guests required, honest review) · BC10 brief from the offers board → second brief refused (409) → organiser gets the real guest count → **offer sent from the hub UI offer board** → member sees it but can't accept (403) → stale version refused (409) → manager clicks *Accept version 1* → room final → final page shows the organiser and the offer lines → organiser sees "Confirmed" |
| Preferences honesty (`t14_prefs`) | 23/23 pass | create wizard needs a city · group limit and note from real data · no member numbers · slider doesn't move the limit · "Any distance" and the honest note · no overflow at 375/768/1440 |

Notes:
- The guide run happened before two small later edits: the trip-region fallback and the pill colour. The
  preferences run happened after all edits.
- Batch 11's regression (cycles 1–11) was not repeated in full. Build, unit tests and the three runs above cover
  the files this batch changed.

## Demo scenario for the backend follow-up

See `docs/demo-scenario.md`. It runs on its own database, **GatherBatch12Demo**, on the SQL Server service, with a
durable kit in `C:\Users\user\GatherDemo` (app build, content root, seed and check scripts, start script). The
passwords file is outside git. It has 7 accounts (manager, 3 members, admin, guide, organiser) and four rooms:
- Room 1: collecting answers (group limit 15 JD, 2 of 4 answered)
- Room 2: voting open, AI top 3 saved
- Room 3: trip locked, guide request waiting to be confirmed
- Room 4: event offer (280 JD) waiting to be accepted

The seed ran 37/37 and the read-only screenshot pass 10/10. It doesn't touch the development database, LocalDB or
Rooms 20–22.

## Checks

- Build: 0 warnings, 0 errors (isolated output)
- Tests: 408 passed, 1 skipped (`FullyQualifiedName!~LocalDb`)
- JS parse: 65 files, 0 errors
- Package audit: no vulnerable packages
- Co-author trailers since `dc7e3e7`: 0

## Remaining issues

**Backend, for Codex**
1. **Event plans have no share brief or calendar file.** `PlanBriefService.FactsAsync` needs a final
   recommendation, but accepting an event offer locks the room without one. `/final-plan/{room}/calendar.ics`
   returns 404 for event rooms. The final page hides the block, so there's no broken link.
2. **A guide's partner name starts as the person's name.** The approval notice reads "approved: Gina Guide" and the
   admin subscription list shows the person's name until the profile is saved. Expected: the business name from
   the application.
3. **Event rooms get a hidden city of Amman.** The event wizard has no city field, so the frontend still sends Amman
   (unchanged from before). Decide whether events need a city.
4. Price text like "About 19.93 JD per person" comes from the server. Consider rounding.
5. Carried over: AI accuracy review, backup model, real SMTP (still the file sink), G-10/G-11, legacy photo privacy,
   Zoom/digest, a clean demo seed in the app itself (X08), and the C16 fresh-install run.

**Frontend (small, not done: no cleanup this batch)**
6. The final page's "Offers & replies · N" counts conversations (one per organiser the brief reached), not replies.
7. `hub-api.js` `loadRequests` is never called and would get a 404 for event organisers. Dead code to remove in cleanup.
8. If a partner publishes from the hub without the setup steps, the application-status page still says
   "Start listing setup".
9. The homepage story still uses the "NEARBY" label (D7 wording kept).

**Product decision**
10. The group limit is the lowest submitted budget, so in a two-person room it shows the other person's exact
    budget. This follows from the rule, not from a leak, but it should be a conscious choice.

**Data**
11. Demo data has 5 restaurants (4 Amman, 1 Irbid). The dev database still has the old menus.
12. GatherBatch11Test has leftover duplicate test organisers from failed runs. That database is disposable.

**Still needed from Yasmeen**
- Personal verification of these flows. M03, the demo rehearsal, uses `docs/demo-scenario.md`.

## Master Plan V2 status (suggested; the tracker was not edited)

| Item | Status |
|---|---|
| BC03, BC05 | Fixed; automated browser pass |
| BC09 | Guide request automated end to end |
| BC10 | Automated end to end; calendar/brief gap open (issue 1) |
| BC11 | Guide and organiser paths automated end to end |
| C14 | Fixes in Claude-owned files |
| M03 | Demo scenario ready; rehearsal not done |
| X08 | Not done: this demo is an external seed, not the in-app command |

None of these are marked Verified: that needs Yasmeen's own check.
