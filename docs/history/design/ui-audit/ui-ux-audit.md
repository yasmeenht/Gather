# Gather — Comprehensive UI/UX Audit

*12 Dec 2026 · app at `http://localhost:5224` (your running Visual Studio instance, including the uncommitted changes) · read-only*

## How this was tested (and what wasn't)

- **Screenshots:** every page below was opened in a real browser engine. I used headless Microsoft Edge with a separate, empty profile, at **375×812 (mobile, touch emulation), 768×1024 (tablet) and 1440×900 (desktop)**. Each screenshot is a full-page capture up to 7000 px tall. I scrolled each page first so the reveal-on-scroll animations would run. The files are in [`screenshots/`](screenshots/) and are named `role__page__width.jpg`.
- **Homepage and motion:** the homepage hero is a sticky, scroll-driven story, so full-page captures of it show a long blank band. That band is a capture artefact, not a bug. I checked the homepage scroll by scroll in the in-app browser at 1440 and 375 instead.
- **Data I collected for every capture:** console errors, horizontal overflow (page wider than the screen), and the visible headings (`_results-*.json`). The only console errors were Visual Studio Browser Link noise, plus expected 403/404s. **No page scrolled sideways at any width.**
- **Roles:** public visitor (signed out). Signed in with the local test accounts in `docs/test-accounts.md`, which I never printed:
  - **A** Sami (manager)
  - **B** Rana (friend, invitee)
  - **C** Omar (the "outsider"; in today's data he is actually *invited* to A's rooms)
  - **D** Dana (supposed to have no rooms; see the note in section 4).
- **What I did not do:** I didn't submit any form, accept or decline invitations, vote, send reminders, or generate matches. I skipped the Combine page whenever it would have *created* recommendations.
- **Not reachable (limitations, not tested):**
  - **Admin pages:** no admin test account exists. A signed-in user gets the 403 page, which I did inspect.
  - **Partner workspace as a real partner:** I only saw account A's *partner application status* page.
  - **Vote and Final plan pages:** none of the test accounts has a room in the `vote` or `final` stage.
  - **Recommendations with a real top 3:** both `recs` rooms are currently hidden by the new "pending invitations" rule.
  - **Verify and reset pages:** they need email tokens. `/pages/verify/verify.html` redirects to Register.
  - **Real phones and Safari:** the mobile captures are emulated, not taken on actual devices.

### Round 2 (later on 12 Dec): what was added

