# Gather security audit

> **Historical review of an early version (12 December 2026), kept as evidence.** It describes the code of that day, not today's.
> Its findings led to the current rules in [security.md](../security.md). File names and line numbers no longer match.

12 December 2026 · Read-only source review

## Executive summary

The highest-priority code issue is in first-admin setup. If bootstrap is configured and no admin exists, Gather can grant administrator rights to an existing account based on its email alone. Fix this before initializing any database that may contain ordinary accounts. I found no unconditional critical issue in the inspected snapshot.

The next priorities are keeping meeting links and preference data from invitees who have yet to join, reducing what Gather sends to Groq, and making emailed reset links use a fixed, trusted origin. The voting implementation seals ballots while voting is open and deliberately reveals identified choices afterwards. Decide what privacy promise the UI should make.

## Overall assessment and scope

The full MVC API is present in the local Git ref `origin/day5-codex` at `691c20f9fc752c1d9bbd39a85beaf56a833c4071`. The checked-out `main` at `dc32dc8` is a preview without those API controllers. I used the full API snapshot for the findings and checked relevant shared code and DOM differences in the preview. The audit does not attest to the currently deployed revision or to another unpublished checkout. Nothing was started, built, installed, or submitted. No security payloads or live data were used.

File paths below are relative to the project folder. Line numbers refer to the full API snapshot unless marked otherwise. Some files exist only in that Git snapshot.

**Confirmed** means the code demonstrates the behavior under the stated conditions. **Potential** means a policy, data, or deployment prerequisite remains unverified. **Requires Runtime Testing** means the static review found a plausible interaction whose outcome needs a controlled integration test. Priorities reflect both consequence and prerequisites.

## Ranked findings

| ID | Finding | Severity | Priority | Status |
|---|---|---|---|---|
| G-01 | Bootstrap elevates an existing account by email | Critical | P0 | Confirmed |
| G-02 | Reset and invite email origins come from the request | High | P1 | Potential |
| G-14 | Transport security depends on hosting configuration | High | P1 | Requires Runtime Testing |
| G-03 | Pending invitees receive meeting and preference data | Medium | P1 | Confirmed |
| G-04 | Groq receives free text and detailed preferences | Medium | P1 | Confirmed |
| G-05 | A preference write can overlap a stage transition | Medium | P1 | Requires Runtime Testing |
| G-06 | Unpublished provider photos are served as public files | Medium | P2 | Confirmed |
| G-07 | Invitation preview discloses identities and schedule by code | Medium | P2 | Potential |
| G-08 | AI can alter rankings and echo private text | Medium | P2 | Potential |
| G-09 | Closed ballots identify each voter and choice | Medium | P2 | Confirmed |
| G-10 | Avatar endpoint permits broad authenticated reads | Low | P2 | Potential |
| G-11 | Mail cooldown is local to each process and address | Medium | P2 | Potential |
| G-12 | Development mail exposes recovery material to filesystem readers | Medium | P2 | Potential |
| G-13 | Inconsistent escaping of avatar and image URLs | Low | P3 | Potential |

## Detailed findings

### G-01 · Bootstrap elevates an existing account by email
**Critical · P0 · Confirmed · 0.5–1 day**

`MasterpieceMVC/Services/Accounts/AdminSeeder.cs:17–53` (`SeedAsync`), `MasterpieceMVC/Program.cs:125` (startup), `MasterpieceMVC/Services/Accounts/AccountService.cs:37–48` (registration).

When no admin exists and seed credentials are configured, the seeder looks up the configured address. If it finds an account, it skips credential creation and grants the admin role to that existing account. The configured bootstrap password is unused on that path. If an unintended person already controls a sign-in-capable account at that address, the next bootstrap can give them access to admin functions and data. This requires the initial-admin condition and a preexisting account at the configured address.

