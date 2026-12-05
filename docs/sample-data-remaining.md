# Sample data still in the project (after Day 2)

Checked on 5 Dec 2026 with a search for `rooms.json`, `GatherRoomStore`, `GatherPreviewState` and `Lina` in `MasterpieceMVC/`.
The dashboard, rooms, create, room and invite pages no longer use any of them, except the create form's draft (kept on purpose).

| Search | Where it is still used | Removed on |
|---|---|---|
| `rooms.json` | preferences, combine, recommendations | Day 3 |
| | vote, final | Day 4 |
| | archive, gallery, profile | Day 8 (keep types, stages and photo keys) |
| | Comments in `RoomsApiController`, `RoomDtos`, `RoomQueryService` ("rooms.json shape") | Stay: they describe the JSON format |
| `GatherRoomStore` (`assets/rooms-store.js`) | preferences, combine, recommendations | Day 3 |
| | vote, final | Day 4 |
| | archive, gallery, profile | Day 8, then delete `rooms-store.js` |
| `GatherPreviewState` (`assets/app-state.js`) | create, invite (create form draft) | Day 8, when only drafts remain |
| | preferences | Day 3 |
| | `partners-store.js`, `provider-hub.js`, `providers-store.js`, `Views/Partners/Index.cshtml` | Days 5–6 |
| | `plan-messages.js` | Day 7 |
| | admin `admin-state.js`, `admin-workspace.js`, `partners-summary.js` | Days 5, 6, 8 |
| "Lina" | `rooms.json`, `archive.json`, `profile.json`, archive, gallery, profile | Day 8 |
| | `Views/Partners/Index.cshtml`, `partners-store.js` | Days 5–6 |
| | `providers-data.js` | Days 7–8 |
| | admin `prototype.js` | Day 8 |
| | `Views/Home/Classic.cshtml`, `Views/Home/_StoryPage.cshtml`, `pages/home/home-story.js` | Never: marketing illustration |

`users.json` was deleted on Day 2 (commit `a84625e`).