With your permission I created **temporary test data** in the local database. It is listed in [section 8](#8-temporary-test-data-created-for-this-audit). No existing record was changed.

- **New roles tested:**
  - **Admin**, using the seeded admin account. I read its credentials inside the script from user-secrets and never printed them.
  - **Four approved partners:** restaurant, activity, guide and events.
  - **Three room members:** Maya (manager), Faris (joined by code), Lina (invited by email).
  - **A brand-new account with no data.**
- **New stages tested:** a real top 3 (room 19), voting with one vote missing (room 17), and a locked final plan (room 18).
- **Screenshot files and widths:**
  - Admin: `X-admin__*`
  - Partners: `P-*`
  - Stages: `M-*`
  - Empty states: `E-empty__*`
  - All captured at 375/768/1440, except where a row says otherwise.
- **Personal data in screenshots:** before each admin capture, I masked in the page any email address outside the test domains. One real address appears in the partner list.
- **Still not tested:**
  - **Real AI.** `Ai:UseFake=true` is set, and the real ranker calls Groq, an external service. I need your go-ahead; see decision 7.
  - **The rest of the provider wizards.** The restaurant and activity wizards stop at step 2 until opening hours are entered. The guide wizard stops at step 3 until 3 photos are added. So I didn't see steps 3–5 (photos, menu, review).
  - **An event-room offer sent by a partner.**
  - **The completed state ("Mark as completed").** It only works after the planned date.
  - **Real phones and Safari.**

Marking: 🖥 = **seen in the browser**. 📄 = **found in the code only**.

---

## 1. Overall ratings

| | Score | One-line reason |
|---|---|---|
| **Visual design** | **7 / 10** | Gather has a real identity: cobalt, butter-yellow, mint and lilac, a heavy grotesk display face, a handwritten accent, polaroids and tilted cards. That puts it well above a generic template. It loses points because the craft is uneven: placeholder illustrations, repeated stock photos, underlined headings, dev widgets on public pages, oversized headings with empty space beside them, and long blank stretches. |
| **Usability** | **5.5 / 10** | The core screens are clear and the main buttons stand out. But **phones and tablets have no app navigation**, the "next step" differs between Dashboard and Rooms, counts are confusing ("0 of 1 submitted" in a 4-person room), and several states are a bare sentence on an empty page. |

**After round 2:**
- The ratings stay at **7 / 10** and **5.5 / 10**.
- **Final plan**, **Vote** and **Top 3** are among the best-designed screens.
- Admin is tidy but plain.
- Round 2 found the **most serious functional problems so far**. These are F1–F2 and F6 in section 2.5:
  - the wrong date in the final plan
  - the dashboard vote count stuck at 0
  - admin settings that do nothing.

**Strongest pages** (round 2 adds **Final plan**, **Top 3** and **Vote** to the top):
1. 🖥 **Room invitation** ("You're invited.")
2. 🖥 **Login / Register**
3. 🖥 **Room page**
4. 🖥 **Create a Gather** (the live ticket preview)
5. 🖥 **Gallery** (the scrapbook look).

**Weakest pages:**
1. 🖥 **Recommendations / Combine "waiting" states**: one heading and one sentence on an empty page, and the heading contradicts the message.
2. 🖥 **404**: the main message is hidden behind a giant "4".
3. 🖥 **Profile**: an Instagram clone that doesn't fit the product.
4. 🖥 **Messages**: the inbox list is cramped and shows raw data.
5. 🖥 **Dashboard on mobile**: large empty sections.

**Does it look AI-generated or generic?** Mostly **no**. The palette, the handwritten captions, the ticket on Create, the scrapbook gallery and the chat-story hero all have personality. Three things pull it back toward "template":
- **Bright gradient hero + giant 6-word headline + pill chips** on almost every page (Pricing, Rooms, Archive, Recommendations, Invite all follow it). The formula gets predictable.
- **Placeholder vector art** (pink striped "restaurant" cards on Partners, the partner status page and the homepage polaroids). It looks like wireframe art that never got replaced.
- **Stock photos repeated** (the same bowling and same dinner photo on most cards), a **European castle** on a Jordan partner page, and **test data on public pages** ("Day 6 Smoke P", "Test area", "fdsa", "Rana Day 8").

---

## 2. Page-by-page findings

Columns: **I** = Impact, **E** = Effort, **P** = Priority. All three viewport screenshots exist for each row unless noted.

### 2.1 Public pages (signed out)

| Page · route | Inspected | Issues | Recommendations | I | E | P |
|---|---|---|---|---|---|---|
| **Home** · `/` (also `/pages/how/…`, `/pages/features/…`, which are the same page) | 🖥 in-app browser, 1440 + 375 scroll-through | (1) The hero story is **~5,700 px of scrolling** before *How it works*. That's great on desktop but tiring on mobile. (2) At 1440 the *"scroll to watch it unfold"* pill **overlaps** *"Your first 2 Gathers are free"*. (3) The floating **"All screens" dev button** shows on every public page. (4) *"2 Gathers are free"* contradicts Register ("as many as you like") and Pricing ("Unlimited"). (5) Nav links to `#how`/`#features` land on the hero instead of the section (the story keeps scroll at the top). (6) The three-bar page wipe plays on every navigation. In a hidden or background tab it stayed visible for seconds (🖥, in-app pane only). | Cap the story at about 2 screens on mobile, or add an obvious *Skip* (the old cine hero had one). Remove "All screens" in non-dev builds. Fix the overlap. Use one pricing claim everywhere. Make anchors jump past the story. | High | Med | **P1** |
| **Pricing** · `/pages/subscription/subscription.html` | 🖥 | The "All screens" button covers the partner price line. The headline takes the left half and leaves the right half empty. The footer shows an **"Admin"** link to the public. The footer logo mark is almost invisible on navy. **Signed-in users** (A, C) see the public header (*Log in / Start a Gather*) here. | Remove the Admin link. Use a lighter logo on dark. Detect sign-in for the header. Tighten the hero. | Med | Low | **P1** |
| **New to town** · `/pages/town/town.html` | 🖥 | Good concept and layout. Problems: **test data is public** ("Day 6 Smoke P", "Test area"). The same photo appears twice (Sufra Terrace and Umm Qais). Data errors ("Jerash Ruins — Amman", "Rainbow Street Walk — 3 JD entry"). Cards reveal only when scrolled slowly, so a fast scroll shows empty bands (🖥 capture). | Filter out test/demo partners on public pages. Dedupe photos. Make the reveal start visible, or use `IntersectionObserver` with a low threshold. | High | Low | **P1** |
| **Login** · `/pages/login/login.html` | 🖥 | Strong: warm illustrated trio, clear form, good mobile stacking. Small problems: the **"Gather" brand is underlined** like a default link (twice on desktop). The left tagline says *"Three friends, three wishes"* while home says *"six friends, four opinions"*. | Remove the underline. Pick one story line. | Low | Low | P2 |
| **Register** · `/pages/register/register.html` | 🖥 | Same strengths as Login. The yellow "free" note is slightly rotated, which is charming. No password-strength hint is visible before submit (📄 rules exist on the server). | Show the password rules inline. | Low | Low | P3 |
| **Forgot / Reset** · `/pages/forgot/…`, `/pages/reset/…` | 🖥 (static state only) | Consistent with Login. I didn't see success or error states (they need a submit). | Test the success, expired-link and invalid-email states. | Low | Low | P3 |
| **Partners (marketing)** · `/pages/partners/partners.html` | 🖥 | Clear 3-step story and good colour blocks. But: the hero art is **placeholder stripes**, a **European castle** illustrates "Keep your listing current", and there's a **~15 px white strip on the right edge** (also on Preferences and Partner status; probably `100vw` plus the scrollbar gutter). | Replace the placeholder art with real Jordanian venue photos or a styled listing screenshot. Fix the width (`width:100%`, not `100vw`). | Med | Med | **P1** |
| **Partner sign-in** · `/pages/partners/login.html` | 🖥 | Consistent with personal Login. | — | Low | — | P3 |
| **404** · `/pages/404/404.html` | 🖥 | The small *"Sorry, this page doesn't exist"* is **hidden behind the giant "4"**. Huge empty gradient. *Open dashboard* shows to signed-out users. | Put the main message in the big type. Show *Open dashboard* only when signed in. | Med | Low | P2 |
| **403** · `/error/403` (signed-in user opening admin) | 🖥 1440 only | Friendly *"You can't open this page."* | — | Low | — | P3 |
| **Classic home** · `/pages/home/classic.html` | 🖥 | An alternative homepage that is still publicly reachable. | Remove the route or make it dev-only. | Low | Low | P2 |

### 2.2 Signed-in app pages

| Page · route | Role(s) | Inspected | Issues | Recommendations | I | E | P |
|---|---|---|---|---|---|---|---|
| **App navigation** (all signed-in pages) | all | 🖥 + 📄 | **Below 860 px (so mobile *and* the 768 tablet) the Dashboard / Rooms / Archive / Profile links are hidden (`display:none`) and nothing replaces them.** You can only reach Profile (avatar) and New Gather. The current page is also mis-highlighted: *Create* and *Messages* highlight "Rooms". | Add a bottom tab bar on mobile (Home · Rooms · + · Archive · Me) or a menu button. Fix the active state. | **High** | Med | **P0** |
| **Dashboard** · `/pages/dashboard/dashboard.html` | A, B, C | 🖥 | (1) **The "next action" disagrees with the Rooms page** (WIP: dashboard isn't on `room-actions.js`). Example: *test2* says "Recommendations ready → See top 3" and leads to an empty page. (2) Big **empty sections**: *In progress* has a heading and nothing under it, and *Recently completed* is empty for B on mobile. (3) "**7 waiting**" badge but 6 cards (B). (4) Two *New Gather* buttons side by side. (5) Empty location gives "Occasions & Spaces **··** 4 members". (6) Pastel cards are pleasant, but every card is the same size and weight, so nothing says "do this first". | Share `room-actions.js`. Hide empty sections. Make the badge count match. Promote the single most urgent room to a large card. | **High** | Low | **P0** |
| **Rooms** · `/pages/rooms/rooms.html` | A, B, C | 🖥 | (1) Room titles are **underlined** (WIP side effect). (2) The progress bar doesn't match the label (*"0 of 1 submitted"* with a third of the bar filled), and it means nothing for invitees. (3) The same **bowling / dinner photo** on nearly every card. (4) Event room shows a pin icon with no text. (5) Many identical names in the test data make the page hard to scan. | `text-decoration:none` on card titles. Tie the bar to the label, or hide it for invitees. Use per-type photo sets or the cover colour the user picked. Hide an empty location. | Med | Low | **P1** |
| **Room** · `/pages/room/room.html?room=…` | A (setup, prefs, recs, done), B, C | 🖥 | Strong layout: photo hero, stage rail, who's-in card, meet card, tilted next-action card. Issues: (1) *"0 of 1 submitted · 3 awaiting invitation response"* next to *"4 members"* is confusing. (2) The **Next action** heading reads like a log line (*"Add your preferences · 0 of 1 submitted"*). (3) The next action repeats the hero CTA, and on mobile it sits **below** *What the group has so far* and *Meet online*. (4) *What the group has so far* is five rows of "Waiting for preferences". (5) The share link says `gather.app/join/14` while Invite shows the real localhost URL. | Say *"1 of 4 ready · 3 haven't accepted yet"*. Move Next action to the top on mobile. Collapse the empty constraints card into one line until data exists. Use one link format. | Med | Low | **P1** |
| **Room invitation** (room page, not joined) | B, C | 🖥 | **The best page in the app**: warm, clear, one primary action. Issue: invitations to **completed** rooms still show *"Your next Gather"* with Accept (room 13, a WIP/data issue). | Show "This Gather already happened" for done rooms. | Med | Low | P2 |
| **Invite** · `/pages/invite/invite.html?room=…` | A | 🖥 | (1) At 375 the *In this room* rows break apart: "(you)" drops to its own line, the *Joined* chip floats, and *Cancel invite* wraps under the name. (2) The link box shows a truncated `http://localhost…` URL. (3) *Skip for now* and *Go to the room* do the same thing. | A grid row (avatar · name · status · action). Show a short invite code. Keep one button. | Med | Low | **P1** |
| **Create** · `/pages/create/create.html` | A, B, C | 🖥 | Distinctive (live ticket) and clear steps. Issues: the split yellow/grey background cuts under the floating nav. Colour swatches have no names visible. Nav highlights "Rooms". | Run the yellow full-width, or put the nav on a solid bar. Add a tooltip or aria-label per colour (📄 aria exists, check). | Low | Low | P2 |
| **Preferences** · `/pages/preferences/preferences.html?room=…` | A | 🖥 | Bold and friendly. Issues: the fixed footer (*Back to room / Continue*) **covers the bottom calendar row** at 1440×900, with a fade over 28–31. The right-edge white strip. The hour slider has small 24 px handles for touch. | Reserve bottom padding equal to the footer height. Make the slider handles ≥ 32 px. | Med | Low | **P1** |
| **Combine (waiting state)** · `/pages/combine/combine.html?room=…` | A | 🖥 | New WIP state: **a plain heading, two lines and a button on an empty page**. *"Sami · waiting"* means "Sami hasn't submitted", but the heading is about invitations. | Reuse the room's progress card (avatars with status). Add a *Manage invitations* button for the host. | Med | Low | **P1** |
| **Recommendations** · `/pages/recommendations/…` | A | 🖥 (waiting state only) | Heading *"Let's open up the options."* above *"Wait for pending invitations…"*, with an *Adjust preferences* button. **The message, heading and action contradict each other.** I couldn't see the real top-3 layout. | Waiting-specific heading and action. Then re-audit the real top 3 when a room has them. | **High** | Low | **P0** |
| **Gallery** · `/pages/gallery/gallery.html?room=…` | A, B | 🖥 | The scrapbook paper, tape, handwriting and *Customize* toolbar are the most original screen in the app. Issues: the **toolbar floats over the photo card**, the star decoration collides with the "W" of the title, and an avatar floats alone in the right column. Test upload is a screenshot. | Dock the toolbar at the bottom, or above the grid. Nudge the decorations. | Low | Low | P2 |
| **Archive** · `/pages/archive/archive.html` | A, B, C | 🖥 | Nice timeline and polaroid header. Copy bugs: *"1 people"*, *"1memories"*. Empty quote glyph *"“ ”"* when there's no note. | Pluralise. Hide an empty quote. | Low | Low | P2 |
| **Profile** · `/pages/profile/profile.html` | A, B, C | 🖥 | Reads as an **Instagram template** (posts / friends / highlights / Tagged). Shows *"0 posts"* while Archive says *"4 memories"*. A huge dashed upload box. The right half is empty at 1440. | Re-centre on Gather: your Gathers, your usual budget and areas, people you plan with. Merge "posts" with memories. | Med | Med | P2 |
| **Messages** · `/pages/messages/messages.html` | A, B, C | 🖥 | The inbox list uses two cramped columns, so items have uneven heights. Raw data shows (`2026-12-09 · 20:00`, *"1 people"*, a message of "hi"). The badge repeats the title. Test partner names are visible. | One column (partner name, then room underneath). Friendly dates. | Med | Low | **P1** |
| **Partner application status** · `/pages/partners/partners.html` (user who applied) | A | 🖥 1440 only | Placeholder striped art. The **steps are all hollow circles even though they're "Approved"**. Tight heading spacing. Right-edge strip. Test name "fdsa". | Filled check states. Real preview card. | Low | Low | P2 |
| **Room as an outsider** · `/pages/room/room.html?room=16` (C is not a member) | C | 🖥 | It correctly returns the **404 page**, so the room's existence isn't leaked. It inherits the 404 problems above. | A friendlier "This room is private / ask the host for an invite" state would help people who open an old link. | Low | Low | P3 |
| **Empty states (fresh account, round 2)** · `E-empty__*` | Empty | 🖥 | **Good:** Dashboard and Rooms use the shared empty-state card. **Weak:** (1) the Dashboard shows **three** *New Gather* buttons. (2) Archive says only *"Nothing here yet."*, under a dangling timeline line and a polaroid stack that suggests there is content. (3) Messages shows a plain card with no next step. (4) At 375 the **Profile tab bar cuts "Settings" off**. (5) The notification bell modal didn't open in the capture (not verified). | Use one *New Gather*. Give Archive and Messages a proper empty state ("Your first Gather will land here" with a CTA). Make the Profile tabs scroll or wrap. | Med | Low | **P1** |
| **Top 3** · `/pages/recommendations/…?room=19` | Maya, Lina | 🖥 | **A strong page:** photo hero, a match badge, *Side by side* bars, a map, and a clear *Start voting* bar. Issues: (1) **all three are 98%**, and every bar reads 100 except budget 87, so the ranking says nothing (fake ranker; see 2.5). (2) An **"AI ranked"** chip sits next to *"Selected from the local rule ranking."* The two contradict each other. (3) **The *Side by side* card cuts off the third place** at 1440: the "Rainbow Street Walk" heading is clipped at the bottom. (4) An art gallery and a street walk both show *"Historic site · Landmark · Destination"*. (5) *"Your dates: Fri 18 Dec – Thu 24 Dec"* is the room's date range, not the day the group is free. (6) The map is decorative: its pins aren't real locations. | Hide the % when the scores are tied, or show what differs. Show "AI ranked" only when `ranked_by=ai`. Let the comparison card grow or scroll. Fix the place categories. Show the matched day. | **High** | Low | **P1** |
| **Vote** · `/pages/vote/vote.html?room=17` | Maya (voted), Lina (not voted), Faris | 🖥 | **Clear and fair:** *2 of 3 voted*, sealed bars, and a *Your vote* state. Issues: (1) the voter chips all read **"Audit"** because they show the first word of the name. Two people with the same first name can't be told apart; avatars or initials would fix this. (2) Only **2 options**, from a top 3 (see 2.5). At 1440 they leave the right third of the page empty. (3) The blurred count text next to *Votes* looks broken rather than hidden. | Avatars with initials. Centre the grid when there are fewer than 3 cards. Replace the blur with "Hidden until everyone votes". | Med | Low | **P2** |
| **Final plan** · `/pages/final/final.html?room=18` | Maya (manager), Lina | 🖥 | **The best-looking page in the app.** Issues: (1) 🔴 **It shows the wrong day:** *Fri 18 Dec 6:00 PM*, a day **nobody marked as free**. The manager locked 19 Dec 19:30, and the session time silently replaced that choice (see 2.5). (2) A raw chip, *"Session: 2026-12-18 · 18:00"*. (3) The member's disabled *Mark as completed* button is a faded blue pill with no reason given. (4) The decorative map again. | Fix the bug. Format the chip as a friendly date. Show "Only the host can complete this after the day" instead of a dead button. | **High** | Low | **P0** (bug) |
| **Dashboard with live rooms** (round 2) | Lina, Maya | 🖥 + 📄 | (1) 🔴 **The vote card always says "Your vote is needed · 0/3 voted"**, even after the person has voted. 📄 The API always sends `Votes: {}` (`RoomQueryService.cs:138`), and `dashboard.js:42` counts that. (2) **The same room appears twice**, in *Coming up* and *In progress*. (3) The room's own area (*Rainbow Street*) is shown instead of the venue (*Jabal Weibdeh*). | Move the dashboard to `room-actions.js` (decision 4), which reads `member.voted`. Show a room in one section only. | **High** | Low | **P0** |
| **Notifications panel** | Lina | 🖥 375/1440 | A list of plain underlined links with no time, no unread marker and no icon. *"Audit invited you…"* uses the first name only. The panel covers the page with no backdrop. | Rows with an icon, the full name, relative time and an unread dot. Add a backdrop. | Med | Low | **P1** |

### 2.3 Admin (round 2) · `X-admin__*`

Overall the admin is **clean and consistent**: a pastel sidebar, stat cards, tables, and a mobile menu that works and shows labels. No page scrolls sideways and there are no console errors. A non-admin gets 403, and an unknown admin URL gets 404.

| Page · route | Inspected | Issues | Recommendations | I | E | P |
|---|---|---|---|---|---|---|
| **Sidebar** (all pages) | 🖥 | At 768/1440 the sidebar is ~170 px wide but shows **icons only, with no labels**: two icons are identical (Users and Partners), and the logout lock is ambiguous. The labels appear only in the mobile menu. | Show the labels on desktop, or narrow the rail and add tooltips. | Med | Low | **P1** |
| **Dashboard** | 🖥 | Good. *"A clearer view of Gather."* is marketing copy taking half a row, and *Recent rooms* shows "Active" for every room. | Replace the promo card with useful content, e.g. an activity feed. Show the room's stage instead of "Active". | Low | Low | P2 |
| **Users / Rooms / Partners tables** | 🖥 | At 375 the tables are **clipped inside their card**: CATEGORY, STATUS and dates are cut off, with no scroll hint. At 1440 the Partners filters stack as **three full-width rows** (~1150 px selects). | Use card rows on mobile, or a visible horizontal scroll with a fade. Put the filters on one row. | Med | Low | **P1** |
| **Partner application modal** | 🖥 | Raw keys leak through as labels (**"EVENTTYPES"**). The proofs are hidden behind *Verification details*. On a full-page capture the backdrop covers only the first screen (likely a capture artefact). | Map the answer keys to labels. Show the proof files directly. | Low | Low | P2 |
| **Report review modal** | 🖥 | The 280 px photo area is **blank**, so the admin decides "Remove photo" without seeing it. | Check `pim()` / the photo URL for reports. Show a fallback "photo unavailable". | Med | Low | **P1** |
| **Settings** | 🖥 + 📄 | Looks complete, but **📄 most switches do nothing**. `SiteSetting` is read only for galleries, photo reporting, place review and partner prices. **Maintenance mode, sign-ups, email verification, max participants, Zoom, sealed voting, colours, logo and homepage hero texts are saved but never applied.** An admin will think they closed sign-ups. | Wire them, or remove or disable them with "coming soon" (decision 9). | **High** | Med | **P1** |
| **Statistics / Places / Reports lists** | 🖥 | Fine. Reports rows contain test data ("Step 6 browser verification"). | — | Low | — | P3 |

### 2.4 Providers (round 2) · `P-*`

| Page · route | Type(s) | Inspected | Issues | Recommendations | I | E | P |
|---|---|---|---|---|---|---|---|
| **Application in review** | all 4 | 🖥 | Clear. | — | — | — | — |
| **Application approved** | all 4 | 🖥 + 📄 | (1) The *Submitted / Admin review / Decision* steps are still **hollow circles**. (2) The header offers **"Apply with another business"**, but 📄 `SubmitAsync` refuses a second application once one is approved (*"You already have an application…"*). (3) The preview card is placeholder stripes. | Fill the steps with checks. Remove the button, or support several businesses. | Med | Low | **P1** |
| **Listing wizard** (restaurant, activity, guide) | 3 types | 🖥 steps 1–2 (guide 1–3) | Clean, and the gates work (opening hours, 3 photos). Issues: (1) **At 375 the workspace header is cut off**: *Subscription* is clipped and **Sign out is off-screen**. (2) Opening hours show a **"Rooftop opens" field for all 7 days**, even when Rooftop isn't selected (21 time inputs). (3) The *Group capacity* labels wrap unevenly over their inputs. | Collapse the header into a menu on mobile. Show rooftop times only when Rooftop is ticked. Use one label per input. | **High** | Low | **P1** |
| **Events workspace** (tabs) | events | 🖥 | It uses **a different design from the other three types** (top tabs instead of a wizard). Two yellow banners are stacked. *Event requests* is a bare empty state. | Pick one partner shell for all types. Merge the banners. | Med | Med | P2 |
| **Subscription** | all 4 | 🖥 | Clear plans and a clear CTA. The public footer is shown to a signed-in partner, with **"Log in" and "Admin"** links. | Use the app footer, or no footer. Remove "Admin". | Med | Low | **P1** |

### 2.5 Functional issues found while testing the stages (round 2)

| # | Finding | Evidence | Severity |
|---|---|---|---|
| F1 | **Activity sessions are picked on days nobody is free, and the final plan uses that day.** The date check is only "inside the room's range" (`RuleScorer.InDates`), so a session on 18 Dec scores 20/20 for dates even though everyone picked 19–20 Dec (it got 0/20 for hours and still won with 77). `FinalPlanService.LockAsync` then **overrides the manager's chosen date and time** with the session's (`plan.Session?.SessionDate ?? request.Date`). | DB: room 18 recommendations all on 2026-12-18 18:00; member slots only 19 and 20 Dec. The final page shows Fri 18 Dec. | 🔴 High |
| F2 | **The dashboard vote count is always 0/N.** | `RoomQueryService.cs:138` sends `Votes = {}`; `dashboard.js:42`. | 🔴 High |
| F3 | **The fake ranker gives every option the same score** (96/96 in room 17; 98/98/98 in room 19) while the UI says "AI ranked". | `ranked_by=fake` in the DB | Med (dev only, but misleading in demos) |
| F4 | **The "top 3" can have only 2 options** (room 17: 4 live Amman restaurants, 2 survived the filters). The heading still says "Your top 3." | DB + screenshots | Med |
| F5 | **Place data quality:** Darat al Funun (an art gallery) and Rainbow Street Walk are both "Historic site · Landmark". | Top-3 screenshots | Low |
| F6 | **Most admin settings aren't enforced** (see 2.3). | 📄 grep of `SiteSetting` usage | High |

Screenshot file names follow `public__home__375.jpg`, `A-manager__room-prefs-r14__768.jpg`, `B-friend__room-prefs-invited-r14__1440.jpg`, and so on.

---

## 3. Recurring design problems

1. **No mobile or tablet navigation in the app** (P0).
2. **Dev and test residue in front of users:** the "All screens" button, an "Admin" footer link, `classic.html`, test partners on public pages, "fdsa"/"Day 6"/"Test" data, `gather.app/join` vs localhost.
3. **The same info is calculated in several places and disagrees:** next action (Dashboard vs Rooms), member counts (members vs joined), free-plan claims.
4. **Empty and waiting states are an afterthought:** a bare sentence on a blank page, empty section headings, and five rows of "Waiting for preferences".
5. **The "giant headline + empty right half" formula:** good once (home, login), but repeated it pushes the real content below the fold and stops feeling special.
6. **Placeholder illustrations and repeated stock photos** weaken the otherwise strong identity.
7. **Link styling leaks:** underlined brand names and room titles where the design clearly doesn't want underlines.
8. **Copy polish:** pluralisation ("1 people", "1memories"), raw ISO dates, double separators "··".
9. **Motion everywhere:** the page wipe on every navigation, reveal-on-scroll on every card, and the tilted hover. Delightful on the marketing site, but it slows the app. `prefers-reduced-motion` is respected (📄).
10. **A ~15 px white strip on the right edge** of some full-bleed pages (Partners, Preferences, Partner status).

## 4. Keep these (they make Gather distinctive)

- The **palette** (cobalt / butter / mint / lilac / coral / ink) and the **chunky 3D-shadow buttons**.
- The **handwritten accent line** above headings ("a good plan, with your people").
- **Polaroids, tape, and tilted cards** used *sparingly*.
- The **invitation page**, the **Create ticket**, the **room stage rail**, and the **scrapbook gallery**.
- The **chat-story hero** concept (a group chat turning into one plan). It explains the product better than any headline.
- **Login/Register** illustrations of a diverse, local-feeling trio.

## 5. Improve or redesign substantially

- **App shell:** mobile tab bar, a consistent page header, a real active state.
- **Dashboard:** one hero "do this now" card, a compact list for the rest, and no empty sections.
- **All waiting / empty / error states:** a shared component with an illustration, progress avatars and the right action.
- **Recommendations page states** (waiting, refresh needed, ready). Then audit the real top-3 view.
- **Profile:** rethink it around planning, not posting.
- **Partner marketing art:** real imagery.
- **Messages list:** single-column cards and friendly dates.

## 6. Making Gather feel more polished, distinctive and cohesive

1. **One "rule book" for room state.** Finish `room-actions.js` and use it on every page that shows a next step, including the dashboard.
2. **Write the counts the way a person says them:** "2 of 4 ready · Dana hasn't accepted yet" instead of "0 of 1 submitted · 3 awaiting".
3. **Create a small state kit** (Waiting, Empty, Done, Error), each with a polaroid-style illustration and one button. Use it on Combine, Recommendations, Dashboard, Archive and Messages.
4. **Turn the volume down inside the app.** Keep the page wipe and big headlines on public pages. Use a calmer header size (about 48–56 px) and no wipe inside room flows. Things will feel faster without losing character.
5. **Photo direction:** a curated set of Jordan photos per category, plus the user's cover colour as a tint, so cards stop repeating.
6. **Ship a clean demo dataset:** one room per stage, human names, and no "Test/fdsa" rows in anything public.
7. **Copy pass:** plurals, dates, and one consistent pricing promise.

## 7. Prioritised improvement plan (impact vs effort)

| Priority | Item | Impact | Effort |
|---|---|---|---|
| **P0** | Mobile/tablet app navigation (tab bar or menu) | High | Med |
| **P0** | Dashboard on `room-actions.js` + hide empty sections + badge count | High | Low |
| **P0** | Recommendations / Combine waiting states: correct heading and action (host: *Manage invitations*) | High | Low |
| **P1** | Remove dev and test residue from public pages ("All screens", Admin link, classic.html, test partners) | High | Low |
| **P1** | Homepage: shorter mobile story / skip, fix overlap, one pricing claim, working anchors | High | Med |
| **P1** | Room page: human counts, next action at the top on mobile, collapse the empty constraints card | Med | Low |
| **P1** | Invite page mobile row layout | Med | Low |
| **P1** | Rooms cards: no underline, honest progress bar, varied photos | Med | Low |
| **P1** | Preferences footer overlap + right-edge strip fix | Med | Low |
| **P1** | Messages list layout and dates | Med | Low |
| **P1** | Partner marketing: real imagery | Med | Med |
| **P2** | 404 message, Profile rethink, Gallery toolbar position, Archive/Login copy and underline fixes, Create background | Low–Med | Low–Med |
| **P3** | Password hints, forgot/reset states, partner sign-in polish | Low | Low |
| **P0** | F1: activity sessions only on members' free days; respect the manager's locked date (bug) | High | Med |
| **P0** | F2: dashboard vote count (part of the `room-actions.js` migration) | High | Low |
| **P1** | Admin settings: wire them or mark them "not yet active" (F6) | High | Med |
| **P1** | Partner workspace mobile header; rooftop fields; "Apply with another business" | High | Low |
| **P1** | Top 3: tied scores, "AI ranked" chip, clipped comparison card, fewer-than-3 copy | High | Low |
| **P1** | Admin: desktop sidebar labels, mobile tables, blank report photo | Med | Low |
| **P1** | Notifications panel; empty states for Archive/Messages; Profile tabs at 375 | Med | Low |
| **P2** | Vote chips with initials; events workspace shell; partner subscription footer | Med | Low–Med |
| **Still to test** | Real AI (decision 7); wizard steps 3–5; event offers; completed state | — | Low |

---

## 8. Temporary test data created for this audit

Everything was created through the app's own pages and APIs. **No existing row was edited or deleted.** Passwords are only in the git-ignored `docs/test-accounts.md` (section "Audit accounts (12 Dec 2026)").

| What | Identifier | Notes |
|---|---|---|
| 8 user accounts | `audit1212.maya / faris / lina / empty / partner / activity / guide / events @gather.test` | Names start with "Audit". Email-confirmed. Verification mails are in `MasterpieceMVC/App_Data/mail` (git-ignored). |
| 3 rooms | **17** "Audit 1212 · Dinner vote" (vote), **18** "Audit 1212 · Activity final" (final), **19** "Audit 1212 · Trip top 3" (recs) | Note: *"Temporary audit room, safe to delete"*. Includes members, preferences + slots, recommendations, a vote round + 5 votes, room 18's locked plan, and notifications. |
| 4 partner applications | ids **34–37** (restaurant, activity, guide, events) | Each has 1–2 proof files (a 1×1 PNG) under `MasterpieceMVC/App_Data/applications/<id>/`. |
| 4 partners | created on approval, owned by the 4 partner accounts | Unpublished, no subscription. Listing step 1–2 drafts saved (texts start "Temporary audit listing" / "Audit 1212 test"). Approval notifications. |

**Cleanup:** filter every table by the users whose email ends in `@gather.test` and starts with `audit1212.`, and by room ids 17–19 and application ids 34–37. Delete children first: votes → vote rounds → recommendations → preference slots → preferences → notifications → room members → rooms; then application proofs (and their folders) → partner tags → partners → applications → users. Or simply restore the database from a backup taken before 12 Dec. **I did not delete anything.**
