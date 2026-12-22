# Gather (Masterpiece) + interview prep — plan for 11–22 Dec 2026 (v2)

Version 2, Fri 11 Dec 2026. Changes from v1:
- UI/UX is estimated as **polishing** the existing design, not a redesign.
- AI does most of the implementation. Each task now has two numbers: **AI time** (wall-clock work done by Claude/Codex) and **your time** (spec, review, manual testing, understanding).
- AI works on clearly defined tasks **while you study**.

Nothing in the project has been changed. This file is the only addition.

---

## 0. What was inspected

**Verified:** solution structure, `Program.cs`, settings, all AI and matching services, controllers and admin area, ~48 views, `wwwroot/pages/*`, 8 migrations, `GatherDbContext` (48 DbSets), roadmap and docs, git state, screenshots day4–day8.
**Build: 0 errors, 0 warnings. Unit tests: 124 passed.**

**Not done on purpose:** the app and the LocalDB tests were not run from Claude's shell (LocalDB belongs to Visual Studio; the app seeds an admin at startup). Groq was not called. Not every line of the ~86k lines of JS/CSS was read.

---

## 1. Project assessment (summary)

**Gather:** a group-outing planner. A manager creates a room → friends join → each sets preferences and a free-text wish → AI-assisted top 3 → sealed vote → locked final plan → requests/offers/messages with paying partners → archive, gallery, profile. Admin moderates everything.

**Roadmap state:** Days 1–8 are done and committed. Day 9 (test, secure, finish) and Day 10 (demo) are not started.

| Status | Items |
|---|---|
| **Done (verified in code)** | Identity with 6-digit verification, lockout and status check · global antiforgery · `[Authorize]` everywhere + Admin role · rooms/invites/stage guard · preferences + wishes · rule scoring + room maxima · **2-step AI pipeline with validator and fallback** · sealed voting + final plan · partner applications, hub, listings, subscriptions · requests (transaction), offers, messages, notifications · admin on real `/admin/api/*` · archive/gallery/profile on real data · uploads checked by file signature + size · distinctive, consistent design |
| **Risky / partial** | **545 uncommitted lines in 22 files + `assets/room-actions.js`** (untested) · fake controls still present: `simvotes`/`simtie` in `combine.js` and `recommendations.js`, "Group preview", admin `prototype.js` (8 admin views + Partners/Index) · `providers-data.js` (10.7k sample lines) on 5 views · "preview records" text on admin Statistics · "All screens" button + possible horizontal scroll on the public home at 375 px · production email sender throws (fine for a local demo) · `AddMemoryCache()` registered twice · 6k-line duplicated CSS files (leave alone) · stray `homepage-backup-…cshtml.bak` |
| **Needs investigation** | Full journey on a fresh DB · `innerHTML` with user text in 22 JS files · ownership checks on every POST · live Groq quality and latency · all pages at 375 px · LocalDB tests |

---

## 2. How the AI-heavy workflow runs (and its limits)

### Daily rhythm
1. **Morning work order (10–15 min, you):** approve 1–3 clearly written tasks from this plan (each has "done when").
2. **AI implements while you study.** One implementation stream works on a feature branch (never `main`) and commits each green step separately. Report-only streams (reviews, audits) can run at the same time.
3. **Evening review (45–90 min, you):** restart the app in Visual Studio, read the AI's report (files changed, tests run, what's unverified), test manually, accept or send back.

### Rules that keep it safe
- **One writer per set of files.** At most one implementation stream + one report-only stream at a time. Two writers only if their files don't overlap (e.g. CSS polish vs a new backend service), each on its own branch.
- **Report first, then fix** for security, voting, transactions, subscriptions, migrations and AI prompts: you approve the report before code changes.
- Every fix ships with a test where possible. `dotnet build` + `dotnet test` must be green before the AI reports done.
- Each AI report ends with: files changed, tests run, what's unverified, and **3 sentences explaining the change** (your understanding material).
- **Review backlog limit:** if more than one day of changes is waiting for your review, the AI starts no new feature.
- 30 minutes stuck → revert to the last good commit and re-describe the task.

### Real limits of parallel work
- **The AI can't start the app from its shell** (LocalDB rule). Two ways to work with this:
  - **Option A (recommended):** keep the app running in Visual Studio while you study. The AI can then browse and test it at `localhost:5224` with the test accounts. C# changes need a restart or Hot Reload, so the AI batches backend changes and checks the UI after your restart.
  - **Option B:** the AI builds + unit-tests only, and you do all browser checks in the evening.
