# The decision log, with NLog

> Written on 2026-11-27 with the move to NLog (ADR 0097; the log itself is ADR 0073's). **Covers:**
> `src/MindfulnessReminder.Core/LogSetup.cs`,
> `src/MindfulnessReminder.Core/DecisionLogFile.cs`,
> `src/MindfulnessReminder.Core/NLogDecisionLog.cs`,
> `src/MindfulnessReminder.Core/IDecisionLog.cs`,
> `src/MindfulnessReminder.App/App.xaml.cs`,
> `tests/MindfulnessReminder.Tests/LogSetupTests.cs`,
> `tests/MindfulnessReminder.Tests/FakeDecisionLog.cs`,
> `THIRD-PARTY-NOTICES.md`. A change to the code this describes means this note is updated in
> the same task, or deleted with the decision it explains. The texts of the lines are
> `DecisionLog`'s and the rows of R-111 to R-115 give them; this note is the file.

## How the parts fit

`App.OnStartup`, once the mutex is claimed and the restart registered, calls
`LogSetup.Open(AppContext.BaseDirectory, <%LOCALAPPDATA%>)`, and `OnExit` disposes what it
returns after writing the exit line and before releasing the mutex: a copy started the moment
the mutex is free opens the same file. `--preview`, `--detect` and a second copy return before
`Open`, so they create no folder.

1. `ResolveFolder` takes `Logs` beside the executable when `CanWrite` passes there: it creates
   the folder, a probe file `MindfulnessReminder.probe-<pid>-<guid>.tmp` opened with
   `DeleteOnClose`, and opens for appending every file of the log (`LogFiles`: the plain
   `MindfulnessReminder.log`, then each `MindfulnessReminder_<NN>.log` by number), with the share
   mode NLog's target opens a file with (`FileShare.Read | FileShare.Delete`), so a reader that
   shares writes passes and a second writer does not. Which file NLog opens at a start depends on
   the sizes and on its version, and this note does not restate the rule: the reviews of the
   branch found a probe of the newest file alone, then one of the plain and the newest file, each
   passing a read-only file NLog then opened, and two attempts at the rule in these texts wrong
   in their details. The probe opens them all. A read-only file NLog would not have opened costs
   a fallback, never a line, and a read-only old file sends every start to the fallback until it
   is made writable or deleted (NLog cannot delete it either); the start line then says the log
   beside the executable cannot be written, which R-110's probe defines it to mean.
   Without the append probe a read-only or locked file would pass and
   NLog would drop every line in silence; FlatCheck's review found that. Otherwise it
   takes `%LOCALAPPDATA%\MindfulnessReminder\Logs` after the same probe, and returns it even when
   that probe fails too (NLog then drops the lines). A folder that is not a full path is never
   used, so an empty `%LOCALAPPDATA%` leaves the log with nowhere to write, not in the working
   folder.
2. `Open` builds a `LogFactory` of its own and sets its configuration before any logger exists,
   so NLog never goes looking for an `NLog.config` beside the executable; FlatCheck measured that
   a stray one with an unknown target ends the process at the first logger when it is loaded.
   `ThrowExceptions` and `ThrowConfigExceptions` are off: NLog swallows its own failures, and a
   configuration it refused would leave a log that writes nothing.
3. `DecisionLogFile.For(name)` gives an `NLogDecisionLog` per logger. App takes four: `Process`
   for its own lines, `Settings` for the store and for `SettingsCommit`, `Coordinator` and
   `AutoStart`. After `Dispose` a log handed out before writes nothing, and `For` hands out the
   null log: the factory is never touched once it is closed.
4. `NLogDecisionLog` folds the text (`DecisionLog.Fold`), stamps it (`DecisionLog.Stamp` of
   `DateTimeOffset.Now`, carried as the event property `stamp`) and logs a `LogEventInfo` with
   the text as its message and no parameters, so NLog never reads it as a template: a `{0}` or a
   `{name}` in a message is written as it is (`R110_A_text_with_braces_is_written_as_given`).
   Every exception is swallowed there too.

## The file

One `FileTarget`, the plain one. A file never has two writers: the mutex allows one tray copy
per Windows session (`Local\`), and a copy in a second session started from the same folder
finds the file held, since the target opens it with `FileShare.Read | FileShare.Delete`; its
append probe fails and it writes into its own `%LOCALAPPDATA%` (measured by the review of the
branch on 2026-11-27: the holder stayed beside the executable, the second copy fell back, no line
lost or mixed). Two copies would meet in one file only if both passed the probe before either
wrote its first line, and the share mode would then refuse the second its lines (reasoned, not
measured). A reader that opens the file for reading and shares writes can read it while the copy
runs; which editors do was not looked at. Its file name is a literal
layout, so no path is ever parsed as one. Kept open, flushed on every line (a fail-fast loses
none), UTF-8 built with `new UTF8Encoding(false)`, which writes no byte order mark and puts
U+FFFD where a half surrogate pair has no form (ADR 0088). Rule: every logger from `Info` to
`Fatal`.

NLog 6.2.2 rolls forward without moving a file, as FlatCheck measured with its target: past
`FileSizeLimit` the next line goes into `MindfulnessReminder_01.log`, then `_02`, and the oldest
is deleted when there are more than `FilesKept`, which `MaxArchiveFiles` takes as it is, counting
the file being written. Measured on 2026-11-27 with this configuration and the real constants, by
a throwaway program on `LogSetup.Open`: 2067 lines of 4 KB (8 MiB) left `MindfulnessReminder_03.log`
to `_07.log`, each but the last 1052094 to 1052317 bytes, one line past the limit; a second
`Open` and one line went on in `_07.log`. A line cost 0.118 ms at 4 KB and 0.029 ms at the length
of `Periodic reminder shown: Ground yourself`. The tests run the rolling with a limit of 4 KB
(`Open`'s internal overload) and pin the constants apart.

## The line

`LineLayout`: `${event-properties:item=stamp}`, the level in capitals padded to five
(`INFO `, `FATAL`), `[${processid}:${threadid}]`, `${logger}`, `${message}`, and with an
exception `${newline}${exception:format=ToString:flattenException=false}`: NLog's default
flattens an `AggregateException`, writing its one inner exception in its place, or a copy with no
stack, and the wrapper's type and frames would be lost (the review of the branch; pinned by
`R114_An_aggregate_exception_is_written_whole_with_its_own_stack`). The first line the measuring program wrote:
`2026-11-27 21:25:53.1934 +02:00 INFO  [47932:1] Coordinator Periodic reminder shown: Ground yourself`.

The stamp is rendered in Core and not by NLog's `${longdate}` or `${date:format=...zzz}`: NLog's
time source hands out a cached `DateTime.Now`, and the offset of a local `DateTime` in the hour
repeated in autumn depends on a flag the runtime keeps inside it, which the cache may or may not
carry over (not measured: the choice made the question moot). A `DateTimeOffset` carries the
offset of its instant, and `Stamp` is a pure function the tests pin at both offsets of
2026-10-25 03:30.

## Reading a log

A copy begins at its `Process Started ...` line, which names the folder, and ends at
`Process Exited after <N> min`, or at a `FATAL` line with the stack under it. Two copies never
write one file at once (above), but a copy Windows restarted follows the one that crashed: the
process id tells them apart. The old `log.txt` and `log.1.txt` of ADR 0073 stay in `%LOCALAPPDATA%\MindfulnessReminder\`,
untouched; a copy run from `artifacts/<version>/` loses its `Logs` at the next
`release.ps1 -Build` of that version, which empties the folder (ADR 0078).

## In the tests

`LogSetupTests` opens the real configuration on folders of its own under the temp directory and
reads the files after `Dispose`, as a process ends: the folder beside and the fallback, the
probes, the layout and the loggers, the stamp against the clock, the braces, the folding, the
encoding, the rolling, a later start, the `FATAL` line, and the cases that must write nothing.
The coordinator's, the store's and the registrar's tests never touch NLog: they read their lines
from `FakeDecisionLog`. NLog reaches the test project through Core alone.