**Fix and verification.** Use an explicit, one-time provisioning command. Fail closed when the address already exists and require an independently authorized promotion procedure. Unit-test that a preexisting account retains its original roles and a fresh bootstrap creates exactly one administrator. Check repeat initialization and remove the bootstrap credential after use.

### G-02 · Reset and invite email origins come from the request
**High · P1 · Potential · 0.5–1 day**

`MasterpieceMVC/Controllers/AccountController.cs:145–154` (`Forgot`), `MasterpieceMVC/Services/Accounts/AccountService.cs:105–121` (reset email), `MasterpieceMVC/Controllers/Api/RoomsApiController.cs:59–62` (`InviteEmail`), `MasterpieceMVC/appsettings.json:1–19`.

Reset links use the request's scheme and generated host. Room invitation emails explicitly use its scheme and host. The effective proxy and host allowlist are unknown. If a mail-enabled deployment accepts arbitrary hosts, generated links may contain an unintended domain. A recipient following a reset link could disclose a valid reset token. Room links could direct recipients to an impersonating site. In this snapshot, production uses an unconfigured mail sender and Development writes email to disk.

**Fix and verification.** Generate email links from a configured HTTPS application origin and validate hosts at ingress. Test the link formatter with synthetic request metadata and check the deployed allowlist using a disposable staging environment and capture mailer. [Microsoft host filtering guidance](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/kestrel/host-filtering?view=aspnetcore-10.0)

### G-03 · Pending invitees receive meeting and preference data
**Medium · P1 · Confirmed · 0.5–1 day**

`MasterpieceMVC/Controllers/Api/RoomsApiController.cs:22–24` (`GET /api/rooms`), `MasterpieceMVC/Services/Rooms/RoomQueryService.cs:15–30,43–63,97–100,113–138` (`GetForUserAsync`).

The room query intentionally includes both invited and joined users. The same response then includes the meeting link, notes, roster, and aggregate preferences without checking the viewer's joined status for those fields. Final plan details have a separate joined check at lines 68–81. An invited account can read these extra fields before accepting when the room already contains them. The lowest budget and distinct choices can also reveal an individual's answers in a small group.

**Fix and verification.** Return an invitation DTO for pending invitees. Include only the details needed to accept or decline. Compare the four response shapes for a pending invitee, joined member, guest, and unrelated user. Check JSON as well as the UI.

### G-04 · Groq receives free text and detailed preferences
**Medium · P1 · Confirmed · 1–2 days**

`MasterpieceMVC/Services/Rooms/PreferenceService.cs:161–167` (wish classification), `MasterpieceMVC/Services/Ai/WishReader.cs:16–31`, `MasterpieceMVC/Services/Ai/AiRanker.cs:86–143` (`BuildPrompt`), `MasterpieceMVC/Services/Matching/CandidateService.cs:95–141`, `MasterpieceMVC/Services/Ai/AiChatClient.cs:14–33`.

If real AI is enabled with a configured key, wish classification sends redacted free text to Groq. Ranking sends wishes and notes along with per-member budgets, interests and setting preferences, shared availability, and group dietary needs. Regex redaction covers some identifiers and the ranker replaces known member names. It can miss addresses, other names, and personal context. A room member can submit text expecting it to stay within Gather even though part of it leaves the application.

**Fix and verification.** Prefer local classification and send only the structured group facts needed for ranking. Get clear informed consent for any remaining external processing and document its retention. Use a mock AI transport to assert the precise outbound properties and confirm that free text and identifying data are absent.

### G-05 · A preference write can overlap a stage transition
**Medium · P1 · Requires Runtime Testing · 1–2 days**

`MasterpieceMVC/Controllers/Api/RoomsApiController.cs:100–102` (`SavePreferences`), `MasterpieceMVC/Services/Rooms/PreferenceService.cs:78–109,117–159` (`SaveAsync`), `MasterpieceMVC/Services/Matching/RecommendationService.cs:66–108,110–132` (generation).

