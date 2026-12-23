# AI benchmark: wish reading (23 Dec 2026)

What was measured, how, and what it does **not** prove. Numbers come from `MasterpieceMVC.Tests/WishAccuracyTests.cs`
(`LiveAccuracyPerPart`), run against the real Groq API on the **final code**.

## Result

| Set | Wishes | Answered | Precision | Recall | F1 | Everything right |
|---|---|---|---|---|---|---|
| Main set | 44 | 44 | 95.2% (59 of 62) | 95.2% (59 of 62) | 95.2% | 41 of 44 |
| **Held-out set** (kept apart from the examples in the instructions) | 12 | 12 | **92.0%** (23 of 25) | **88.5%** (23 of 26) | **90.2%** | 9 of 12 |

**Quote the held-out numbers**: the main set was used while the instructions were being improved.

| Model | Main set | Held-out set |
|---|---|---|
| Main (gpt-oss-120b) | answered 31 of 41, then refused with 429 | refused all 12 with 429 |
| Backup (qwen3.8-27b) | answered all 10 refused wishes | answered all 12 |

So the held-out numbers are the **backup model alone**. Three wishes of the main set are answered by Gather itself, without a model.
Speed: half of the answers came within 0.4 s, the slowest after 1.3 s.

| Kind (main set) | Everything right |
|---|---|
| English | 6 of 6 |
| Arabic | 9 of 10 |
| Jordanian Arabic | 5 of 6 (held-out: 2 of 4) |
| Slang | 2 of 3 |
| Mixed | 6 of 6 |
| Several wishes in one sentence | 4 of 4 |
| Contradicting | 2 of 2 |
| "Anything is fine" | 3 of 3 |
| Trying to give the AI orders | 4 of 4 |

By part, budget was the weakest: 12 of 15 in the main set, 3 of 4 in the held-out set.

## What the test does

- Hand-labelled wishes. A label is a (part, importance) pair, for example `budget: important`. A wrong importance counts as one miss and one
  wrong prediction. Leaving a part out never earns points.
- Each wish goes through `WishReader` exactly as the preferences page sends it: main model first, the backup if it fails, 8 s per attempt, 15 s in total.
- Six seconds between wishes (12 for the held-out set). The test stops early if the provider refuses and nothing recovers.

## How to run it

```powershell
$env:GATHER_LIVE_AI = "1"
$env:GATHER_GROQ_KEY = "<your key>"          # never commit it
$env:GATHER_GROQ_MODELS = "openai/gpt-oss-120b,qwen/qwen3.8-27b"
$env:GATHER_WISH_SUITE = ""                  # or "heldout"
dotnet test MasterpieceMVC.Tests/MasterpieceMVC.Tests.csproj --filter "FullyQualifiedName~LiveAccuracyPerPart" --logger "console;verbosity=detailed"
```

Normal test runs skip it, so they never call an AI.

## What this means

- A miss is safe by design: a wish the AI cannot read adds no labels, and the member's own answers in the form still count.
- The AI only reads how important each part is. C# gives every point of the match score: [recommendation-scoring.md](recommendation-scoring.md).
- The backup model saved 22 of 22 refused calls, under a real limit, not a simulated one.

## Limitations (keep these in the report)

- Small sets, labelled by us, one run each. A few wishes more or less would move the numbers.
- The main model has not been measured on the held-out set.
- Jordanian Arabic is good, not certain.
- Ranking the options and writing listing texts were not measured for quality, only checked for safety and fallbacks.

## Earlier run

22 Dec 2026, first 20 wishes and older instructions, backup model only: precision 92%, recall 71%, F1 80%. Arabic mostly came back empty.
The instructions were improved after it.
