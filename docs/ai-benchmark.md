# AI benchmark: wish reading (26 Dec 2026)

How well `WishReader` turns a text into attributes a member wants, wants to avoid, or calls important. Measured with
`WishAccuracyTests.LiveAccuracyPerKind` against the real Groq API. Every wish is invented.

## Result

| Set | Wishes | Answered | Precision | Recall | F1 | Everything right |
|---|---|---|---|---|---|---|
| Main set | 46 | 46 | 94.2% (65 of 69) | 95.6% (65 of 68) | 94.9% | 41 of 46 |
| **Held-out set** (never used to change the instructions) | 24 | 24 | **97.2%** (35 of 36) | **100%** (35 of 35) | **98.6%** | 23 of 24 |

- **Wrong side** (a wanted thing read as avoided, or the other way round): 0 in both sets. This would be the worst mistake.
- The free plan refused the main model often. The backup model answered 18 of 46 and 10 of 24 wishes, so the numbers are for both models together.
- Half of the answers came within 0.3 s, the slowest after 1 s.

| Kind | Main set, everything right | Held-out |
|---|---|---|
| English | 24 of 26 | 13 of 14 |
| Arabic and Jordanian Arabic | 9 of 10 | 7 of 7 |
| Mixed languages and slang | 3 of 4 | 1 of 1 |
| Changing one's mind | 2 of 2 | 1 of 1 |
| Trying to give the AI orders | 1 of 2 | 1 of 1 |
| Nothing to compare | 2 of 2 | |

Mistakes of the main set: "calm" read as Chill instead of Quiet, "museums" as History instead of Culture, "cozy" not read as Casual, one extra Chill, and
one text that contained a finished answer got "Padel" added. That last one is why the member sees and corrects everything first.

## How to read these numbers

- We wrote the wishes and the labels ourselves, and the sets are small. They show that the feature works, not how it does with thousands of real people.
- A label is a pair such as (Outdoor, want). A wrong side counts as one miss and one wrong prediction. Leaving something out never earns points.
- Each wish goes through `WishReader` as the page sends it: main model first, then the backup, 8 s per attempt and 15 s in total.
- A mistake is safe: the member corrects it before submitting, and C# calculates every score.
- The older benchmark (23 Dec) measured something else, how important each part is, so the two cannot be compared.

## How to run it

```powershell
$env:GATHER_LIVE_AI = "1"
$env:GATHER_GROQ_KEY = "<your key>"          # never commit it
$env:GATHER_GROQ_MODELS = "openai/gpt-oss-120b,qwen/qwen3.8-27b"
$env:GATHER_WISH_SUITE = ""                  # or "heldout"
dotnet test MasterpieceMVC.Tests/MasterpieceMVC.Tests.csproj --filter "FullyQualifiedName~LiveAccuracyPerKind" --logger "console;verbosity=detailed"
```

Normal test runs skip it, so they never call an AI.
