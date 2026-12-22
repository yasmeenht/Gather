# Final demo: set up, reset, switch over

The final demo has **its own** folder, database and port. Setting it up changes nothing in the older demo (5299, `GatherBatch12Demo`) or in Visual Studio (5224).

| | |
|---|---|
| Program and photos | `C:\Users\user\GatherFinalDemo` (`app`, `root`) |
| Database | `GatherFinalDemo` on the SQL Server service, 11 migrations |
| Ready state | `GatherFinalDemo-ready.bak` in SQL Server's backup folder |
| Scripts | `tools/demo/`: `start-demo.ps1`, `backup-demo.ps1`, `restore-demo.ps1`, `move-dates.sql` |

## Every day

Start, in the project folder:

```powershell
powershell -ExecutionPolicy Bypass -File tools\demo\start-demo.ps1
```

Reset after a rehearsal (stop the demo first with Ctrl+C):

```powershell
powershell -ExecutionPolicy Bypass -File tools\demo\restore-demo.ps1
```

**Dates.** The plans are between 23 and 31 January 2027. For a later presentation, stop the demo, set `@weeks` at the top of `move-dates.sql`, then:

```powershell
sqlcmd -S localhost -E -C -b -I -d GatherFinalDemo -i tools\demo\move-dates.sql
```

Save that as a new ready state:

```powershell
powershell -ExecutionPolicy Bypass -File tools\demo\backup-demo.ps1 -Name GatherFinalDemo-ready-2
```

Then restore with the same `-Name`. The scripts refuse any database without "Demo" in its name, and a backup is never overwritten.

## Bringing the code into `finish/day-v2` (Yasmeen's decision)

The older demo reads its pages from this checkout, so it changes with the merge. That is why it is stopped first.

| # | Step | Check |
|---|---|---|
| 1 | Stop Visual Studio's run and the older demo | 5224 and 5299 do not answer |
| 2 | Back up the development database (below) | The file exists |
| 3 | `git branch backup/finish-before-final finish/day-v2` | `git branch` lists it |
| 4 | On `finish/day-v2`: `git merge --no-ff claude/batch15` | No conflicts. Your own changes in `launch.json`, `appsettings.Development.json` and the tracker HTML stay as they are |
| 5 | `dotnet test MasterpieceMVC.Tests/MasterpieceMVC.Tests.csproj --filter "FullyQualifiedName!~LocalDb"` | 461 passed, 3 skipped |
| 6 | `dotnet ef database update --project MasterpieceMVC --configuration Release` | 11 migrations. Three new ones since the older demo |
| 7 | Run from Visual Studio, look at Rooms 20, 21 and 22 without changing them | Same options and order as before |
| 8 | Publish again: `dotnet publish MasterpieceMVC -c Release -o C:\Users\user\GatherFinalDemo\app` | The demo starts |
| 9 | Your pass with [manual-test-checklist.md](manual-test-checklist.md), then one rehearsal | |

**Backup of the development database.** Use the database name from your connection secret; `Gather` is the name in the README. The app must have been started
once, so that LocalDB runs.

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -Q "BACKUP DATABASE [Gather] TO DISK = N'$HOME\Gather-before-final.bak' WITH CHECKSUM; RESTORE VERIFYONLY FROM DISK = N'$HOME\Gather-before-final.bak' WITH CHECKSUM"
```

**Going back.** Stop the app. Restore that file with `RESTORE DATABASE [Gather] FROM DISK = … WITH REPLACE`, and open the branch `backup/finish-before-final`. Restore both
together: the older code does not know the newer tables. The older demo needs only the older branch; its database was never changed.

Also copy `MasterpieceMVC/App_Data` (uploaded photos and documents). It is not in Git and not in the database backup.
