# Final demo: set up, reset, switch over

The final demo has **its own** folder, database and port. Setting it up changes nothing in the older demo (5299, `GatherBatch12Demo`) or in Visual Studio (5224).

| | |
|---|---|
| Program and photos | `C:\Users\user\GatherFinalDemo` (`app`, `root`) |
| Database | `GatherFinalDemo` on the SQL Server service, 12 migrations |
| Ready state | `GatherFinalDemo-ready-2.bak` in SQL Server's backup folder |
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
powershell -ExecutionPolicy Bypass -File tools\demo\backup-demo.ps1 -Name GatherFinalDemo-ready-3
```

Then restore with the same `-Name`. The scripts refuse any database without "Demo" in its name, and a backup is never overwritten.

## Bringing the code into `finish/day-v2`

**23 Dec 2026: steps 1 to 5 and 8 are done. Steps 6, 7 and 9 are open.** The older demo (5299) is stopped and stays stopped: its pages come from this checkout, which is now newer than its program.

The older demo reads its pages from this checkout, so it changes with the merge. That is why it is stopped first.

| # | Step | Check |
|---|---|---|
| 1 | Stop Visual Studio's run and the older demo | 5224 and 5299 do not answer |
| 2 | Back up the development database (below). A copy from 23 Dec is already in `C:\Users\user\Gather-before-final-2026-12-23`; make a new one only if you worked in Gather since then | The files exist |
| 3 | `git branch backup/finish-before-final finish/day-v2` | `git branch` lists it |
| 4 | On `finish/day-v2`: `git merge --no-ff claude/batch15` | No conflicts. Your own changes in `launch.json`, `appsettings.Development.json` and the tracker HTML stay as they are |
| 5 | `dotnet test MasterpieceMVC.Tests/MasterpieceMVC.Tests.csproj --filter "FullyQualifiedName!~LocalDb"` | 470 passed, 3 skipped |
| 6 | `dotnet ef database update --project MasterpieceMVC --configuration Release` | 12 migrations. Four new ones since the older demo. **Without this step the app does not work with the development database** |
| 7 | Run from Visual Studio, look at Rooms 20, 21 and 22 without changing them | Same options and order as before |
| 8 | Publish again: `dotnet publish MasterpieceMVC -c Release -o C:\Users\user\GatherFinalDemo\app` | The demo starts |
| 9 | Your pass with [manual-test-checklist.md](manual-test-checklist.md), then one rehearsal | |

**Rehearsed on 23 Dec 2026** with a copy of the real development database: the four migrations ran, and all 1,545 rows in 55 tables, with Rooms 20, 21 and 22 and their
saved options, stayed the same.

**Backup of the development database.** Easiest, while LocalDB is stopped (`sqllocaldb info MSSQLLocalDB` says *Stopped*): copy `Gather.mdf`, `Gather_log.ldf` and
`MasterpieceMVC/App_Data` to a new folder. While it runs, use a backup file instead. Use the database name from your connection secret; `Gather` is the name in the README. The app must have been started
once, so that LocalDB runs.

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -Q "BACKUP DATABASE [Gather] TO DISK = N'$HOME\Gather-before-final.bak' WITH CHECKSUM; RESTORE VERIFYONLY FROM DISK = N'$HOME\Gather-before-final.bak' WITH CHECKSUM"
```

**Going back.** Stop the app. With copied files: put `Gather.mdf` and `Gather_log.ldf` back while LocalDB is stopped. With a backup file:
`RESTORE DATABASE [Gather] FROM DISK = … WITH REPLACE`. Then open the branch `backup/finish-before-final`. Restore both
together: the older code does not know the newer tables. The older demo needs only the older branch; its database was never changed.

Also copy `MasterpieceMVC/App_Data` (uploaded photos and documents). It is not in Git and not in the database backup.
