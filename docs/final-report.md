# Final completion report

23 Dec 2026 · branch `claude/batch15` · includes Codex's final `0a07420`. Nothing was pushed.
`finish/day-v2`, the older demo, the development database and Rooms 20–22 are unchanged. Claude changed no backend file.

## 1. Progress

| | Tasks | Share |
|---|---|---|
| Implemented | **47 of 49** | 96% |
| Automated checks exist and pass | **43 of 49** | 88% (the other six are Git, reviews and documents) |
| Live integration checked | **1 of 5** | Groq. Not yet: real email, Jitsi call, digest by email, older photos |
| Verified by Yasmeen | **1 of 49** (X02), four more partly (C02, C03, C04, X04) | 2% |

Left: **C17** (the final review comes after the merge and Yasmeen's own pass) and **Q10** (built, switched off by decision).
Every task: [master-plan-status.md](master-plan-status.md).

## 2. What the last batch added

| Requirement | Result |
|---|---|
| Video calls (X06) | The manager schedules a Jitsi call; joined members enter from 15 minutes before. **Switched off** until a protected server is set |
| Weekly summary (X06) | Members choose it in their profile. One email a week with their own next steps. **Switched off** until real email works |
| Hidden listings (X17) | The admin sees the name and the owner's request for a review, and can restore it with a reason |
| Sign-up | The name is confirmed together with the code, so nobody else can choose it |
| Phones | Dialogs on the room page are above the bottom menu (B47) |

## 3. Evidence

470 unit tests and 1,135 browser checks passed, none failing at the end: [regression-9.md](regression-9.md).
Installation from nothing: [fresh-install.md](fresh-install.md).

## 4. What is needed from outside

How to switch each one on: [configuration.md](configuration.md#switching-on-the-parts-that-wait-for-something).

| | Needs |
|---|---|
| Real email (X05) | An SMTP account and one test with a real mailbox |
| Jitsi calls (X06) | A protected server, and a real call between two people |
| Weekly summary (X06) | Real email first |
| Older photos (Q11) | A run on a copy, then Yasmeen's approval |
| AI accuracy (X10) | A time when Groq's free limit allows it, then [ai-benchmark.md](ai-benchmark.md) |

## 5. Open the demo

In the folder that holds this branch:

```powershell
powershell -ExecutionPolicy Bypass -File tools\demo\start-demo.ps1
```

Then open `http://localhost:5300`. Order of the presentation: [demo-guide.md](demo-guide.md). Reset: `tools\demo\restore-demo.ps1`.

## 6. Merge

Backup, merge, migration, check and way back: [demo-update.md](demo-update.md). A backup of the development database exists, and the migration was rehearsed on a copy.
The merge needs Yasmeen's approval, and so does the migration: **between the two, the app does not work with the development database.**

## 7. Personal testing

[manual-test-checklist.md](manual-test-checklist.md), in this order: **A** (what you already tested), **B** (your earlier findings), **D** (one full journey),
**C** (what is new), **E** (everywhere). **F** lists what cannot be tested yet.

Then: "Why I built it this way" and "Credits" in the README in your own words, and one rehearsal.
