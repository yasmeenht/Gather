# Sample data still in the project (after Day 4)

> **Superseded (Batch 14).** Every reader listed under "What is left" is gone. Four unused files remain and wait for
> approval to be deleted: see [regression-1.md](regression-1.md#files-waiting-for-approval). Kept as history.

Checked on 6 Dec 2026 in MasterpieceMVC/Views and MasterpieceMVC/wwwroot, excluding wwwroot/lib.
The audit covered recommendations.json, rooms.json, GatherRoomStore, rooms-store.js, providers-data.js,
simvotes, simtie, “sample friends,” “Group preview,” and “Prototype”.

Dashboard, Rooms, Create, Room Details, Invite, Preferences, Combine, Recommendations, Voting, and Final Plan
read server rooms or recommendations. The create-form draft remains in the browser.

## What Day 3 removed

| Page | Removed |
|---|---|
| preferences | `rooms-store.js` script tag; `GatherRoomStore.suspensionNotice` (now the `room.adminStatus` check from `room.js`); the sample defaults (Friday/Saturday 9 and 10, the "I'm free Friday after 6…" text, 'Hiking', 'Levantine', 'Jabal Amman', budget 20). The draft is the server draft (PUT with `submit: false`); unsent edits wait in `sessionStorage` under `gather.prefs.unsent.<roomId>` and are cleared after a successful save. |
| combine | `rooms.json` and `recommendations.json` reads; `rooms-store.js` script tag; `GatherRoomStore.suspensionNotice`. Rooms come from `/api/rooms`, the top 3 from `POST /api/rooms/{id}/recommendations`. |
| recommendations | `rooms.json`, `recommendations.json`, `GatherRoomStore.merge/update`; `rooms-store.js` script tag; `GatherRoomStore.suspensionNotice`. The top 3 come from `GET /api/rooms/{id}/recommendations`. |
| controllers | `PreferencesController.Index/Combine` and `RecommendationsController.Index` take `int? room`: no room → rooms list, not a joined member → 404. |


## What Day 4 removed

| Page or file | Removed | Current source |
|---|---|---|
| Voting and Final Plan views | Their script tags for `rooms-store.js` and `providers-data.js` | Existing page scripts plus the server-backed provider store |
| `vote.js` and `final.js` | Reads of `rooms.json` and `recommendations.json`, and their `GatherRoomStore` dependency | Room, recommendation, and voting APIs |
| `vote.js` and `final.js` | `simvotes`, `simtie`, the Group preview, and sample-friend voting controls | Saved votes and server-side round status |
| `wwwroot/recommendations.json` | Static file after its last application reader was removed | Saved recommendations |

## What is left

| Search hit and location | Does Voting or Final Plan use it? | Removal or disposition |
|---|---|---|
| `rooms.json` and `GatherRoomStore` in `pages/archive/archive.js`, `pages/gallery/gallery.js`, and `pages/profile/profile.js` | No. These pages still read them. | Day 8 |
| `rooms-store.js` tags in `Views/Memories/Archive`, `Views/Memories/Gallery`, and `Views/Profile/Index`, and the `GatherRoomStore` declaration in `assets/rooms-store.js` | No. They support the readers above. | Day 8. Keep `rooms.json` and `rooms-store.js` until their last readers are connected. |
| `rooms-store.js` tag in `Views/Messages/Index` | No. The messages script does not use the store. | Day 7 |
| `providers-data.js` tags in `Views/Partners/Index`, `Views/Partners/Login`, and `Views/Partners/Subscription` | No. These are partner pages. | Day 5 for login and applications, Day 6 for hub and subscriptions |
| `providers-data.js` tags in `Views/Home/Classic`, `Views/Home/Index`, `Views/Home/Town`, and `Views/Rooms/Create` | No. These are public pages and the Create page. | Days 7–8 for public provider data, Day 8 for Create and removal of the file after its last reader |
| `providers-data.js` comment in `assets/providers-store.js` | Both pages load the store. The hit is a comment, and these pages use the store's server-backed branch. | Keep the comment while both branches are in use. |
| `simvotes`, `simtie`, “Group preview,” “sample friends,” and `Prototype` in `pages/recommendations/recommendations.js` | No. The preview markup and handlers are local to Recommendations. | Day 8 cleanup for the remaining fake-vote preview. Day 7 for reservation placeholders. |
| `simvotes`, `simtie`, and `Prototype` in `pages/combine/combine.js` | No. These are Combine's local handlers and placeholders. | Day 8 cleanup for fake-vote handlers. Day 7 for reservation placeholders. |
| `Prototype` in `pages/vote/vote.js` and `pages/final/final.js` | Both scripts contain the hits. On the Final page the Directions button uses the existing handler to open Maps. The handler also has a reservation fallback toast. | The “Prototype — use the venue’s own website for reservations” toast stays until Day 7. Keep Directions working as it does now. |
| `Prototype` in `assets/providers-ui.js` | Yes, conditionally. The shared reservation dialog on Final Plan can show the “prototype inbox” note. | Day 7 |
| `Prototype` quote-ranking comment in `assets/providers-store.js` | The store is loaded on both pages. The hit documents the event-offer helper, outside the vote and final-plan flows. | Day 7 |
| `Prototype` comment in `assets/page-motion.js` | Both pages use the shared animation. The hit is descriptive text in a comment. | Keep the animation. No sample-data removal. |
| `Prototype` hits in `Views/Partners/Index` and `Views/Partners/Login` | No. Partner workspace and login only. | Days 5–6 for the demo flows. Keep styling hooks. |
| `Prototype`, `simvotes`, and `simtie` in `pages/admin/shared/prototype.js`, and `Prototype` hits in `admin-state.js`, `admin-navigation.js`, and `admin.css` | No. Admin-only demo state, actions, navigation, and style hooks. | Days 5, 6, and 8 for demo data and actions. Keep navigation and style hooks in use. |
| `Prototype` hits in `pages/room/room.js` | No. Room Details only. | Day 7 for request placeholders. Keep unrelated actions and style hooks in use. |
| `Prototype` hits in `pages/archive/archive.js`, `pages/gallery/gallery.js`, and `pages/profile/profile.js` | No. Memories and Profile only. | Day 8 for demo data and actions. Keep style hooks in use. |
| `GatherPreviewState` (`assets/app-state.js`) | No Day 4 removal. Create/Invite drafts and unfinished pages still use it. | Days 5–8 as those flows are connected. Keep the create draft. |
| `archive.json`, `profile.json` and sample people in rooms/memories/profile | No. Archive, Gallery, and Profile still use their sample data. | Day 8 |
| Sample people in provider/admin data and public stories | No. Partner and admin demo data are separate from public story illustrations. | Days 5–8 for demo data. Keep public story illustrations. |

`users.json` was deleted on Day 2 (commit `a84625e`).
