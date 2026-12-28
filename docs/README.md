# Gather documentation

| I want to… | Read |
|---|---|
| Set the project up and run it | [../README.md](../README.md#getting-started); prove it on an empty database: [fresh-install.md](fresh-install.md) |
| Understand how the parts fit together | [architecture.md](architecture.md) |
| Follow the backend step by step | [backend-explained.md](backend-explained.md) |
| Understand the tables | [database.md](database.md); interactive viewer: open `database-viewer/database.html` in a browser |
| See what a user can do from start to finish | [business-cycles.md](business-cycles.md) |
| Find a page or a form action | [addresses.md](addresses.md) |
| Know what the AI does, and does not do | [ai-features.md](ai-features.md); measured results: [ai-benchmark.md](ai-benchmark.md) |
| Understand how the top 3 is chosen | [recommendation-scoring.md](recommendation-scoring.md); interactive version: open `scoring-flow.html` in a browser |
| Use Gather as a restaurant, activity, guide or event business | [partner-guide.md](partner-guide.md) |
| Know what each number of the partner Insights means | [insights.md](insights.md) |
| Know who may do what | [security.md](security.md) |
| Know which personal data is stored, and for how long | [privacy.md](privacy.md) |
| Keep pages usable by keyboard and screen reader | [accessibility.md](accessibility.md) |
| Configure email, AI or a server | [configuration.md](configuration.md); names of all secrets: [secrets.example.json](secrets.example.json) |
| Run or write tests | [testing.md](testing.md) |
| Give the prepared demonstration | [demo-guide.md](demo-guide.md) |
| See what is unfinished | [limitations.md](limitations.md) |
| See which improvements were made after the submission, and why | [improvement-tracker.md](improvement-tracker.md) |

## Reports

Dated evidence. They describe the project on the day they were written.

| Report | What it covers |
|---|---|
| [mvc-conversion.md](reports/mvc-conversion.md) | From an internal JSON API to traditional MVC, and the comparison with the version before |
| [final-qa-2026-12-28.md](reports/final-qa-2026-12-28.md) | The last QA round: every reported and every new problem, its cause, its fix and the checks |
| [final-regression.md](reports/final-regression.md) | The complete application after the improvement batches |
| [browser-regression.md](reports/browser-regression.md) | Browser checks of all business cycles before that conversion |
| [security-audit.md](reports/security-audit.md) | The early security review that led to today's rules |

The plans, design audit, study guides and earlier reports are in [history/](history/README.md).

To check the table data after a schema change: `node docs/database-viewer/validate.js`.
