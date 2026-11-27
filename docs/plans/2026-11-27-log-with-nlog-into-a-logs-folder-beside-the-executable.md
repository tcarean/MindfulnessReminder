# Log with NLog into a Logs folder beside the executable

Saved with the task as `docs/plans/2026-11-27-log-with-nlog-into-a-logs-folder-beside-the-executable.md`.
Branch `claude/Log-with-NLog-into-a-Logs-folder-beside-the-executable`, in
`.claude/worktrees/Log-with-NLog-into-a-Logs-folder-beside-the-executable`.

## Context

The owner asked on 2026-11-27 for the log to go into a subfolder named `Logs`, written with
NLog as FlatCheck does (`E:\Photografie\Code\FlatCheck`, ADR 0070 there, `LogSetup.cs`,
`docs/design/logging.md`). Today the decision log is `log.txt` + `log.1.txt` (256 KB, one
rotation) in `%LOCALAPPDATA%\MindfulnessReminder\`, written by `FileDecisionLog` (Core), lines
`yyyy-MM-dd HH:mm:ss  text` (R-110 to R-114, ADR 0073). The project takes no package in Core or
App (ADR 0041); the owner's request is the "asking" the rule "Packages" needs, and a new ADR
supersedes that part.

The owner's answers (2026-11-27):

1. **Folder:** `Logs` beside the executable, as FlatCheck; the fallback, as FlatCheck's, is
   `%LOCALAPPDATA%\MindfulnessReminder\Logs` when that folder cannot be written. The owner was
   told that `release.ps1 -Build` empties `artifacts\X.Y.Z\` and the log with it, and will no
   longer run the copy from there. **No change to the release scripts.**
2. **Line:** FlatCheck's layout plus the UTC offset on every line:
   `2026-11-27 10:33:06.1234 +02:00 INFO  [12345:1] Coordinator Periodic reminder shown: Ground yourself`
   (this answers Q12 of the second review).
3. **Packages:** NLog 6.2.2 alone, its plain file target (one writer at a time: the mutex;
   `--preview` and `--detect` write nothing). No `NLog.Targets.AtomicFile`.
4. **Crash:** the `Crashed:` line at `FATAL`, `Exception.ToString()` (stack included) below it.

Assumptions (stated, not asked; each is FlatCheck's choice where it has one):

- Files: `MindfulnessReminder.log`, rolled by NLog past 1 MiB to `MindfulnessReminder_01.log`,
  `_02`..., at most 5 files kept (FlatCheck's measured `MaxArchiveFiles` = 5). Kept open,
  auto-flush, UTF-8 without BOM, a lone surrogate written as U+FFFD (R-110 keeps it).
- Configured in code, no `NLog.config`, on a private `LogFactory` whose configuration is set
  before any logger exists (so a stray `NLog.config` is never loaded).
- The seam stays `IDecisionLog`; every text of R-111 to R-113 stays word for word. All lines are
  `INFO` except the crash's `FATAL`. Logger names: `Process` (start, exit, crash),
  `Coordinator`, `Settings` (store and `SettingsCommit`), `AutoStart` (`StartupRegistrar`).
- Text is still folded to one line (` | `); the stamp is rendered in Core from
  `DateTimeOffset.Now` (unambiguous in the repeated autumn hour), passed as an event property.
- As FlatCheck: the start line names the log folder (and says when it is the fallback); a last
  line `Exited after <N> min` on a clean exit; an exception on another thread
  (`AppDomain.UnhandledException`) is logged at `FATAL` too.
- When the folder beside the executable cannot be written and Windows cannot name
  `%LOCALAPPDATA%`, nothing is written (as today: never the working or temp folder).
- The old `log.txt` / `log.1.txt` are left where they are, untouched.
- NLog's BSD-3-Clause notice ships as `THIRD-PARTY-NOTICES.md` next to the exe, like `LICENSE`;
  About is unchanged.

## Steps

1. **Worktree and plan.** `git worktree add .claude/worktrees/<Task> -b claude/<Task> main`;
   this plan into `docs/plans/`.
2. **Requirements** (`docs/requirements.md`): rewrite R-110 (folder, fallback, probe, file names,
   rolling, layout, encoding, swallow rule, logger names); R-111 adds `; log folder: <path>` and
   the fallback note; R-114 the `FATAL` line with the stack, and the other-thread exception; new
   R-115 the exit line; new R-094 `THIRD-PARTY-NOTICES.md` copied next to the exe, one section
   per package Core or App references.
3. **ADR 0097** "The decision log with NLog, in Logs beside the executable": supersedes 0041 in
   part (no package in Core or App) and 0073 in part (the file, its folder, its line, its
   writer); their Status lines say so (ADR 0024). Check 0076 and 0088 for sentences that name
   `log.txt`/`FileDecisionLog` (dated note if inside a Decision).
4. **Package.** `Directory.Packages.props`: `NLog` 6.2.2 with its "why"; `PackageReference` in
   `src/MindfulnessReminder.Core/MindfulnessReminder.Core.csproj`; lock files of Core, App and
   Tests updated by restore and committed.
5. **Tests first** (red, then green), in `tests/MindfulnessReminder.Tests/`:
   - `LogSetupTests.cs` (replaces `FileDecisionLogTests.cs`), each on a temp folder: first write
     creates `Logs` and one line matching the layout (offset, level, `[pid:tid]`, logger); a
     message with `{0}` / `{name}` written as is; line breaks folded; no BOM; lone surrogate ->
     U+FFFD; rolling at the limit keeps exactly 5 files (size limit injectable for speed, the
     constants pinned separately: 1 MiB, 5); fallback when the beside folder cannot be created,
     and when the newest log there is read-only; both unwritable -> nothing thrown; empty
     fallback root -> nothing written; `FATAL` line followed by the exception's `ToString()`;
     the next process (a second factory on the same folder after the first is closed) appends.
   - `DecisionLogTests.cs`: `FormatLine` tests become `Fold` and `Stamp` tests
     (`2026-10-25 02:30:00.0000 +03:00` and the same wall time at `+02:00`); `Started` with the
     folder and the fallback note; `Exited`.
   - `LicenseHeaderTests.cs` (or a new `ThirdPartyTests.cs`): `THIRD-PARTY-NOTICES.md` item in
     the App csproj with `CopyToOutputDirectory="PreserveNewest"`; every `PackageReference` of
     Core and App has a `## <name>` section.
   - `FakeDecisionLog.cs` gains the crash member.
