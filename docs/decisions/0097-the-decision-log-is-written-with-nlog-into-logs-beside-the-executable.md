# 0097. The decision log is written with NLog, into Logs beside the executable

Date: 2026-11-27
Status: accepted 2026-11-27
Supersedes: 0041 in part (no package in Core or the App); 0073 in part (the file, its folder, its line and its writer)

## Context

Since ADR 0073 the decision log was `log.txt` in `%LOCALAPPDATA%\MindfulnessReminder\`, rotated
once to `log.1.txt` past 256 KB, each line `yyyy-MM-dd HH:mm:ss  text`, written by
`FileDecisionLog` with `File.AppendAllText`. On 2026-11-27 the owner asked for the logs to go
into a subfolder named `Logs`, written with NLog as FlatCheck's are (FlatCheck's ADR 0070: NLog
configured in code, a `log` folder beside the executable with a fallback under
`%LOCALAPPDATA%`, files of 1 MiB rolled forward, five kept, a line with the level, the process
and thread ids and the logger). The rule "Zero external dependencies" (ADR 0041) kept every
package out of Core and the App; the owner's request is the asking the rule "Packages" needs.

The plan put four choices to the owner, each with a recommendation, and the owner answered the
same day. Beside the executable, as FlatCheck, against the recommended `%LOCALAPPDATA%`: the
owner was told that `scripts/release.ps1 -Build` empties `artifacts/<version>/`, a `Logs` folder
in it included, and answered that the copy will no longer run from there and that the release
scripts are not to change. FlatCheck's line with the offset from UTC on every line, which also
answers Q12 of the second review (the hour repeated in autumn). NLog alone, without
`NLog.Targets.AtomicFile`. The crash at `FATAL` with its stack.

## Decision

- **The package.** Core references NLog 6.2.2 (BSD-3-Clause, purely managed), the one package of
  Core and the App. Its notice ships as `THIRD-PARTY-NOTICES.md` next to the executable (R-094).
  No `NLog.Targets.AtomicFile`: one file never has two writers. `--preview` and `--detect` write
  nothing, the mutex of R-002 allows one tray copy per Windows session, and a copy in a second
  session started from the same folder finds the file held open (NLog opens it with
  `FileShare.Read | FileShare.Delete`, measured by the review of the branch), fails the probe and
  writes into its own `%LOCALAPPDATA%`. Only two copies that both passed the probe before either
  wrote its first line would meet in one file, and the share mode would then refuse the second
  its lines (reasoned, not measured).
- **Where.** `MindfulnessReminder.log` in `Logs` beside the executable, or in
  `%LOCALAPPDATA%\MindfulnessReminder\Logs\` when a probe finds that folder cannot be written
  (FlatCheck's probe: the folder, a file deleted on close, and every file of the log opened for
  appending, since which of them NLog opens at a start depends on their sizes and on its
  version). Nothing is written when neither can be named; never into
  the working or the temporary folder.
- **The files.** NLog's own rolling, as FlatCheck measured it: past 1 MiB the log goes on in
  `MindfulnessReminder_01.log`, `_02`, and so on, five files kept, `MaxArchiveFiles` counting the
  one being written. Kept open, flushed on every line, UTF-8 without a byte order mark, U+FFFD
  for what has no UTF-8 form (ADR 0088).
- **The line.** `<yyyy-MM-dd HH:mm:ss.ffff zzz> <LEVEL> [<pid>:<thread>] <logger> <text>`, and
  for the crash the exception's `ToString()` on the lines below. The stamp is rendered in Core
  from `DateTimeOffset.Now` (`DecisionLog.Stamp`) and handed to NLog as a property of the event,
  so its offset is the one in force at that instant. The text is folded to one line in Core
  (`DecisionLog.Fold`) and logged with no parameters, so NLog never reads it as a template.
- **The seam.** `IDecisionLog` stays, with `Fatal(text, exception)` beside `Write(text)`; every
  text of R-111 to R-113 is unchanged. `LogSetup.Open` returns a `DecisionLogFile`, which owns a
  `LogFactory` of its own, configured in code before any logger exists (no `NLog.config` is
  read), and gives one `IDecisionLog` per logger: `Process`, `Coordinator`, `Settings`,
  `AutoStart`. Every line is `INFO` but the crash's `FATAL`.
- **As FlatCheck, beyond the file.** The start line names the log folder and says when it is the
  fallback (R-111); a clean exit writes `Exited after <N> min` (R-115); an exception that ends
  the process from another thread is logged at `FATAL` too (R-114).

## Alternatives rejected

- **`%LOCALAPPDATA%\MindfulnessReminder\Logs`, the recommendation.** It survives every build and
  every version; the owner chose the folder beside the executable, as FlatCheck has it, and will
  run the copy from outside `artifacts/`.
- **`release.ps1` keeping `Logs/` when it empties the folder.** The owner said the release
  scripts do not change. As they are, a build can never put a log into the zip: the script stops
  while a program runs from the folder and empties it before publishing.
- **`NLog.Targets.AtomicFile`, as FlatCheck.** It guards two processes writing one file at once,
  which FlatCheck's two windows do; here a second copy, in another session, is turned away by the
  probe and writes a file of its own.
- **NLog's `${longdate}` with `zzz`.** NLog's time source caches `DateTime.Now`; whether the
  offset of a cached local time is right in the repeated autumn hour depends on a flag the
  runtime keeps inside `DateTime`. A `DateTimeOffset` carries its offset, and `Stamp` is a pure
  function the tests pin.
- **Loggers in every class, as FlatCheck's core has them.** The coordinator's, the store's and
  the registrar's tests read their lines from a fake `IDecisionLog`; NLog in those classes would
  need a capture target in the tests for the same assertions.
- **A level per line (`WARN` for a refusal).** Not asked for; every decision is `INFO`, the crash
  `FATAL`.
- **An environment variable for the level, as `FLATCHECK_LOG`.** The log is always on (ADR 0073)
  and has one level of event.

## Consequences

- A read-only file of the log, or one another program holds open for writing, sends every start to
  the fallback, whichever file NLog would have opened, until it is made writable, closed or
  deleted; the start line says so (R-111). The probe asks every file rather than repeat NLog's
  choice, which two reviews of the branch found stated wrongly in these texts.
- The log is where the executable is. A copy run from `artifacts/<version>/` loses its log at the
  next `release.ps1 -Build` of that version, and each version has its own; the README says so.
  The old `log.txt` and `log.1.txt` stay where they were, untouched.
- A complaint can be followed across copies: the process id separates a copy from the one
  Windows restarted, the offset orders the lines of a clock change, and the crash's stack is in
  the file, not only in the Windows Application log.
- Core and the App have one package; the test project gets it through Core. `Directory.Packages.props`
  says why, the lock files of Core, the App and the tests list it, and `THIRD-PARTY-NOTICES.md`
  carries its licence (R-094, checked by a test for every package Core or the App references).
- Guards: the `R110_` tests of `LogSetupTests` run the real configuration on folders of their own
  (the line, the rolling with a small limit and the constants pinned apart, the fallbacks, a
  folder that cannot be written, the encoding, a text with braces, the `FATAL` line);
  `DecisionLogTests` pins `Fold`, `Stamp`, `Started` and `Exited`. What only a tray start shows is
  the folder App names and the wiring (ADR 0042).
