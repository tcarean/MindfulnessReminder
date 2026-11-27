# Fix the first five findings of the second review

Saved, once approved, as `docs/plans/2026-11-27-fix-the-first-five-findings-of-the-second-review.md`.
Branch `claude/Fix-the-first-five-findings-of-the-second-review`, in the worktree
`.claude/worktrees/Fix-the-first-five-findings-of-the-second-review`.

## Context

`docs/reviews/2026-11-27-second-application-code-review.md` lists 22 findings, all `open`. On
2026-11-27 the owner asked for the first five unresolved bugs to be fixed and marked in that
file, so that later fix sessions know what is done.

The first five are CR-01 to CR-05. CR-07 is fixed with CR-05: the review makes them one fix
task, and CR-07 is the guard CR-05 leans on. Asked the same day, the owner chose:

- **CR-02:** a whole number above 0 of any length is cut to ten minutes (`BigInteger`, from the
  shared framework, no package), not the `long` the review recommended, which would leave the
  same fault at twenty digits.
- **CR-04:** the tray icon is hidden before the crash dialog, and Settings and About are closed
  with it (a Settings window already open would otherwise still save under the dialog). Q8
  stays open.
- **CR-05:** the owner locks the workstation for about ten seconds when asked, so that what
  Windows reports behind a lock is measured before anything is built on it.

ADR 0084 gives each finding a task of its own. As on 2026-11-13, the owner asked for five in
one session; the plan keeps what the rule is for: one commit per fix, each with its own test
or measurement and its own diff.

## A throwaway probe, outside the repository

Three of the five are App code, which has no unit tests (ADR 0042), so their "failing test"
is a measurement. One throwaway .NET 8 WPF program in the session's scratchpad, referencing
the worktree's Release build, with three modes; it is never committed:

- `lock`: calls the new session query once a second for 30 s and prints each answer (CR-05).
- `esc`: the review's probe again: `SettingsWindow` with a save function that only records,
  the focus in `UnlockMessageBox`, a `BreakWindow` shown over it, Esc put through
  `InputManager.ProcessInput`, then where the focus is; the same with `AboutWindow` behind
  (CR-01).
- `crash`: builds an `App` object without running `OnStartup` (no mutex, no registry, no
  coordinator), gives it a `TrayIconHost` on a fake `IAutoStartManager` and an open Settings
  and About, calls the real `ReportCrash` by reflection, and from a timer that runs under the
  dialog prints whether the icon is gone and the two windows are closed, then ends itself
  before OK, so no fail-fast is made (CR-04). If `App` cannot be hosted that way, CR-04 is
  closed by reading alone and its entry says so.

Each probe runs red against the code as it is, then green after the fix. After every run the
probe's processes are listed and closed (the memory note on measuring pitfalls).

## The fixes, in the order they are done

The gate (`scripts/verify.ps1`) runs green before every commit. The first commit saves this
plan.

### 1. CR-05 with CR-07: a copy started behind a lock waits for the unlock

Done first, while the owner is at the machine for the measurement.

- **Measure.** New file `src/MindfulnessReminder.App/WindowsSessionLock.cs`, one Windows API
  behind one question: `WTSQuerySessionInformationW(WTS_CURRENT_SERVER_HANDLE,
  WTS_CURRENT_SESSION, WTSSessionInfoEx)`, locked when `Level` is 1 and `SessionFlags` is
  `WTS_SESSIONSTATE_LOCK` (0); a failed call or `WTS_SESSIONSTATE_UNKNOWN` is not locked.
  Checked against Microsoft's pages on 2026-11-27 (flags 0, 1, 0xFFFFFFFF; reversed only on
  Windows 7 and Server 2008 R2). Probe `lock`, the owner pressing Win+L: expected `False`,
  then `True`, then `False`. **If it reads otherwise, stop and ask**; nothing else of CR-05 is
  built.
- `docs/requirements.md`: R-123 gains the sentences: a copy started while the workstation is
  locked counts nothing, runs no timer and reads no input until the unlock, which is then an
  unlock like any other; a tick raised while locked does nothing; what the App asks Windows
  and the date it was measured. R-112 gains the line `Workstation locked at the start`.