6. **Code.**
   - Core `Logging/LogSetup.cs` (port of FlatCheck's, cut to this app): `FolderName = "Logs"`,
     `FileName`, `FileSizeLimit`, `FilesKept`, `LineLayout`, `ResolveFolder` + `CanWrite` +
     `NewestLog`, `Build(folder, fileSizeLimit)`, `Open(baseDirectory, fallbackRoot)` returning
     a `DecisionLogFile`.
   - Core `DecisionLogFile.cs` (`IDisposable`: owns the `LogFactory`, `Folder`, `FellBack`,
     `For(loggerName)` -> `IDecisionLog`, `Dispose` flushes and shuts down) and
     `NLogDecisionLog.cs` (an `IDecisionLog` over one `Logger`: `LogEventInfo` with the folded
     text, the `stamp` property, no parameters).
   - `IDecisionLog`: add `Fatal(string text, Exception exception)`; `NullDecisionLog` too.
   - `DecisionLog.cs`: `Fold`, `Stamp`, `Exited`; `Started` takes the folder and the fallback
     flag; remove `FormatLine`, `MaxBytes`, `ShouldRotate`. Delete `FileDecisionLog.cs`.
   - App `App.xaml.cs`: `LogFolder()` gone; `_logFile = LogSetup.Open(AppContext.BaseDirectory,
     LocalApplicationData)`; the four named loggers wired into the store, the registrar, the
     coordinator; `ReportCrash` writes `Fatal(..., exception)`; `AppDomain.UnhandledException`
     hooked; `OnExit` writes `Exited` and disposes the log file last.
   - App csproj: `THIRD-PARTY-NOTICES.md` copied like `LICENSE`. Root `THIRD-PARTY-NOTICES.md`
     with NLog's role and the BSD-3-Clause text (copied from FlatCheck's notice).