Preferences checks membership, moderation and stage before starting its transaction. Its write does not recheck these conditions under the same room lock used by recommendation generation. The conditional update at lines 153–156 guards the setup-to-preferences transition, while preference rows can still be saved if the transition matches zero rows. A request that began in the open stage may commit after another request advances the room. Candidate selection happens before the ranking write transaction and the room version check may miss preference-only edits.

**Fix and verification.** Check membership, moderation, stage, and preference revision while holding a shared room-level write guard. Verify coordinated concurrent operations on disposable SQL Server fixtures so a stale write cannot change eligibility or produce matches from an obsolete preference snapshot.

### G-06 · Unpublished provider photos are served as public files
**Medium · P2 · Confirmed · 1–2 days**

`MasterpieceMVC/Services/Partners/HubService.cs:22–32,228–230,324–341` (owner write gate, publish gate, photo storage), `MasterpieceMVC/Program.cs:117–120` (static files).

The provider must own an active workspace to upload via the hub. An accepted image is placed in the public web root. Anyone who obtains the returned URL can fetch it without satisfying the workspace or listing's publication checks. The randomized filename makes discovery harder. Its protection ends when a link is shared, logged, or cached. This applies to hub images and has a different path from private album photos and application proofs.

**Fix and verification.** Keep drafts outside the web root and serve them through a policy-checked route. Expose a public rendition after publication if intended. Test a known draft URL for anonymous, unrelated, owner, and admin access, then check unpublish and cache behavior.

### G-07 · Invitation preview discloses identities and schedule by code
**Medium · P2 · Potential · 0.5–1 day**

`MasterpieceMVC/Controllers/Api/RoomsApiController.cs:14–32` (`Invitation`), `MasterpieceMVC/Services/Rooms/RoomQueryService.cs:176–215`, `MasterpieceMVC/Services/Rooms/RoomService.cs:40–65,300–309`, `MasterpieceMVC/Services/Rooms/JoinCode.cs:5–11`.

Any signed-in holder of a valid code can view dates, area, the manager's full name and members' first names. The preview query does not apply the same entry gate as join. Join deliberately treats the code as a shareable invitation during eligible stages. The potential gap is continued disclosure with a copied or old link when joining is closed, or for rooms expected to be recipient-only. Codes are cryptographically random.

**Fix and verification.** Decide whether bearer links are intended for each room type. Minimize the preview, enforce expiry and room state, and bind recipient-specific invitations where required. Verify current, rotated, expired, suspended and closed invitations with synthetic data.

### G-08 · AI can alter rankings and echo private text
**Medium · P2 · Potential · 1–2 days**

`MasterpieceMVC/Services/Ai/AiRanker.cs:16–29,44–64,86–133`, `MasterpieceMVC/Services/Ai/AiResponseValidator.cs:55–120,138–145`, `MasterpieceMVC/Services/Matching/RecommendationService.cs:135–159,231–255`.

A wish or listing description can contain instructions even if the model is told to treat them as data. The application checks candidate IDs, score bounds and reason length. A well-shaped response can still prefer an eligible option for an irrelevant reason, invent an explanation, or echo a private detail into room-visible reasons. Candidate eligibility is checked before AI ranking. I found no path granting permissions or directly changing payment or booking state through model output.

**Fix and verification.** Keep mandatory ranking rules deterministic, and derive displayed reasons from verified candidate facts or controlled labels. Stub the model to return valid-shaped but inaccurate reasons, out-of-range scores and forbidden candidate IDs. Check that application rules and output remain correct.

### G-09 · Closed ballots identify each voter and choice
**Medium · P2 · Confirmed · 0.5–1 day**

`MasterpieceMVC/Controllers/Api/RoomsApiController.cs:124–127` (`Voting`), `MasterpieceMVC/Services/Rooms/VotingService.cs:25–73,112–114`, `MasterpieceMVC/Models/Dtos/Rooms/VotingDtos.cs:5–26`, `MasterpieceMVC/wwwroot/pages/vote/vote.js:441–452`.