- AI browser tests write to your dev database (test accounts A–D). The **final** journey runs on a fresh database (Mon 21).
- **The real bottleneck is your review and testing time (~1–2 h/day on study days), not AI coding time.** The plan is sized to that.

---

## 3. Task inventory — AI time vs your time

AI time = wall-clock implementation incl. retries. Your time = spec/approval + review + manual test + understanding.

| # | Task | Pri | AI time | **Your time** |
|---|---|---|---|---|
| M1 | Explain and split the 545-line WIP → you decide → commit | P0 | 0.5 | **0.75** |
| M2 | Baseline: AI browser run of journey steps + **your** manual run (all 4 roles) | P0 | 1 | **2** |
| M3 | Fix journey bugs (all waves) + regression tests | P0 | 6 | **2** |
| M4 | Security review report → fix critical/high → tests (authz/ownership, `innerHTML`/XSS, over-posting, vote leaks, prices from browser, error pages) | P0 | 3.5 | **1.25** |
| M5 | Remove or hide every fake control and prototype leftover | P0 | 2 | **0.5** |
| M6 | Live AI on locally (you put the key in user-secrets) + AI test harness (20 cases: injection, empty, Arabic, no shared time, key missing, timeout) | P0 | 1.5 | **0.75** |
| M7 | **UI/UX audit:** screenshots of every page at 375/768/1440 → list of inconsistencies, awkward elements, overflow, weak states | P0 | 1.5 | **0.75** (pick what to fix) |
| M8 | **UI polish wave 1:** public + auth + dashboard/rooms (responsive, spacing, type rhythm, form errors, empty/loading/error states) | P0 | 3 | **0.75** |
| M9 | **UI polish wave 2:** room flow (create, invite, details, preferences, recommendations, vote, final) | P0 | 3.5 | **0.75** |
| M10 | **UI polish wave 3:** partner hub, messages, admin, gallery/profile/archive + micro-interactions | P1 | 3.5 | **0.75** |
| M11 | Accessibility pass (keyboard, focus, reduced motion, contrast) | P1 | 1.5 | **0.25** |
| A1 | **"Why these 3" AI transparency panel** | P0 | 3 | **1** |
| A2 | **Group compromise assistant** | P1 | 4 | **1.25** |
| A3 | **Final-plan brief** (itinerary + share message) | P1 | 2.5 | **0.75** |
| A6 | Wish-reader evaluation set + accuracy report | P1 | 1.5 | **0.5** (you label 20 sentences) |
| A4 | Partner listing writer | P1 | 3 | **0.75** |
| M12 | Automated web tests: login redirect, outsider 404, admin-only, antiforgery, AI fallback | P1 | 3 | **0.5** |
| M13 | Docs match migrations + validator | P1 | 1 | **0.25** |
| M14 | **Understanding sessions** (architecture, DB, auth, AI flow, every new feature) | P0 | — | **4** (≈2 h shared with revision days) |
| M15 | Demo prep: README draft, Development-only demo-data command; **you** write the "why" parts, rehearse twice (once offline, AI off), back up, record a video | P0 | 2 | **3** |
| M16 | Final fresh-DB full journey + retest of all fixed bugs | P0 | 1 | **2.5** |
| A5 | Admin moderation triage (AI summarises a report and suggests severity) | P2 | 3 | 0.75 |
| M17 | Real SMTP email | P2 | 1 | 0.5 |
| M18 | Merge duplicate CSS / `vote.js` + `final.js` | P2 | 2+ | 0.5 |
| M19 | Deploy to a host | P2 | 3+ | 1.5 |

**Totals**
| | AI time | Your time |
|---|---|---|
| P0 | ~31 h | **~20 h** (−2 h shared with study = ~18 h) |
| P1 | ~20 h | **~5 h** |
| P0 + P1 | **~51 h** | **~23 h** |
| P2 | ~9 h+ | ~3 h |

---

## 4. AI features (unchanged analysis, now all of P1 is in scope)

**What exists:** AI #1 `WishReader` turns a wish into high/medium/dont_care labels → code turns them into room maxima → `RuleScorer` keeps the top 8 → AI #2 `AiRanker` moves maxima ±5 with place-based reasons and picks 3 → `AiResponseValidator` enforces the contract → rule fallback ("Rule ranked"). It has redaction, untrusted-text delimiting, timeouts, a backup model and `FakeAiRanker`. A strong design that is **invisible in the demo** today.