7. **Docs.** New `docs/design/logging.md` (Covers the logging files and tests; the mechanics,
   the measured rolling), `docs/design/README.md` index, `docs/design/code-map.md` entries;
   `CLAUDE.md` (intro, the rule "Zero external dependencies" becomes "One package, NLog",
   Layout, Read before touching, the refresh steps note that `-Build` empties
   `artifacts/<version>/` and its `Logs/`); `README.md` (where the log is, that a new build
   empties the folder and its log, the five files of 1 MB, NLog in the licence section);
   `CHANGELOG.md` under `[Unreleased]`. The version is the owner's: this warrants a minor bump.
8. **Gate**: `scripts/verify.ps1` green (no script changes, so no process tests); commit on the
   branch.
9. **Review loop** (the owner's word): an `Agent` with `model: opus`, `effort: max`, clean
   context, reviews the branch's diff against `main` for bugs; I verify each finding, fix the
   real ones test-first, gate, commit; then a new Opus max review of **the fixes alone**
   (the diff since the previous review's commit); repeat until a round finds no bug, at most 6
   rounds. Each round's findings and what became of them go in the plan file, under "The
   reviews of the branch".
10. **The second review's file.** Check what this change touches in
    `docs/reviews/2026-11-27-second-application-code-review.md` and record it there: Q12
    answered (the offset on every line, ADR 0097); CR-05's "left for the owner" now reads
    the log in `Logs\MindfulnessReminder.log`; "Found sound" names `FileDecisionLog`, now
    gone; CR-21 (the code map is updated here); nothing else expected (CR-13's summary texts,
    CR-04's crash order and Q8 unchanged). Report the result.
11. **`/wrap-up`**: CHANGELOG, docs, commit, merge proposal.

## Verification

- `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify.ps1` green after every
  commit; the new tests red before the code, green after.
- `MindfulnessReminder.exe --preview` and `--detect` from the worktree build create no `Logs`
  folder (they write nothing).
- Left for the owner (a tray start from the worktree would repair auto-start, R-006): after the
  merge, a copy run from outside `artifacts\` writes `Logs\MindfulnessReminder.log` beside it,
  the first line with the folder, `INFO` lines with the offset, and `Exited after N min` on Exit.

## The reviews of the branch

The owner asked on 2026-11-27 for a review by an Opus subagent at maximum effort once the work
was done, then a review of the fixes alone after each round of fixes, until a round finds no
bug or six rounds have run.

### Round 1, of `d7d149c` (the whole change)

No high-severity defect. The reviewer ran its experiments in a copy outside the repository
(525 tests green there, a locked-mode restore, a publish with `NLog.dll` and
`THIRD-PARTY-NOTICES.md`), and found sound: no `NLog.config` is read, braces are kept, a logger
after its factory is disposed writes nothing, the rolling keeps five files, the `FATAL` line
and the stack survive a fail-fast and a worker-thread crash, the order of `OnExit`, no exception
escapes, and the notice matches NLog's `LICENSE.txt` at 6.2.2. Five findings, each checked here:

1. `${exception:format=ToString}` flattens an `AggregateException` (NLog's `flattenException`
   is on by default): one inner exception is written in its place, several as a copy with no
   stack, against R-114. Not reachable today (no task in `src/`). Fixed:
   `flattenException=false`; `R114_An_aggregate_exception_is_written_whole_with_its_own_stack`,
   red for one and two inner exceptions before the fix (`Expected: "System.AggregateException:
   One or more er"...`, `Actual: "System.InvalidOperationException: inside "...`).
2. The probe opened the highest-numbered file only, where NLog goes on in the plain file while
   it exists below the limit: a read-only plain file beside a writable `_03` passed the probe and
   lost every line. Fixed: the probe opens both. `R110_A_read_only_plain_file_beside_newer_rolled_files_sends_the_log_to_the_fallback`,
   red before (`Assert.True() Failure`). The two tests whose setups were that state were renamed
   and their comments say what they show.
3. `R110_A_later_start_goes_on_in_the_newest_rolled_file` could not catch a new file at every
   start. Strengthened: the same files before and after, the captured newest file grown. Green
   before and after: the behaviour was right.
4. The ADR, `Directory.Packages.props`, `LogSetup.Build` and `logging.md` credited the mutex with
   keeping a second writer away; the mutex is one per session. What does it is the share mode
   NLog opens the file with and the probe, which the reviewer measured with two processes (the
   second fell back, no line lost). The texts and R-110 now say so.
5. `CLAUDE.md`'s refresh steps still started the copy in `artifacts/<version>/`. Reworded: the
   copy is made outside `artifacts/` and started there.

### Round 2, of `c48b23c` (the fixes of round 1 alone)

The five fixes do what they claim, against NLog 6.2.2's source and in copies of both commits:
with `d7d149c`'s `LogSetup.cs` the new tests fail (both aggregate cases and the read-only plain
file), the strengthened restart test fails under `ArchiveOldFileOnStartup = true` where its old
version passed, and with the fix 528 of 528 pass. `flattenException` is read only for an
`AggregateException`; a plain exception, inner exceptions and one with `Data` render as before.
The new probe refuses a folder NLog could have written only in abnormal states (a read-only full
or empty plain file), with the lines kept in the fallback; no ordinary state was found to do it.
Four findings, checked here:

1. No test held R-110's sentence that a second copy falls back while the first holds the file,
   on which the choice against `NLog.Targets.AtomicFile` rests. Added
   `R110_A_second_copy_while_the_first_holds_the_file_falls_back_and_the_first_keeps_every_line`:
   red with `KeepFileOpen = false` put in by hand (`Assert.True() Failure`), green as it is.
2. The start line said `(fallback: the folder beside the executable cannot be written)` when the
   folder could be written and a copy in another session held the file. Now `(fallback: the log
   beside the executable cannot be written)`, R-111 first, its test red before the code.
3. NLog skips an empty plain file; the texts said it goes on in the plain file "while it exists
   below the limit". Now "while it is not empty and below the limit". No behaviour changes: the
   probe opens both.
4. `LogSetup.Build`'s comment said the target shares the file "for reading alone"; it shares it
   for reading and deleting.

### Round 3, of `510617f` (the fixes of round 2 alone)

The new test of a second copy is sound: with `KeepFileOpen = false` in a copy it alone fails
(`Assert.True() Failure` at `Assert.True(second.FellBack)`), it has no timing dependency (the
target is synchronous, `OpenFileCacheTimeout` is 0), and 200 runs, eight at a time, gave no
failure. The start line's new note is true wherever the fallback is taken, and R-111, the code
and the test agree word for word; the share mode is as the comment now says (NLog's
`CreateFileStream`: `FileShare.Read`, and `Delete` by default). One finding, checked here:

1. "NLog goes on in the plain file while it is not empty and below the limit" is NLog's choice
   at a start only; before each write it rolls a file of the limit less one byte, and then opens
   the rolled files from `_01` until one is not full. Measured by the reviewer at the real limit:
   a plain file of 1048575 bytes beside `_03` sent the line into a new `_01`. With a read-only
   full `_01` in that state the probe of the plain and the newest file passed and the lines were
   lost. Fixed by not restating NLog's rule: the probe opens every file of the log
   (`LogFiles`, which replaces `NewestLog`), and the texts say which file NLog opens depends on
   the sizes. `R110_A_read_only_rolled_file_between_the_plain_and_the_newest_one_sends_the_log_to_the_fallback`,
   red before (`Expected: True`, `Actual: False`). Also corrected: round 2's record said "four
   fixes" for round 1's five.

### Round 4, of `1299ac9` (the fix of round 3 alone)

No behavioural defect: probing every file closes the hole in every state NLog 6.2.2 produces
(it only ever opens the plain file or `_{n:00}`), the new test is the only one of 27 that fails
with the old probe, and the states NLog leaves itself (2000 lines and 60 restarts up to `_200`,
NLog's own empty plain file beside five rolled ones) never fall back. `LogFiles` orders `_99`
before `_100` and skips overflowing and malformed numbers without throwing. Three findings,
checked here:

1. The texts still restated NLog's rule, wrongly in details: an empty plain file beside rolled
   ones sends the line to the newest rolled file, a full plain file goes straight to the newest
   one, and the walk through the rolled files happens only at exactly the limit less one byte.
   The rule is no longer stated: `LogFiles`' comment and `logging.md` say it depends on the sizes
   and the version, and the consequence the texts had left out is in R-110, the ADR and the note:
   a read-only old file sends every start to the fallback until it is cleared.
2. The `.logx` check in `LogFiles` was dead: `MindfulnessReminder_03.logx` is never listed for
   the pattern `MindfulnessReminder_*.log` (measured on .NET 8 and, by the fifth review, with
   cmd's `dir` too, which does match short names: none can start with that 20-character
   prefix); with it removed the tests passed. Removed; the test line stays, with a comment, as the
   pin of the outcome. (Corrected with round 5: the first wording gave .NET 8's matcher as the
   reason.)
3. Before this commit, the probe opened files sharing writes while NLog shares reads and deletes only, so a
   file another program writes and shares passed the probe and NLog dropped every line. The
   probe now uses NLog's share mode. `R110_A_file_another_program_writes_sends_the_log_to_the_fallback`,
   red before (`Expected: True`, `Actual: False`).

### Round 5, of `92d908b` (the fix of round 4 alone)

No behavioural defect. The share mode is NLog 6.2.2's exactly (`CreateFileStream`: `Append`,
`Write`, `FileShare.Read`, and `Delete` with `EnableFileDelete`, the default), and against every
holder the reviewer tried the new probe agrees with NLog writing alone: writers sharing writes
fail both, readers sharing writes pass both, readers not sharing writes fail both. Measured:
Git for Windows' `tail -f` keeps the file open and the log stays beside; `Get-Content -Wait`
does not keep it open. Reasoned, not measured: editors read and close, Defender scans below the
share checks, the indexer and user-mode scanners read sharing writes, the previous copy closes
its log before the mutex, and a restart after a crash comes once the process has ended. The new test is the only one that fails with the old
mode. Three findings, checked here:

1. Nothing tested that a reader sharing writes passes the probe: with the probe tightened to
   `FileShare.None` all 28 tests passed. Added
   `R110_A_reader_that_shares_writes_leaves_the_log_beside_the_executable`, red with
   `FileShare.None` put in by hand, green as it is.
2. A test comment and round 4's record said NLog shares "reads only", the wording round 2 had
   corrected once; both now say reads and deletes.
3. The reason given for removing the `.logx` check was .NET 8's matcher; the real one is that no
   8.3 short name can start with the 20-character prefix, so the removal holds under any matcher.
   The comment in `LogFiles`, the test's and round 4's record say so.

### Round 6, of `e070875` (the fixes of round 5 alone), the last the owner allowed

No behavioural defect; the three claims hold. The new test proves its name and is reliable (80
runs of the class across eight processes, 29 of 29 each time); NLog's handle measured as
`Write` access sharing `Read` and `Delete`, as the probe; the 8.3 wording is true (a short name
is at most 12 characters). Two text findings, checked here:

1. The new test's comment said any probe tighter than NLog's share mode fails it; one that stops
   sharing deletes does not (all 29 tests passed with `FileShare.Read`), since the reader holds
   no delete access, nor does `tail -f`. The comment now says what the test pins. Not added: a
   holder with delete access, which a `FileStream` cannot ask for; the cost of the gap is a
   needless fallback, never a line.
2. Round 5's record gave editors, Defender and the indexer as tried; only `tail -f` and
   `Get-Content -Wait` were measured. The record now says which was measured and which reasoned.

Six rounds have run, so the loop ends here: the fixes of round 6 are two comments, reviewed by
no seventh round.

## What deviated from the plan

- The probe grew past FlatCheck's. The plan had the folder, a probe file and the newest file;
  the reviews made it open every file of the log (`LogFiles`, which replaced `NewestLog`) with
  NLog's own share mode, and a folder that is not a full path is never used.
- The layout's exception part is `${exception:format=ToString:flattenException=false}`, not
  FlatCheck's `format=ToString`, so an `AggregateException` is written whole (round 1).
- The file's name is the constant `MindfulnessReminder.log`, not FlatCheck's executable-name
  rule: this application has one executable, and the probe and the tests name the same file.
- Tests beyond the plan's list, each from a review: an aggregate exception, a read-only plain
  file beside rolled ones, a read-only rolled file between them, a second copy while the first
  holds the file, a reader sharing writes, a file another program writes, relative folders.
- `CLAUDE.md`'s refresh steps now copy `artifacts/<version>/` out before starting it, from the
  owner's word that the copy will no longer run from `artifacts/`. The `/wrap-up` skill's own
  sentence about the refresh still says to start it in `artifacts/<version>/`; it is a process
  file and was left for the owner (below the merge proposal).
- Not done here, as planned: a tray start of the branch's build, which would repair the
  auto-start entry to it (R-006). The owner looks at the log in their own copy after the merge.