- Tests first, red, in `tests/MindfulnessReminder.Tests/ReminderCoordinatorTests.cs`
  (`FakeSessionMonitor` gains a settable `IsLocked`):
  - `R123_A_start_behind_a_lock_counts_and_reads_nothing_until_the_unlock`: `Remaining` null,
    timer stopped, input not read, no reminder after hours of ticks and a `Touch`; then an
    unlock shows the unlock reminder and the countdown runs.
  - `R123_With_the_unlock_reminder_off_the_unlock_after_a_start_behind_a_lock_shows_nothing`.
  - `R123_A_tick_behind_a_lock_reads_nothing_and_shows_nothing`: the review's probe of CR-07.
  - `R112_A_start_behind_a_lock_is_logged`.
- Core: `ISessionMonitor.IsLocked` (read once by `Start`, after the monitor is started, so an
  unlock between the two is still heard); `ReminderCoordinator.Start` suspends the schedule,
  skips the idle reset and writes the line when it is true; `HandleTick` returns at once while
  `_schedule.IsSuspended`; `DecisionLog` gets the line. If an existing test expects a tick
  behind a lock to do something, that is a finding for the owner, not a test to edit.
- App: `SystemEventsSessionMonitor.IsLocked` asks `WindowsSessionLock`.
- ADR 0094 (the question put to Windows at the start; rejected: `OpenInputDesktop`, which UAC's
  secure desktop also fails; leaving the code and rewording the rows). `docs/design/`:
  `periodic-reminder.md`, `idle-reminder.md`, `code-map.md`. CHANGELOG: Fixed.

### 2. CR-01: Esc on the reminder is handled

- Probe `esc`, red: the focus ends on `CancelButton`.
- `src/MindfulnessReminder.App/BreakWindow.xaml.cs`, `OnKeyDown`: `e.Handled = true` before
  `Close()`, with the reason in a comment.
- Probe `esc`, green: the focus is back in `UnlockMessageBox`; About behind stays open.
- `--preview` from the worktree build: Esc still closes, Enter and Space still do not (R-071).
- R-071 gains the clause that the Esc goes no further than the reminder. `docs/design/windows.md`.
  CHANGELOG: Fixed.

### 3. CR-02: a number of any length is cut to ten minutes

- R-082: "however many digits it has", with the example `--detect 99999999999`.
- Rows added to the R082 theory in `tests/MindfulnessReminder.Tests/CommandLineSwitchesTests.cs`,
  red first: `600` for `99999999999`, for `--detect=2147483648` and for a 30-digit number;
  `0` for `-99999999999`.
- `src/MindfulnessReminder.Core/CommandLineSwitches.cs`, `Seconds`: `BigInteger.TryParse` with
  the same styles and culture.
- ADR 0095 records the owner's two choices of this task (CR-02 and CR-04) and that Q8 was left
  open. The design note that describes the parse, if one does. CHANGELOG: Fixed.

### 4. CR-03: `--detect <seconds>` is timed by a clock nobody sets

- R-081: the run's length and the times of its lines come from a monotonic clock.
- `src/MindfulnessReminder.App/App.xaml.cs`, `ShowDetection`: `Stopwatch` in place of the two
  `DateTimeOffset.UtcNow`.
- No red measurement: showing the fault means setting the system clock back, which needs an
  elevated prompt and moves the clock under the owner's tray copy. After the fix, `--detect 3`
  from the worktree build: the dialog's text is read and the dialog closed. The clock set back
  during `--detect 20` is listed for the owner.
- `docs/design/pausing.md`. CHANGELOG: Fixed.

### 5. CR-04: nothing of the application is in reach under the crash dialog

- R-076: the order becomes log, icon hidden and Settings and About closed, dialog, fail-fast.
- Probe `crash`, red: icon still there, both windows open under the dialog.
- `App.xaml.cs`, `ReportCrash`: the `_tray?.Dispose()` block moves above `MessageBox.Show`,
  and the two windows are closed there, each in its own guard so that a failure reaches the
  dialog and the fail-fast all the same. Comments corrected.
- Probe `crash`, green.
- ADR 0072 gets what ADR 0024 allows (a dated note pointing to ADR 0095) if it states the old
  order. `docs/design/code-map.md`. CHANGELOG: Fixed.

### 6. The review file

`docs/reviews/2026-11-27-second-application-code-review.md`, in the last commit, once the fix
commits have their hashes:

- the Summary table and each entry: `fixed in <commit>` for CR-01 to CR-05 and CR-07, with
  what was done, what was measured and what is left for the owner to look at;
- the opening paragraph says where the fixes are recorded, as the first review's does;
- Q8: left open on 2026-11-27, with ADR 0095;
- "Suggested order": lines 1 to 4 say they are done; CR-06 is the next open one.

## Not in this task

