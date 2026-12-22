# C11: review of Codex's Batch 16 (`49fe089`)

22 Dec 2026, by Claude, on `claude/batch15` after the merge (`23d3514`). Codex owns these files, so nothing was changed in them.
"Shown" means reproduced on a test database. "Read" means found in the code but not run.

## Defects for Codex

| # | Sev. | Problem | Evidence | Where | Suggested fix |
|---|---|---|---|---|---|
| R17-01 | S2 | **A member's starting point can be worked out.** Every member sees the distance to several places with 0.1 km precision | Shown: three places were enough to find the point to within about 30 m | `CandidateService.WithinSelectedRadii`, the distance text | Round to whole km or bands, or show it only to the person whose point it is. The page now rounds the point to about 1 km before sending, but an API caller or an older saved point is still exact, so round on the server too |
| R17-02 | S2 | **A valid vote can be thrown away.** After everyone voted and a bookable option won, the manager can still restart because a *losing* option is unavailable | Shown: decided round → `recover-unavailable` → 204, round 2 open, no winner | `VotingService` reset with `recoverUnavailable` | Allow it on a decided round only if the winner is unavailable. The page no longer offers the button in that case |
| R17-03 | S2 | **Sign-up over the email limit creates no account but looks successful.** The person waits for a code that never comes, and "resend" cannot help | Shown: lands on the verify page, 0 rows in `users` | `AccountController.Register` (line 102) | Keep the neutral answer, but create the account and let them resend later, or show "Too many requests, try again later" |
| R17-04 | S2 | **A preferred area almost never matches.** The page offers "Downtown"; the place says "Downtown Amman" | Shown: every option got 0 of 15 and "Does not match all preferred neighbourhoods", including the one in Downtown | `Geography.AreaKey`, `RuleScorer.LocationFit` | Compare against a list of known areas, or ignore the city name |
| R17-05 | S2 | **A trip region lowers every option equally.** The page sends `area = "North Jordan"`, which is compared with a town | Shown: Ajloun and Aqaba both got 0 of 15. A member's region does not filter either; only the room's does | `RuleScorer.LocationFit`, `CandidateService` | For trips compare the member's `region` with the place's city region |
| R17-06 | S3 | **The shown price stays old when a fee is added** and the option still fits | Shown: a new 2 JD fee, the page still says "About 16 JD" and "available" | saved price text in `RecommendationService` | Mark it "price changed", or show the current total beside the saved one |
| R17-07 | S3 | **A new place with price 0 becomes "Free entry" without the confirmation** required when editing | Shown: `POST /admin/api/places` with `priceFrom: 0` → 204, "Free entry" | `AdminPlaceService.SaveAsync` | Ask for the confirmation for new places too |
| R17-08 | S3 | The email limit is off by default: `appsettings.json` has no `MailQuota` section | Shown | `appsettings.json` | Add it with approved numbers |
| R17-09 | S3 | Anyone who knows an address can use up its limit for codes or resets, blocking the owner for the window | Read | `MailQuota` | Count the network address first; keep a separate, smaller limit per recipient and address |
| R17-10 | S4 | Expired rows in `mail_quota_buckets` are never deleted | Read | `MailQuota.TakeAsync` | Delete old rows now and then |
| R17-11 | S4 | "No event managers are currently available" does not say that nobody serves this city | Shown: event in Irbid with no organiser there | `EventOfferService` | "No organiser serves Irbid yet" |
| R17-12 | S4 | A partner photo used in both the gallery and the menu may answer 404, because exactly one use is expected | Read | `LegacyHubPhotos.OwnerAsync` | Accept several uses by the same partner |
| R17-13 | S4 | `LegacyHubPhotos.PrepareAsync` is called only by tests, so older photos are never moved | Read | same file | Add a command, or document that it is not used |
| R17-14 | S4 | The old over-budget curve in `RuleScorer` can no longer be reached | Read | `RuleScorer.BudgetFit` | Remove it |

## Checked and correct

| Rule | Result |
|---|---|
| Strict budget with required fee, for restaurants, activities and trips | 25 checks passed |
| Straight-line distance filter; no starting point means no filter | passed |
| Restart after an unavailable option, stale round refused, tie revote kept apart | 30 checks passed |
| Organiser cities: unknown city refused, brief only reaches organisers of that city, adding a city works at once | 10 checks passed |
| Member photos: owner, room-mates and admin see them; four unrelated accounts and a signed-out visitor do not; initials at three widths | 18 checks passed |
| Email limit with settings on; six refused sign-ups with a weak password do not count | passed |

## Open from earlier reviews

H5, H7, R2, R3, R5, R7, R8 ([regression-3.md](history/regression-3.md#open-for-codex), [review-claude-on-codex.md](history/review-claude-on-codex.md)) and three comments that
mention the deleted `rooms.json`.

**Not reviewed or merged:** Codex's newer commit `14684a9` (locked reservations, email limits, Arabic classification). It may already fix some of the rows above.
