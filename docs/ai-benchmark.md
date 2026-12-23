# AI benchmark: wish reading (22 Dec 2026)

What was measured, how, and what it does **not** prove. Numbers come from Codex's live suite
`MasterpieceMVC.Tests/WishAccuracyTests.cs` (`LiveAccuracyPerPart`), run against the real Groq API.

> **Older than the code.** These results are for the first 20 wishes. The set now has 32 wishes and the model's
> instructions changed afterwards (Codex, through `617bdc5`). No live run has been made since.

## What the test does

- 20 hand-labelled wishes in six kinds: English, Arabic, slang, indifference ("anything is fine"),
  mixed, and prompt injection.
- Each wish goes through `WishReader` exactly as the preferences page sends it: main model first, the
  backup model if the main one fails, every attempt bounded (8 s per attempt, 15 s in total).
- A label is a (part, importance) pair, for example `budget: important`. A wrong importance counts as
  one miss and one wrong prediction. Leaving a part out never earns points.
- Six seconds between wishes so the run does not burst through the provider quota. The test stops
  early if the provider refuses (401, 403 or 429) and nothing recovers.

## How to run it

```powershell
$env:GATHER_LIVE_AI = "1"
$env:GATHER_GROQ_KEY = "<your key>"          # never commit it
$env:GATHER_GROQ_MODELS = "openai/gpt-oss-120b,qwen/qwen3.8-27b"
dotnet test MasterpieceMVC.Tests/MasterpieceMVC.Tests.csproj --filter "FullyQualifiedName~LiveAccuracyPerPart" --logger "console;verbosity=detailed"
```

Normal test runs skip it, so they never call an AI.

## Results

**The main model (gpt-oss-120b) answered 429 Too Many Requests on every call in all three runs** (the
account's quota for that model was used up). So every number below is the **backup model
(qwen3.8-27b) alone**. The main model's accuracy is still unmeasured.

| Run | Wishes reached | Answered | Precision | Recall | F1 | Exact match | Latency p50 / max |
|---|---|---|---|---|---|---|---|
| 1 | 10 of 20 (stopped: refusal with no recovery) | 9/10 | 8/8 (100%) | 8/12 (66.7%) | 80.0% | 6/10 | 308 ms / 812 ms |
| 3 | 16 of 20 (stopped: backup timeout at 8 s + 429) | 15/16 | 12/13 (92.3%) | 12/17 (70.6%) | 80.0% | 10/16 | 287 ms / 8.1 s |

Run 2 reached all 20 wishes, but only its per-attempt lines were captured, not its summary, so it is
left out of the table.

By kind, run 3 (run 1 for Arabic):

| Kind | Result |
|---|---|
| English (6) | 100% precision and recall |
| Slang (3) | 100% |
| Indifference (3) | 2 answered, 1 exact; recall 1/2 |
| Arabic (4) | weak: 3 answered but **empty**, recall 0/4 (run 1) |
| Mixed, injection | not reached in the runs that printed a summary |

By part (run 3): hours 3/3, interests 2/2, budget 3/4, setting 2/4, dates 1/2, city 1/2.

## What this means

- When the model answers, it is rarely wrong (precision 92–100%). Mostly it **misses** things
  (recall about 70%), and it misses Arabic almost completely.
- A miss is safe by design: a wish the AI cannot read simply adds no labels, and the member's own
  answers in the form still count. Nothing is invented.
- The backup model saved 15 of 16 calls the main model refused. This is the recovery path working
  under a real quota failure, not a simulated one.

## Limitations (keep these in the report)

- Small set (20 wishes), labelled by us, not an independent dataset.
- Main model not measured (quota). Re-run when its daily quota resets before quoting any number for it.
- Mixed and injection wishes were not reached in the runs with a summary. Injection *safety* is
  covered offline by `HostileOrBrokenRepliesAreRejected` and `AiResponseValidatorTests`, not by this run.
- Arabic support should be described as "not reliable yet".
- One timeout (8 s) in run 3 shows the attempt limit working. It also shows that slow answers are dropped.