The API deliberately returns an identified voter-to-choice map to joined members after the round closes. Open rounds disclose participation and the caller's own vote. If sealed voting is meant to imply ballot anonymity after the round, the current design exposes individual choices and can create social pressure.

**Fix and verification.** If permanent ballot privacy is required, return only aggregates and the caller's own vote after closure and update the result UI. Otherwise describe the reveal before the user votes. Verify all round states against the chosen policy, including ties and revotes.

### G-10 · Avatar endpoint permits broad authenticated reads
**Low · P2 · Potential · 0.5–1 day**

`MasterpieceMVC/Controllers/MediaController.cs:12,42–54` (`Avatar`), `MasterpieceMVC/Services/Memories/PhotoService.cs:66–78`.

Any signed-in account can fetch a stored avatar by user ID regardless of shared rooms or the target's account status. This is permissible if all Gather accounts are intended to be able to see any avatar. It exposes profile images more widely if the expected audience is the user's rooms or active profiles.

**Fix and verification.** Define the avatar audience and enforce it in the query. Exercise unrelated, suspended, deleted and authorized accounts using fixture avatars.

### G-11 · Mail cooldown is local to each process and address
**Medium · P2 · Potential · 1 day**

`MasterpieceMVC/Services/Accounts/AccountService.cs:37–71,104–121,170–178` (register, resend, reset and cooldown), `MasterpieceMVC/Program.cs:42–87` (service registration), `MasterpieceMVC/Services/Rooms/RoomService.cs:111–159` (manager invitations).

The email cooldown uses separate reads and writes in local memory. It does not provide a shared atomic limit across processes or a caller-wide quota. Registration sends mail on account creation. A room manager can also address multiple distinct recipients. If outbound mail is enabled and the edge lacks adequate limits, unwanted messages, directory growth or mail provider throttling can affect other users.

**Fix and verification.** Use atomic shared quotas keyed by recipient and caller and add limits appropriate to registration and room invitations. Use a stub mailer and concurrent test callers to verify deduplication, bounded send counts and recovery after the window.

### G-12 · Development mail exposes recovery material to filesystem readers
**Medium · P2 · Potential · 0.5 day**

`MasterpieceMVC/Program.cs:84–87` (mailer selection), `MasterpieceMVC/Services/Email/FileEmailSender.cs:11–22` (mail files and logging).

Development mail contains verification codes or password reset URLs on disk. The filename includes the recipient, and the logger writes the path. This is useful with synthetic local accounts. Shared workstations, log collection, synchronized folders, and backups can give additional people access to the address or live tokens if real accounts are used.

**Fix and verification.** Use synthetic accounts and a restricted, short-lived mail capture directory. Remove recipient addresses from logged paths. Verify access, cleanup, and log metadata using dummy tokens. The files are outside the web root.

### G-13 · Inconsistent escaping of avatar and image URLs
**Low · P3 · Potential · 0.5–1 day**

`MasterpieceMVC/wwwroot/pages/archive/archive.js:94,113`, `MasterpieceMVC/wwwroot/pages/gallery/gallery.js:98,117`, `MasterpieceMVC/wwwroot/pages/recommendations/recommendations.js:976`, `MasterpieceMVC/wwwroot/pages/dashboard/dashboard.js:184` (image markup), `MasterpieceMVC/Services/Accounts/ProfileService.cs:152–172` (avatar URL production).

Several image URLs are inserted into quoted HTML without attribute escaping. The live avatar upload writes a generated, same-origin URL, and the normal album image path uses generated media URLs. I found no ordinary profile form that stores arbitrary avatar URL strings. Legacy DB values, new integrations or future fields could expose the raw sinks. The preview also interpolates its profile avatar at `MasterpieceMVC/wwwroot/pages/profile/profile.js:91` (preview line).

**Fix and verification.** Use DOM element creation, constrain URL schemes and origins, and set the validated URL as a property. Verify that a synthetic malformed stored URL creates no extra attribute or DOM node and that valid legacy and uploaded images still render.

