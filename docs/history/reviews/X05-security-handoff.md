# Gather security handoff for X05 and BC01

## Integration order

Keep production mail disabled until both the invitation edit and startup changes land together.
The Codex branch intentionally leaves the current startup file and room actions with Claude.

1. In Program.cs replace the current development/UnconfiguredEmailSender selection with the following line. Keep the existing Identity, cookie events, HSTS and antiforgery validation registrations.

```csharp
builder.Services.AddGatherSecurity(builder.Configuration, builder.Environment);
```

2. In the existing non-Development block, immediately after app.UseHsts() and before static files, add the following line.

```csharp
app.UseGatherTransport();
```

The extension configures the public HTTPS port, rejects untrusted hosts and insecure writes, redirects HTTP GET and HEAD, and requires secure antiforgery and Identity cookies. The Identity cookie is HttpOnly and SameSite=Lax. For a TLS-terminating proxy, accept forwarded scheme information only from explicitly trusted proxies before HSTS and transport middleware. Preserve the public host. Block direct cleartext access at the perimeter.

3. In RoomsApiController inject `MasterpieceMVC.Services.Email.PublicLinks links` into its constructor. Pass `links.Invitation(id)` as the final argument of InviteEmailAsync in place of the interpolation involving Request.Scheme and Request.Host. Supply a PublicLinks instance with a synthetic HTTPS origin to direct controller test constructors, including PlanningScenario.As. Test that a different inbound host never appears in the message. No invitation service change is needed.

4. Configure deployment secrets and perform the checks below. Remove the unused UnconfiguredEmailSender class once the previous registration is gone.

## Configuration

| Environment key | Meaning |
| --- | --- |
| App__PublicOrigin | Public HTTPS origin including any nonstandard port. No path, query, fragment or credentials. |
| AdminSeed__Email | Reserved administrator address. Keep configured even after removing the bootstrap password. |
| AdminSeed__Password | Bootstrap only. Supply by secret store only when the first administrator must be created. |
| Smtp__Host | Provider DNS hostname matching its TLS certificate. |
| Smtp__Port | 587 for mandatory STARTTLS or 465 for implicit TLS. |
| Smtp__Username | Provider-approved SMTP identity. |
| Smtp__Password | SMTP secret or app-specific password from a secret manager. |
| Smtp__From | One plain, verified sender address authorized by the provider. |

Development uses the launch profile origin http://localhost:5224 in appsettings.Development.json. Override App__PublicOrigin if that local port changes. Development never selects SMTP. Never use a real inbox for development captures. Production and staging require all SMTP values and a trusted HTTPS origin after wiring. Missing or invalid settings fail at startup. Use an isolated mail sink for staging. No production credentials belong in JSON, Git, logs or support screenshots.

Public registration requires a confirmed email regardless of an older administrator verification toggle. Keep RequireConfirmedEmail enabled. X06 should make this requirement explicit and separately enforce SignupsOpen. Public registration cannot claim AdminSeed:Email, including when the seed password has been removed.

## Recovery materials

Development mail uses owner-only App_Data/mail outside wwwroot, random names and no recipient logging. A reset link still contains a live credential. New captures older than 15 minutes are removed on the next write and, once wired, at startup and every five minutes while running. Files may remain while the process is stopped. Older recipient-named files are intentionally untouched. Review legacy copies, backups and access permissions separately. Exclude the inbox from synchronization, archives and deployment. Redact query strings for the reset path in proxy and monitoring logs.

## Verification still required

- Run both host profiles on approved infrastructure after integration. Verify local HTTP development, production HTTPS redirects, invalid host rejection, secure cookies and trusted proxy handling.
- With an isolated SMTP sink, verify successful delivery, refused STARTTLS, certificate rejection, authentication failure, resend and recovery. Never use live customer addresses.
- Exercise registration, wrong codes, lockout, confirmed login, password reset and invitation links through the browser. Confirm no code, token or recipient appears in logs. Confirm the timer removes expired captures.
- Repeat the full NuGet audit on the merged solution and check that deployment runs a patched .NET 10 runtime (10.0.16 or later within the supported servicing line).
- G-11 still needs shared atomic recipient and caller quotas, including invitation sends. The current cooldown covers account email per process only.

## Advisory references

- [CVE-2026-136581](https://github.com/advisories/GHSA-47j5-f64q-w7xc)
- [CVE-2026-133289](https://github.com/advisories/GHSA-fq9x-gv3c-8fxr)
