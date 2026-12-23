# Gather X06 backend integration handoff

Base commit `398598b`. This branch does not edit startup, invitation link integration, views, JavaScript or the canonical tracker.

## Host changes for Claude

In Program.cs retain the existing security configuration, HSTS, exception handling and status pages. Replace the static-file, routing and authentication section with the following sequence. Use the existing registrations once each.

```csharp
app.UseWhen(context => !context.Request.Path.StartsWithSegments("/uploads/hub"),
    branch => branch.UseStaticFiles());
app.UseRouting();
app.UseAuthentication();
app.UseMiddleware<MasterpieceMVC.Services.Admin.MaintenanceMiddleware>();
app.UseAuthorization();
```

The maintenance middleware needs the authenticated principal before checking the current admin role. Login, logout, forgot/reset, error handling and public static assets stay available. Other ordinary pages and APIs return 503 while paused. Verify admin access to settings and ability to turn maintenance off in a fresh session. Do not place regular application HTML or private files in a public static directory.

In Controllers/Api/RoomsApiController.cs add the following attribute beside the existing Authorize attribute. Keep the PublicLinks constructor and invitation implementation intact. The controller already imports the MVC and Accounts namespaces.

```csharp
[TypeFilter<ParticipantFilter>]
```

The service checks stand independently. The filter provides the same early 403 response as the room MVC controllers. Do not apply it to the partner workspace or the administrative area.

## Partner photo deployment

New files are stored in App_Data/photos/hub under the content root. The URLs stay /uploads/hub/{file}. The new controller rechecks the owning partner, current publication, subscription and item visibility. Old files still in wwwroot/uploads/hub can be reached directly until all public file serving layers exclude that directory. The controller supports old files through the same authorization checks after the startup change.

Before public release, inventory the legacy directory and plan an approved move to private storage with file names preserved. Prevent direct access through the reverse proxy, web server, CDN and static asset manifests, and invalidate previously cached copies. Do not remove the only copy of an upload. No existing files were moved in this batch.

## Admin settings form

Send the following fields together on PUT /admin/api/settings. The example is illustrative. Keep the values returned by GET unless changed by the administrator.

```json
{
  "maintenance": false,
  "signups": true,
  "maxParticipants": 20,
  "galleries": true,
  "reviewPlaces": true,
  "photoReporting": true
}
```

- Use JSON null for an empty maximum. SQL requires a non-null smallint of at least 2, so no custom cap uses the technical ceiling of 32,767. That value reads back as null. The manager and joined guests count. Pending invitations do not. Lowering the limit never removes a member. Event guest estimates and booking group sizes are separate concepts.
- Keep verification and anonymous sealed ballots mandatory. Display read-only explanations. Attempts to disable them cannot alter the effective policy. Re-read saved settings after PUT.
- Remove unused name, contact, logo, primary and secondary colors, hero title, description and image, section text and feature text from this form. Their stored values are preserved. Partner prices use the separate prices endpoint.
- Hide or label Zoom and weekly digest as inactive. The current meeting feature stores a manager-provided HTTPS link for any provider. Decide whether a future control governs all links, only Zoom links or a separate integration. Define digest recipients, cadence and content before enabling it.
- Remove obsolete prototype actions from Dashboard, Partners, Places, Reports, Rooms, Settings, Statistics and Users after checking the live workspace equivalents. Remove the Statistics preview-records copy. Check mobile rendering at 375 px.

## Verification and decisions

- Exercise one remaining seat with two simultaneous callers against an isolated SQL Server database. Confirm one joins, one receives the full-room message and the manager remains counted. Check both code join and invite acceptance.
- Confirm closed signups create no account or mail. Check confirmed administrator login during maintenance, ordinary API rejection, role revocation, legitimate partner workspace access, D6 closed results and D9 replay.
- Test a legacy and a new upload as anonymous, unrelated user, owner and current admin through the real HTTP pipeline. Check unpublish, expired subscription, hidden menu/package and cached responses.
- Existing administrators who were previously joined cannot participate. No historical membership, ownership or ballot was rewritten. Decide how to transfer a legacy manager or handle a blocked quorum before changing existing rooms.
- Avatar audience, genuinely unavailable saved options, distributed mail quotas and digest policy remain separate decisions. Do not reveal ballots to resolve a tie or regenerate a saved shortlist as a workaround.
- The X08 public directory filter excludes the reserved @gather.test owner domain. It does not delete audit data, seed demo rooms or alter the stored shortlist.
- The X14 invitation regressions use isolated SQLite data. The existing LocalDB fixture resets and migrates a database. Do not run that fixture against a database containing work you need.