### G-14 · Transport security depends on hosting configuration
**High · P1 · Requires Runtime Testing · 0.5–1 day**

`MasterpieceMVC/Program.cs:89–95,107–125` (cookie and HTTP pipeline).

The application enables HSTS outside Development. The reviewed source does not include an HTTPS redirect or an explicit always-secure setting for the Identity cookie. HTTPS enforcement can be supplied by a reverse proxy. If the deployed service is reachable over HTTP, first-visit traffic or sign-in might be exposed on the network. The demo's effective listeners, proxy configuration and actual cookie attributes were unavailable.

**Fix and verification.** Enforce HTTPS at the public boundary, prevent direct cleartext access to the application, configure trusted forwarding where required, and set Secure on production auth cookies. Verify HTTP redirects or rejection and cookie attributes on approved staging infrastructure. [Microsoft proxy and load balancer guidance](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0)

## Existing protections and remaining coverage

- **Authentication, roles, ownership and binding.** The admin base controller requires the administrator role (`Areas/Admin/Controllers/AdminControllerBase.cs:11` under `MasterpieceMVC`). Account creation assigns status and confirmation on the server (`Services/Accounts/AccountService.cs:37–48`). Profile API reads and writes use the signed-in user ID (`Controllers/Api/MeApiController.cs:8–16,33–48`). Hub writes match partner owner and active status (`Services/Partners/HubService.cs:22–32`). Subscription requests accept plan and reference, and derive the price and initial status server-side. Activation uses a conditional update within a transaction (`Services/Partners/SubscriptionService.cs:83–124,171–202`). Payment references require independent payment confirmation when review is manual.
- **CSRF and redirects.** The global MVC antiforgery filter covers unsafe MVC methods (`Program.cs:18–20`). The error endpoint exception renders errors without a business write. Login and verification restrict return URLs to local destinations (`Controllers/AccountController.cs:59–65,123–126,190–195`). Email generation has its own risk in G-02.
- **Rooms, voting and locked plans.** Vote writes use the signed-in joined member, validate the option against the current round, lock the open round and update one ballot per member. The database model has a unique round/member index (`Services/Rooms/VotingService.cs:217–258,346–351`, `Data/Configurations/MatchingConfiguration.cs:129`). Final locking requires the manager, checks stage and uses a transaction (`Services/Rooms/FinalPlanService.cs:14–71`). Private preference reads return the caller's individual answers and group progress (`Services/Rooms/PreferenceService.cs:25–71`).
- **Financial logic.** Event-offer line totals and their sum are calculated server-side, with owner scope and transactional acceptance (`Services/Requests/EventOfferService.cs:55–112,152–195`). A provider supplies its own quote inputs. Reservation total budget uses the stored lowest submitted budget and requested group size (`Services/Requests/RequestService.cs:73–86`). This amount is a budget, not a captured charge. Test quantity and capacity policy with real SQL constraints.
- **Uploads.** Photos use size and signature checks and generated filenames, with album/avatar storage outside the web root (`Services/Memories/PhotoService.cs:10–56,105–118`). Album delivery requires joined membership in a completed room for ordinary callers (`Controllers/MediaController.cs:17–29`). Partner applications use small request size limits and owner/admin scope for proof downloads (`Controllers/Api/PartnerApplicationsController.cs:20–38`, `Services/Partners/PartnerApplicationService.cs:223–234`). Proof types use header checks and download as attachments. Signature checks support screening but do not establish full file validity. Re-encoding raster files and considering PDF scanning would improve resilience.
- **Database/API and errors.** The reviewed interpolated EF APIs pass values as parameters. The two located admin `ExecuteSqlRawAsync` sites execute constant lock statements (`Services/Admin/AdminUserService.cs:69`, `Services/Admin/ReportService.cs:41`). I found no confirmed SQL injection in these paths. Non-Development routes exceptions to a designed error page and the health check is Development-only (`Program.cs:107–115`, `Controllers/HomeController.cs:39–49`).
- **Configuration and AI.** The sampled tracked configs expose a development database configuration but no identified literal Groq key or admin password. The source reads secrets from configuration and declares .NET user secrets. AI calls require HTTPS, disable automatic HTTP redirects and remove the AI client's default logging (`Program.cs:73–80`, `Services/Ai/AiChatClient.cs:14–29`). Error responses use status codes and fallback ranking rather than raw remote error bodies. Secret values were omitted from this report.

