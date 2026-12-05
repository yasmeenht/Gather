# Sample data still in the project (after Day 3)

Checked on 6 Dec 2026 with a search for `rooms.json`, `recommendations.json`, `GatherRoomStore`, `GatherPreviewState`,
`providers-data.js` and `Lina` in `MasterpieceMVC/` (Views, Controllers, Services, wwwroot; `wwwroot/lib` skipped).

The dashboard, rooms, create, room, invite, **preferences, combine and recommendations** pages no longer read sample
rooms, people or recommendations. The create form's draft is kept on purpose.

## What Day 3 removed

| Page | Removed |
|---|---|
| preferences | `rooms-store.js` script tag; `GatherRoomStore.suspensionNotice` (now the `room.adminStatus` check from `room.js`); the sample defaults (Friday/Saturday 9 and 10, the "I'm free Friday after 6…" text, 'Hiking', 'Levantine', 'Jabal Amman', budget 20). The draft is the server draft (PUT with `submit: false`); unsent edits wait in `sessionStorage` under `gather.prefs.unsent.<roomId>` and are cleared after a successful save. |
| combine | `rooms.json` and `recommendations.json` reads; `rooms-store.js` script tag; `GatherRoomStore.suspensionNotice`. Rooms come from `/api/rooms`, the top 3 from `POST /api/rooms/{id}/recommendations`. |
| recommendations | `rooms.json`, `recommendations.json`, `GatherRoomStore.merge/update`; `rooms-store.js` script tag; `GatherRoomStore.suspensionNotice`. The top 3 come from `GET /api/rooms/{id}/recommendations`. |
| controllers | `PreferencesController.Index/Combine` and `RecommendationsController.Index` take `int? room`: no room → rooms list, not a joined member → 404. |

Nothing on these three pages still needs `recommendations.json`. The "Add sample friends' votes" (`simvotes`) and
tie (`simtie`) buttons that these scripts share with the vote page only change the room in memory; "Start voting" on
Recommendations also stays on the page until Day 4 saves vote rounds. They are left for Day 4.

## What is left

| Search | Where it is still used | Removed on |
|---|---|---|
| `rooms.json` | `vote.js`, `final.js` | Day 4 |
| | `archive.js`, `gallery.js`, `profile.js` | Day 8 (keep types, stages and photo keys) |
| | `wwwroot/rooms.json` itself | Day 8, with the last reader |
| | Comments in `RoomsApiController`, `RoomQueryService` ("rooms.json shape") | Stay: they describe the JSON format |
| `recommendations.json` | `vote.js`, `final.js` | Day 4 |
| | `wwwroot/recommendations.json` itself | Day 4, with its last reader |
| `GatherRoomStore` (`assets/rooms-store.js`) | `vote.js`, `final.js` (`Views/Voting/Index`, `Views/FinalPlan/Index`) | Day 4 |
| | `archive.js`, `gallery.js`, `profile.js` (`Views/Memories/Archive`, `Views/Memories/Gallery`, `Views/Profile/Index`) | Day 8, then delete `rooms-store.js` |
| | `Views/Messages/Index.cshtml` loads the script but `messages.js` does not use it | Day 7 (messages) |
| `GatherPreviewState` (`assets/app-state.js`) | `create.js`, `invite.js` (create form draft `gather.create.draft.v1`) | Day 8, when only drafts remain |
| | `rooms-store.js` | Day 8, with the file |
| | `providers-store.js` (provider edits, admin settings, partner session), `partners-store.js`, `provider-hub.js`, `Views/Partners/Index.cshtml` | Days 5–6 |
| | `plan-messages.js` | Day 7 |
| | admin `admin-state.js`, `admin-workspace.js`, `partners-summary.js` | Days 5, 6, 8 |
| `providers-data.js` | `Views/Voting/Index`, `Views/FinalPlan/Index` | Day 4 |
| | `Views/Rooms/Create.cshtml` (type cards' sample places) | Day 8 |
| | `Views/Partners/Index`, `Login`, `Subscription` | Days 5–6 |
| | `Views/Home/Index`, `Classic`, `Town` (marketing pages) | Day 8 |
| | Comment in `providers-store.js` ("member pages do not load providers-data.js") | Stays: it explains why |
| "Lina" | `rooms.json`, `archive.json`, `profile.json`, `archive.js`, `gallery.js`, `profile.js` | Day 8 |
| | `Views/Partners/Index.cshtml`, `partners-store.js` | Days 5–6 |
| | `providers-data.js` | Days 7–8 |
| | admin `prototype.js` | Day 8 |
| | `Views/Home/Classic.cshtml`, `Views/Home/_StoryPage.cshtml`, `pages/home/home-story.js` | Never: marketing illustration |

`users.json` was deleted on Day 2 (commit `a84625e`).