| ID | Feature | Value | Data | Pri |
|---|---|---|---|---|
| **A1** | "Why these 3": rule score vs AI score per part, the maxima the AI moved and why, "We understood your wish as…", source badge + fallback reason | Makes the existing AI visible and explainable | Already saved | **P0** |
| **A2** | Compromise assistant: when code finds a conflict (no shared slot, budget spread, diet removes most places, too few candidates), AI writes 2–3 concrete options for the manager; rule-written fallback | Solves the core group-planning pain | `CandidateService` exclusions | **P1** |
| **A3** | Final-plan brief: itinerary + share message, editable | Saves the manager writing it | Final plan, place, diet | **P1** |
| **A6** | Wish-reader eval set (accuracy %) | Answers "how do you know your AI works?" | — | **P1** |
| **A4** | Partner listing writer: facts → draft title/description/tags (only existing tags) → partner edits | Better listings → better matches | Tag list | **P1** |
| A5 | Admin report triage (never acts on its own) | Faster moderation | Reports | P2 |

Every new AI call follows the existing pattern: timeout → validator → deterministic fallback → badge. Each is tested with a valid reply, invalid JSON, timeout, missing key, prompt injection and Arabic text.

---

## 5. Feasibility (v2)

- **Your hours available:** 12 days × 3.5–4 h ≈ **44 h**.
- **Your hours needed:** study ≈ 21 h + Masterpiece P0+P1 ≈ 23 h (minus ~2 h shared) ≈ **42 h** → **fits, with ~2 h of slack.**
- **AI hours needed:** ~51 h of wall-clock work over 12 days. That's feasible because it runs while you study, but only if a work order is ready each morning and you review each evening.
- **Ambitious extra (if ahead by Sun 20):** A5 + accessibility depth. P2 email, deploy and CSS merge stay out.
- **What can't be compressed:** your manual end-to-end runs, review of security/voting/AI changes, explaining your code, rehearsals.

**Biggest risks:**
1. Saturday 12 is the heaviest study day.
2. Review backlog grows → AI quality slips unnoticed. The backlog rule above stops this.
3. AI UI changes break other pages → screenshot comparison after every UI wave.
4. Uncommitted WIP → settled today.

**Feature freeze: Sat 19 at night.** After that: fixes and polish only. Tue 22: no code changes after midday.

---

## 6. Daily schedule

Your hours only. AI work runs alongside.