- CR-06, CR-08 to CR-22, Q1 to Q12, U1 to U7.
- The version: five fixes seem to warrant 1.6.1; the owner decides (ADR 0029).

## Verification

- Core (CR-02, CR-05, CR-07): each new test red against the code as it is, output pasted at
  wrap-up, then green.
- App (CR-01, CR-04, CR-05's adapter): the probe's lines before and after, pasted at wrap-up.
- `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify.ps1` green before each
  commit; `scripts/check-design.ps1 -Since main` for the notes touched.
- For the owner, in their own copy after the merge (`scripts/release.ps1 -Build`, ADR 0078):
  - CR-05: the log after the next start behind a lock (a restart for an update) has
    `Workstation locked at the start` and no reminder line before `Workstation unlocked`;
  - CR-03: `--detect 20` with the clock set back during the run;
  - CR-04: nothing to provoke at will; the next real crash dialog has no tray icon beside it.
- `/wrap-up`, then the merge is proposed, not run.

## What happened (2026-11-27)

- Done in the order planned, one commit per fix: CR-05 with CR-07 in `2c6aab0`, CR-01 in
  `63e8678`, CR-02 in `ce039f1`, CR-03 in `679255d`, CR-04 in `3c70ee6`. The review file was
  marked in the commit after them.
- Two decision records where the plan had one for the owner's choices: ADR 0095 for CR-02 and
  ADR 0096 for CR-04, each in the commit of its fix. ADR 0096 supersedes part of ADR 0072, and
  both sides of a supersession have to be committed with the code that makes it true.
- CR-05: the owner locked the workstation at 08:54:14, by the tray copy's log. The sampler's
  first reading, which it takes as it starts, is of 08:54:18, so that reading was taken behind
  the lock, which is the case the fix is for: 26 readings locked, 16 unlocked, and three
  unlocked readings from 08:36.
- **The probe ran the application's real start-up, which the plan said it would not.** Its
  `crash` mode, and a control added beside it, constructed `App`. WPF's `Application`
  constructor queues the Startup callback, whether or not `Run` is called, so `App.OnStartup`
  ran in eight runs. Each stopped at the single-instance check, because the owner's tray copy
  was running and held the mutex, and called `Shutdown`, which closed the probe's windows.
  Without the tray copy it would have gone on as a tray start: the log, the restart
  registration, and the auto-start entry repaired to the probe's own path (R-006). Checked
  afterwards: the Run entry still names `artifacts\1.6.0\MindfulnessReminder.exe`, the log has
  no line from the probe, the tray copy was not touched.
- In the first of those runs the `Shutdown` destroyed the crash dialog's owner window, the
  dialog returned at once, and the probe's process went on to `Environment.FailFast`, which the
  plan said would not be reached: one `.NET Runtime` event 1025 for `Probe.exe` in the
  Application log, at 08:37:00.
- The probe now uses a plain `Application` and an `App` object whose constructor never ran
  (`RuntimeHelpers.GetUninitializedObject`), looks for the dialog from a thread of its own and
  disables it on sight. ADR 0096 carries the warning for whoever measures `ReportCrash` again.
- The `esc` mode first put a key-down in directly, as the review's probe had. That skips the
  preview phase, and a check of R-071 made that way showed Space closing the reminder, which
  the reminder does not do. The keys were then put in as preview key-downs, and CR-01 was
  shown red again that way, with the fix taken out for one build, and green with it back.
- CR-03 has no red run, as planned.
- No test that existed had to change: none expected a tick behind a lock to do anything.
- Not done here, and listed for the owner's copy after the merge: the log after a start behind
  a lock (CR-05), `--detect 20` with the clock set back (CR-03), a key typed on the keyboard
  over Settings (CR-01). CR-04 has nothing to provoke at will.

## The review of the branch (2026-11-27)

The owner asked for a review of the branch before the merge. It reported ten things, none of
them a fault it could show. What became of each, in `240f348` unless another place is named:

- **A start behind a lock resumed on an unlock event and nothing else**, and what Windows
  reports at a sign-in had not been measured. The owner chose a safety net over a measurement
  at a sign-in: the timer runs and a tick asks again every ten seconds, and a workstation found
  unlocked resumes without a reminder (ADR 0094, rewritten on the branch; R-123, R-125, R-112).
  Every second was the first idea; the question then measured at 2 to 30 ms a call, six runs
  of 1000, so it is asked as often as the activity monitor is read.
- **An Esc held past the repeat delay still cancels Settings.** Not new with the branch; the
  owner had it entered in the review file as U8.
- **No test pinned when and how often the lock state is read.** The fake monitor now counts the
  questions and notes one asked before its `Start`;
  `R123_Start_asks_whether_the_workstation_is_locked_once_and_after_the_monitor_is_started`
  failed with a second read put in before `_monitor.Start()` (`Expected: 1`, `Actual: 2`).
  That fault shows the "once" half only; the "after the monitor is started" half was shown in
  the second review, below.
- **A lock that lands while the copy starts was logged twice.** A lock heard while a start
  behind a lock still waits writes no line and ends the asking.
- **The adapter threw where its contract says "not locked"** when the function cannot be
  called. It catches the two exceptions of a missing library or entry point.
- **The crash dialog lost its owner window.** Measured with the probe, Settings being the
  foreground window when the error came: the dialog had no owner, was the foreground window and
  had no visible window above it. Nothing changed; ADR 0096 has the measurement.
- **R-081 said the stopwatch was "checked by a run"** that never set the clock. The row now
  says what was run and what was not.
- **"Taken by a process started behind the lock" cited nothing.** The two times, 08:54:14 in
  the tray copy's log and 08:54:18 for the first reading, are beside the claim in R-123,
  ADR 0094, the review file and above.
- **CR-03 was fixed with no failing test first.** Kept as the exception the plan had approved;
  the review entry now names it as one.
- **The design index and `CLAUDE.md` did not point to the new lock code.** Both do, and
  `CLAUDE.md` has the rule.

One test written on this branch changed with the safety net:
`R123_A_start_behind_a_lock_counts_and_reads_nothing_until_the_unlock` expected the timer
stopped after a start behind a lock and now expects it running, because R-123 changed first.
No test that was on `main` changed.

## The second review of the branch (2026-11-27)

The owner then asked for one more review, by a subagent, of the fixes of the first alone
(`240f348` and `857788d`). It was given the code, the rows and the rules, not the author's
conclusions, and was allowed to read and to run the tests. It reported eight things, each
followed in the code before anything was changed. All are in `8955dcd`:

- **A question that cannot be answered ended the wait.** The safety net asked a yes or no, and
  the adapter said "no" for a failed call and for a state Windows does not know as well as for
  "unlocked". One such answer in the hundreds of a long lock would have resumed behind the
  lock. `ISessionMonitor.LockState` now has three answers, and only `Unlocked` ends the wait;
  at a start `Unknown` is not a lock. Red before the change:
  `R123_After_a_start_behind_a_lock_an_answer_that_cannot_tell_is_not_an_unlock` (`Expected:
  null`, `Actual: 00:30:00`). ADR 0094, still on the branch, was rewritten for it.
- **A test that did not prove its name.**
  `R123_An_unlock_heard_after_the_workstation_was_found_unlocked_is_an_unlock_like_any_other`
  passed without the safety net. It now expects the four log lines.
- **"Seven more tests, six of them red"** in the review file: five of the seven, and the one
  changed test. Corrected there.
- **The comment of `ISessionMonitor.IsLocked` still said "asks once".** Rewritten with the
  member.
- **Four sentences the safety net had made false**: two in `periodic-reminder.md` (the times
  the coordinator keeps, now four; what every tick reads), R-021 and R-027, and the comment of
  `CountdownChanged`. The first of them is also an item of CR-21, which is noted there.
- **Nothing pinned the question after the clock is set back.** A test does, and it fails with
  the stamp compared by subtraction (`Expected: 2`, `Actual: 1`).
- **Two statements that said more than was measured.** "A process started behind the lock"
  now says what the files show, that the first reading was taken behind it. And a comment in
  the code said that what Windows reports for a start behind a lock was not measured, where
  the owner's log has four such starts with the unlock heard; it now says "at a sign-in".
- **ADR 0096 spoke of "the active window"** where only Settings and About are closed. It now
  says so, and that an open reminder can still become the dialog's owner, which was not
  measured.

Three faults were put into `Start` and `AskAfterLockedStart` by hand, one at a time, and taken
out again: the read moved before `_monitor.Start()` (`Assert.False() Failure`: the "after"
half), a second read at the start (`Expected: 1`, `Actual: 2`: the "once" half), and the
subtraction above. The suite is 505 tests.

While this was being done the owner locked the workstation and left, at 10:32:36 by the tray
copy's log. A run of the probe started at 10:33:06, behind that lock, read `Locked` three times
through the three-valued function. The unlocked answer was not read through it again.