## DOM and Razor review

The snapshot contains **22 first-party JavaScript files and one Razor view containing `innerHTML`**. The inventory below anchors each file in the ref. The reviewed paths include literal templates, reads from app-generated markup, escaped string interpolation, and dynamic URL or indirect template paths. A search hit alone does not establish XSS.

| File under `MasterpieceMVC/` | Reviewed data flow |
|---|---|
| `wwwroot/assets/auth/auth-crew.js` | Crew art and password-eye icon are app-generated SVG markup. |
| `wwwroot/assets/page-motion.js` | Constant transition markup. |
| `wwwroot/assets/plan-messages.js` | Shell templates use escaped strings. Conversation bodies, notifications and errors use `textContent` (70–80, 189). |
| `wwwroot/assets/provider-hub.js` | Templates are built from workspace and offer state (106, 282). Dynamic rows use escaping. Indirect fragment insertion remains a review point when adding fields. |
| `wwwroot/assets/providers-ui.js` | Provider names and menu labels are escaped. Offer rendering and image attributes are dynamic paths requiring continued context-specific encoding (63, 184, 440). |
| `wwwroot/pages/admin/shared/prototype.js` | HTML shells and shared modal helpers accept generated markup. Toast messages use `esc` (368). No admin cross-user XSS was confirmed through those sinks. |
| `wwwroot/pages/archive/archive.js` | Gallery shells use dynamic media and modal fragments. Raw navbar avatar interpolation at 94 is covered by G-13. |
| `wwwroot/pages/combine/combine.js` | Shared room templates render server room state and provider cards. Avatar and shared provider helpers warrant the same checks as recommendations. |
| `wwwroot/pages/create/create.js` | Creation screen is templated. Avatar helper at 460 uses the generated current-user avatar URL. |
| `wwwroot/pages/dashboard/dashboard.js` | Room names use escaping or text nodes. Image source at 184 is covered by G-13. |
| `wwwroot/pages/final/final.js` | Shared room templates and provider cards. Review new fields interpolated into those templates. |
| `wwwroot/pages/gallery/gallery.js` | Renderer uses shared gallery fragments and uploaded media. Raw navbar avatar interpolation at 98 is covered by G-13. |
| `wwwroot/pages/home/home-cine.js` | Static friend and scene definitions populate the SVG and panels. |
| `wwwroot/pages/home/home-story.js` | Message bubbles show scripted homepage content. The live messaging UI follows the separate `plan-messages.js` path. |
| `wwwroot/pages/invite/invite.js` | The HTML sink at 281 builds navigation. Room names and errors use `textContent` (88, 313). |
| `wwwroot/pages/partners/subscription.js` | Plans and history use state-to-class mappings and escaping for returned reasons (64). |
| `wwwroot/pages/preferences/preferences.js` | Stage templates include preference text and fixed controls. Avatar helper at 929 uses generated current-user URL. Text fields are also updated via DOM properties. |
| `wwwroot/pages/profile/profile.js` | Live navbar escapes the avatar attribute (82). Modal, lightbox and profile renderers insert HTML fragments and should retain field-level escaping. |
| `wwwroot/pages/recommendations/recommendations.js` | The reviewed AI reason goes through `escapeHtml` (356). Raw avatar attribute at 976 is covered by G-13. |
| `wwwroot/pages/room/room.js` | Dynamic room views and invite modals. Some status messages use literal HTML or `textContent` (440, 671). Meeting link input is validated separately server-side (`Services/Rooms/RoomService.cs:239–254`). |
| `wwwroot/pages/rooms/rooms.js` | Notification title/detail use `textContent` (52–54). Dynamic room cards use app templates. |
| `wwwroot/pages/vote/vote.js` | Shared recommendation and avatar helpers, voting results and provider templates. No open-round ballot leak was found in the source. |
| `Views/Partners/Index.cshtml` | Hub shell accepts composed template fragments. Draft and stored workspace content requires escaping at each renderer. No cross-user DOM XSS was confirmed for the inspected paths. |