| Date | Main study | Your Masterpiece tasks | AI in parallel (while you study) | Your hours |
|---|---|---|---|---|
| **Fri 11** | Angular project 1/2 | WIP decision, approve the audits | WIP explanation · UI/UX audit · security review (report) · AI journey run | **3.75** |
| **Sat 12** | Angular 2/2 + Tech + HR (**deadline**) | Choose the P0 fix list from the reports | M5 remove fake controls | **4.25** |
| **Sun 13** | Dependency injection (via Gather) | Full manual journey run, review M5 | M4 security fixes (approved items) | **3.5** |
| **Mon 14** | Design patterns | Review security fixes, approve A1 + UI wave 1 | M3 journey bugs · A1 panel | **3.5** |
| **Tue 15** | Data structures | Put the Groq key in user-secrets, review A1 + bugs, live-AI test | UI wave 1 · M6 AI test harness · A6 eval set | **3.5** |
| **Wed 16** | Revision 1: C#, OOP, EF Core, LINQ, SQL, DB design (via Gather) | Review wave 1 at 3 widths, label A6, approve A2 | A2 compromise assistant · UI wave 2 | **3.5** |
| **Thu 17** | Revision 2: MVC lifecycle, middleware, auth, REST (via Gather) | Test A2 conflicts, review wave 2 | A3 plan brief · M12 automated web tests | **3.5** |
| **Fri 18** | AI interview questions (Gather's AI as your main example) | Test A3, journey run #2 with live AI | A4 listing writer · UI wave 3 · journey fixes | **3.75** |
| **Sat 19** | Revision 3: frontend, JS/TS, Angular, Git + mock interview (**deadline**) | Review A4 + wave 3 · **feature freeze** | M11 accessibility · M13 docs · README draft · demo-data command | **3.75** |
| **Sun 20** | 10-min flashcards | Full regression of all roles at 3 widths, understanding session | Fix list from your regression · A5 if ahead | **4** |
| **Mon 21** | 10-min flashcards | **Fresh-DB full journey**, mock viva on Gather | Journey-breaking fixes only | **4** |
| **Tue 22** | — | Final retest, README "why" parts, 2 rehearsals, backup, video | Fixes until midday only, then freeze | **3.75** |
| | | | **Total of your time** | **≈ 44.75** |

---

## 7. Daily checklists

Format: **You** · **AI (delegated)** · **Parallel** · **Testing/review** · **Deliverables** · **Your hours**.

### Fri 11 Dec — Angular 1/2 · stabilise Gather
- **You (study 2.5 h):** Angular "Library" app against a MockAPI `books` resource `{id, title, author, year, read}`. You direct the AI to scaffold and explain; you type the `BookCard` `@Input`/`@Output` and the route-param reading yourself (≈ 10 lines, so you can explain them).
  - Standalone setup, `Book` interface, `BookService` with HttpClient GET/POST/PUT/DELETE returning Observables, `subscribe()`.
  - Routes `/books`, `/books/:id`, `/books/new`, `/books/:id/edit`.
  - `@for` / `@if` / `@empty`, interpolation, built-in pipes + one custom pipe.
- **You (Masterpiece 1.25 h):** 15 min to start the app in Visual Studio and approve 4 report-only tasks · 30 min to read the WIP explanation and decide → commit on your working branch · 30 min to read the UI audit and security reports.
- **AI (delegated):** (1) explain the WIP, grouped by feature, flag half-done parts. (2) UI/UX audit: every page at 375/768/1440 → issue list with screenshots, grouped by page and severity. (3) Security review, report only (roadmap Day 9 prompt 1). (4) Browser run of journey steps 1–6 with test accounts A–D → bug list.
- **Parallel:** (2), (3) and (4) are report-only, so they run together while you do Angular.
- **Deliverables:** WIP committed · Angular list + detail working · three reports in `docs/`.
- **Your hours: 3.75**

### Sat 12 Dec — Angular 2/2 + Technical + HR (deadline)
- **You (study 3.75 h):**
  - Angular (1.25 h): form with `[(ngModel)]`, property and event binding, `signal()` + `computed()` read-count, one non-standalone component, README mapping each topic to its file. Explain each topic out loud (10 min).
  - Technical (1.5 h): 30 junior .NET full-stack questions, answered out loud in ≤ 60 s each; mark the weak ones for 13–19 Dec.
  - HR (1 h): 12 STAR answers — about you, why them, strengths/weakness, team conflict, a failure, pressure (these 12 days), proud project (Gather + its AI design), handling AI-generated code, your questions for them.
- **You (Masterpiece 0.5 h):** turn the 3 reports into one ranked P0 fix list (AI drafts it, you reorder and approve).
- **AI (delegated):** M5 remove/hide every fake control and prototype leftover + the "preview records" text + duplicate `AddMemoryCache` + the "All screens" button. Builds and tests before reporting.
- **Parallel:** M5 runs during your study.
- **Deliverables:** Angular done · interview notes · approved P0 list · M5 ready for review.
- **Your hours: 4.25**

### Sun 13 Dec — Dependency injection (via Gather)
- **You (study 1.75 h):** lifetimes using `Program.cs` (why `RuleRanker` is a singleton, `AiRanker` scoped, `AddHttpClient<AiChatClient>`), `IOptionRanker` = DI + strategy, the Options pattern (`AiOptions`), captive dependencies; Angular `providedIn: 'root'` and `inject()` in your `BookService`. Write ½ page in your own words.
- **You (Masterpiece 1.75 h):** review M5 diff + click-test (30 min) · **your own** full journey run, all roles incl. partner and admin, logging bugs (75 min).
- **AI (delegated):** M4 fix the critical/high security findings you approved, each with a test.
- **Deliverables:** fake controls gone · security fixes ready · bug list v2 (yours + the AI's).
- **Your hours: 3.5**

### Mon 14 Dec — Design patterns
- **You (study 2 h):** Strategy (`IOptionRanker`), Repository/Unit of Work (`DbContext`), Factory, Singleton, Options, Decorator/middleware pipeline, Observer (RxJS), MVC. Purpose, when to use, and a Gather or Angular example for each.
- **You (Masterpiece 1.5 h):** review security fixes + test (outsider D → 404, HTML in a room name shows as text) (45 min) · approve the A1 design and UI wave-1 scope (15 min) · understanding session: AI pipeline walkthrough, file by file (30 min).
- **AI (delegated):** M3 journey bugs, wave 1 · A1 "Why these 3" panel (after approval).
- **Parallel:** M3 (services/JS) and A1 (recommendations view) are fine together if their files don't overlap; otherwise run them one after the other.
- **Deliverables:** security fixed and tested · A1 + bug fixes ready for review.
- **Your hours: 3.5**

### Tue 15 Dec — Data structures
- **You (study 2 h):** arrays/List, linked list, stack, queue, Dictionary/HashSet, tree/BST, heap, graph, Big-O, matching C# types, 5 easy problems on paper.
- **You (Masterpiece 1.5 h):** put the Groq key in user-secrets yourself, `UseFake=false` locally (not committed) · review A1 with AI-ranked and Rule-ranked rooms (30 min) · review bug fixes + regression mini-script (30 min) · read the AI-harness results (15 min).
- **AI (delegated):** UI polish wave 1 (public, auth, dashboard, rooms) · M6 AI test harness (20 cases) · A6 eval-set scaffold.
- **Deliverables:** A1 accepted · live AI verified · wave 1 ready.
- **Your hours: 3.5**

### Wed 16 Dec — Revision 1: C#, OOP, EF Core, LINQ, SQL, DB design
- **You (study 2.25 h):** explain using Gather — entities + configurations, migrations, relationships (room → members → preferences; partner → subscriptions), a LINQ query from `CandidateService`, the seat-booking transaction, `LookupIndexes`. Plus Saturday's weak questions.
- **You (Masterpiece 1.25 h):** review wave 1 at 375/768/1440 against the before-screenshots (45 min) · label 20 wishes for A6 (20 min) · approve the A2 spec.
- **AI (delegated):** A2 compromise assistant · UI wave 2 (room flow pages).
- **Parallel:** A2 (backend + one panel) and wave 2 (CSS) on separate branches if their files don't overlap.
- **Your hours: 3.5**

### Thu 17 Dec — Revision 2: MVC lifecycle, middleware, auth, REST
- **You (study 2.25 h):** follow one request through `Program.cs`: static files → routing → authentication → authorization → controller → service → DbContext → view/JSON. Cookies, roles, lockout, security stamp, antiforgery, status codes, REST verbs and idempotency.
- **You (Masterpiece 1.25 h):** test A2 with 4 conflict scenarios (no shared time, budget spread, diet, too few places) (40 min) · review wave 2 (35 min).
- **AI (delegated):** A3 final-plan brief · M12 automated web tests.
- **Your hours: 3.5**

### Fri 18 Dec — AI interview questions
- **You (study 1.75 h):** LLMs, tokens, temperature, JSON mode, hallucination, prompt injection, RAG vs fine-tuning, evaluation, cost/latency, privacy, AI-assisted development. Answer with Gather: "AI proposes, C# decides", the validator, the fallback, the A6 accuracy number.
- **You (Masterpiece 2 h):** test A3 (25 min) · **journey run #2** with live AI, all roles (75 min) · approve A4 (5 min).
- **AI (delegated):** A4 listing writer · UI wave 3 · fixes from journey run #2.
- **Your hours: 3.75**

### Sat 19 Dec — Revision 3 + mock interview (deadline) · feature freeze
- **You (study 2.5 h):** HTML/CSS/Bootstrap (box model, flex/grid, responsive), JS (closures, promises, event loop), TS (types, interfaces, generics), Angular recap, Git (merge vs rebase, conflicts) · **mock interview**: 15 mixed questions, graded (1 h).
- **You (Masterpiece 1.25 h):** review A4 + wave 3 (45 min) · retest every bug fixed so far (30 min) · **declare feature freeze.**
- **AI (delegated):** M11 accessibility · M13 docs validator · README first draft · Development-only demo-data command.
- **Your hours: 3.75**

### Sun 20 Dec — Masterpiece: full regression
- **You (4 h):** every role (manager, member, outsider, partner, admin) on the demo path at 375/768/1440 (2 h) · triage → fix list (20 min) · review fixes (1 h) · understanding session: explain each AI feature and the architecture without notes; the AI quizzes you (40 min).
- **AI (delegated):** your fix list · A5 only if the fix list is empty by midday.
- **Your hours: 4**

### Mon 21 Dec — Fresh database
- **You (4 h):** new database from migrations, full journey script incl. restart (2 h) · `dotnet test` incl. LocalDB tests from Visual Studio (15 min) · **mock viva on Gather** (AI as examiner, 15 questions, it shows the file that proves each answer) (1 h) · review fixes (45 min).
- **AI (delegated):** only fixes that break the journey.
- **Your hours: 4**

### Tue 22 Dec — Demo day
- **You (3.75 h):** retest all fixed bugs (45 min) · finish the README "why" sections (30 min) · rehearsal 1 normal, rehearsal 2 offline with AI off, plus the 1-minute pitch (1.25 h) · backup to a second device + video (45 min) · tag v1.0 (30 min buffer).
- **AI:** small fixes until midday, then freeze.
- **Your hours: 3.75**

---

## 8. AI delegation strategy

| Category | Tasks |
|---|---|
| **AI alone after approval** | Removing fake controls, UI polish waves, accessibility, README and demo-data drafts, test writing, audits, Angular scaffolding, interview question sets |
| **AI with your supervision** (report → approve → fix → you review) | Security fixes, journey bugs, A1–A6, anything touching voting, transactions, subscriptions, AI prompts/validator, migrations |
| **You only** | Decisions and priorities, Groq key in user-secrets, manual end-to-end runs, visual judgement, STAR answers, README "why", rehearsals, explaining code |

**Your understanding is built in:** each AI report includes a 3-sentence explanation · understanding sessions on Mon 14 and Sun 20 · revision days use Gather's code · mock viva on Mon 21.

---

## 9. Testing and regression strategy

- **Baseline before changes:** AI browser run + your manual run (11–13 Dec).
- **After every AI task:** build + all unit tests + a new test for the fix + the AI's own browser check (if the app is running).
- **Every evening — 15-min regression mini-script:**
  1. A logs in → dashboard, clean console.
  2. A room → details, preferences, recommendations (AI/Rule badge), vote, final.
  3. D opens A's room → 404.
  4. Admin → users, partners, statistics.
  5. Partner hub → send a message.
- **Full journey runs:** Sun 13 (you) · Fri 18 (live AI) · Sun 20 (all roles, 3 widths) · Mon 21 (fresh DB).
- **UI waves:** screenshots before/after at 375/768/1440, compared with `docs/screenshots/*-before`.
- **AI features:** valid reply, invalid JSON, timeout, missing key, injection, Arabic, empty input, no candidates; fallback text and badge shown.
- **Fixed-bug table:** fully retested Sat 19, Mon 21 and Tue 22.

---

## 10. Deadline checkpoints

| When | Must be true |
|---|---|
| **Sat 12, night** | Angular project + README · tech and HR prep done · WIP committed · approved P0 list |
| **Sun 13, night** | Fake controls gone · your baseline journey run done |
| **Tue 15, night** | Critical/high security fixed · A1 accepted · live AI verified |
| **Thu 17, night** | A2 working · UI waves 1–2 accepted |
| **Sat 19, night** | All study done + mock interview · A3, A4, wave 3 accepted · **feature freeze** |
| **Mon 21, night** | Fresh-DB journey passes · all tests green · clean console |
| **Tue 22, night** | README, 2 rehearsals, backup, video, tag |

---

## 11. Contingency

- **Behind by half a day:** drop A4 → then UI wave 3 → then A3. Keep A1 and A2.
- **Behind by a full day:** Masterpiece minimum = WIP safe + journey passes on a fresh DB + no fake controls + critical security fixed + live AI with fallback + A1 + UI waves 1–2 + README + one rehearsal. Study minimum: DI, C#/OOP, EF/SQL, MVC/auth, REST, your AI design, the 12 HR answers; patterns limited to Strategy, Repository, Singleton, Factory, Observer.
- **Review backlog over 1 day:** the AI stops new work and only fixes.
- **AI change breaks things:** revert to the last good commit; never fight a fix for more than 30 minutes.
- **Groq down on demo day:** the "Rule ranked" fallback is a feature to show.
- **LocalDB/VS issues:** restart VS; never start LocalDB from scripts.
- **Never cut:** a daily Masterpiece touch, your own journey runs, explaining your code.
