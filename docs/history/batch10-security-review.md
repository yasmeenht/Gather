# Batch 10 · C11 security review of Codex's X02, X04, X05, X06 and X08

Reviewer: Claude. This was a code reading plus the automated browser checks on the isolated `GatherBatch10Test` instance.
No Codex-owned file was changed. This is **not** Yasmeen's personal verification.

Commits reviewed: 365f61c (X02), 1a18568 (X04), 28f651e and eb0ea78 (X05), ca9a09a (X05 wiring),
8f89777 and cb8fb65 (X06), d196594 and ce698f0 (X06 wiring and admin), 6554332 (X08).

## Summary

The work is sound. The rules that matter are enforced on the server and fail closed:
- admin bootstrap
- invitation privacy
- pinned link origins
- maintenance mode
- private partner photos
- hiding audit accounts

The review found no must-fix vulnerability. The browser run did find one **must-fix product bug** in matching (M1); it is listed here because it touches what members see.

## Must fix

| # | Finding | Where | Why |
| --- | --- | --- | --- |
| M1 | A room set in **Irbid** got 2 of its 3 options in **Amman**: Nour Al Balad Café ("Downtown Amman") and Hashem Restaurant ("Amman, Jordan"). Only "Umm Qais Terrace" is in Irbid. This was seen with AI off, so it comes from the rule ranking, not from the AI. | `Services/Matching/*` (Codex) | Members are offered places in another city with "everyone is free" wording. It breaks the "C# decides facts" promise. Expected: only places in the room's city, or an honest "not enough places in Irbid" state (this ties in with *unavailable-recommendation recovery*). |

## Should fix

| # | Finding | Where | Suggested change |
| --- | --- | --- | --- |
| S1 | `UseGatherTransport` treats a request as plain HTTP when it is not `IsHttps`. Behind a reverse proxy or host that ends TLS, every POST would get **400**, and the host check sees the proxy's `Host`. | `Services/Email/GatherSecurity.cs:37-45`; `Program.cs` has no `UseForwardedHeaders` | Before `UseGatherTransport`, add `ForwardedHeadersOptions` with `KnownProxies` limited to the real proxy. Write down the deployment shape in X05-security-handoff.md. |
| S2 | `MaintenanceMiddleware` and `GatherSignInManager.CanSignInAsync` read `site_settings` on **every request and every sign-in**. | `Services/Admin/MaintenanceMiddleware.cs:16`, `SiteSettingsService.cs:41` | Cache the flag in `IMemoryCache` for about 15 seconds and clear it when an admin saves settings. Keep the "missing row = fail" rule. |
| S3 | All three options had the **same price**: "About 5.93 JD per person", `estimatedSpend` 23.72 = 4 × 5.93. They also had the same "why" text and the same score of 98. | Matching / demo price data (Codex) | Check the per-place price source and that score parts differ per place. If prices are unknown, say "Price not listed" and don't repeat one number. |
| S4 | The category reads "Restaurant · restaurant": the server builds `"{cat} · {kind}"` even when they are equal. The pages now de-duplicate it (`GatherOptionText.cat`), but other users of the API still get the duplicate. | `RecommendationItemDto` builder (Codex) | Leave out `kind` when it matches `cat` (ignoring case). |
| S5 | `HubPhotosController.Photo` returns 404 when a URL has **two** gallery rows (`references.Count > 1`). That is safe, but a legitimate photo copied into two packages would disappear. | `Controllers/HubPhotosController.cs:41` | Allow several rows when they all belong to the same partner. Treat it as visible when any of them is visible. |

## Nice to have

| # | Finding | Where |
| --- | --- | --- |
| N1 | The audit-account filter compares email text (`EndsWith("@gather.test")`) inside SQL on every directory query. An `IsAuditFixture` flag (or a list of ids) would be clearer and could use an index. | `Services/Partners/PartnerVisibility.cs:21-23` |
| N2 | `AdminSeeder` logs a warning and continues when the seed email belongs to an existing account. A startup health line ("no administrator exists") would make the misconfiguration easier to see. | `Services/Accounts/AdminSeeder.cs:34-38` |
| N3 | Legacy partner photos are still read from `wwwroot/uploads/hub` (static files skip that path, so they are protected). Moving them into the private folder would remove the fallback branch. This is the outstanding item *legacy photo privacy*. | `HubPhotosController.cs:70-72` |
| N4 | Development mail capture is protected by a folder ACL. That works, but tools that run as another identity (here, Bash) can't see the codes. Note it in the README so testers aren't surprised. | `Services/Email/FileEmailSender.cs:38-50` |

## Checked and fine

**X02**
- The seed runs only when no admin exists.
- It refuses an email that already has an account, so it can't promote someone else.
- The password goes through Identity's rules.

**X04**
- The invitation preview returns null for admins and unknown codes.
- Room and contact data are limited to joined members; contacts are for managers only.
- Browser checks:
  - A cancelled invitee gets 404 from the accept API.
  - The room link shows the same page for "never existed" and "no longer yours".

**X05**
- `PublicLinks` accepts only a clean absolute HTTPS origin (loopback HTTP only in Development) and rejects user-info, paths, queries and `@`.
- Reset and invitation links use only that origin.
- Outside Development there is no fallback to disk mail; cookies are `Secure` and `HttpOnly`.

**X06**
- Maintenance runs after authentication.
- The only exception is an active, confirmed administrator, checked against the database (a stale role cookie is not enough).
- Login, logout, forgot and reset stay reachable; APIs get a 503 problem and pages get the designed 503.
- Sign-in is refused during maintenance for everyone else.
- Session revalidation ends sessions of suspended or unconfirmed users.
- Lockout is 5 attempts for 10 minutes; verification and reset mails have a cooldown.

**X08**
- Partner photos are served only through `HubPhotosController`.
- The file name is a strict GUID plus an allowed extension; symlinks are refused; `no-store` and `nosniff` are set.
- Owner and active-admin exceptions are checked in the database.

## Not reviewed or not run

- Real SMTP (production only, no credentials): `SmtpEmailSender` TLS was read, not run.
- SQL Server concurrency (two people locking or voting at the same moment): not exercised.
- Admin and partner browser journeys: only the role-separation checks ran (a member gets 403 or 404). Full partner and admin journeys are still to do in C13.