The Razor raw insertion in `Views/Shared/_Layout.cshtml:29` renders `BodyAttributes`. The located writers set literal data attributes. This use did not reveal a path from a request or stored user value. The preview has another prototype `innerHTML` file, `wwwroot/pages/admin/shared/admin-state.js:82,88`, which hydrates local demo state. The preview is not evidence of API authorization. The sink review verifies representative data flows and inventories all files. It does not establish that every branch of the large prototype templates is safe.

## Remediation order

1. **P0** — Change bootstrap to fail closed for an existing account. Review who currently holds administrator roles in the database before the demo.
2. **P1** — Set the canonical mail origin and verify the demo ingress and cookie flags. Narrow pending-invite list responses. Remove free text from the external AI request or disable the real integration for the demo. Guard the room transition and preference write together.
3. **P2** — Apply draft asset access control and decide ballot, avatar and invite-preview policy. Add shared mail quotas and restrict local mail captures. Keep recommendation reasoning grounded in verified facts.
4. **P3** — Replace raw dynamic URL interpolation and review remaining indirect template paths while adding appropriate regression coverage.

## Testing checklist for future fixes

- [ ] Use a disposable database, synthetic users, a capture mailer and a stub AI transport. Cover ordinary, invited, joined, guest, manager, provider, admin and suspended identities.
- [ ] Verify bootstrap with an empty database, a matching existing address, an existing admin, and repeated initialization.
- [ ] Verify signed-out access and cross-account ownership for room, profile, listing, subscription, media, conversation and notifications endpoints. Submit extra sensitive fields to input DTO tests and assert that server-owned state is unchanged.
- [ ] Check missing and invalid antiforgery tokens across POST, PUT and DELETE, including multipart writes.
- [ ] Compare room responses across invitation states. Verify vote privacy before and after closure, one current ballot per member, valid stage transitions, and rejected edits to a locked plan.
- [ ] Exercise preference save, recommendation generation, room membership changes and moderation concurrently. Verify duplicate subscription requests and reservation capacity under concurrent calls.
- [ ] Verify stored prices, invalid payment references and manual approval policy. Check oversized and malformed media, unauthorized proof and draft access, and cache behavior after removal.
- [ ] Verify mail links use the configured HTTPS origin, public error responses contain no stack traces or sensitive SQL information, and the demo transport enforces secure cookies.
- [ ] Inspect captured AI request fields and use stub responses for restricted candidate IDs, unexpected reasons and schema failures. Check that benign HTML-like input is rendered as text in shared pages.
- [ ] Review deployment secret references and logs without copying secret values into findings or tickets.

## Verification limits and approval

No application, roles, or data were accessed at runtime. The deployed revision, reverse proxy, cookie flags, HSTS effectiveness, database indexes, existing admin accounts, mail configuration, actual Groq enablement or retention, legacy URLs, and actual concurrency outcomes remain unverified. The local refs establish source behavior only. The review did not scan secret stores, historical Git revisions, bundled archives, or real mail captures. Dependency advisory status and full browser coverage remain outside the evidence collected.

Runtime verification would require explicit approval to start Gather with a disposable database, synthetic roles and fixtures, a capture mailer, a stub AI endpoint, and a staging configuration representative of the demo. No fixes were applied.
