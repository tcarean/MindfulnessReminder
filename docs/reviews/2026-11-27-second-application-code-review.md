# Second review of the application code, 2026-11-27

The second review of the whole application: `src/MindfulnessReminder.Core/`,
`src/MindfulnessReminder.App/` and the tests of Core in `tests/MindfulnessReminder.Tests/`, as
they stood at commit `a15a1bd` (version 1.6.0). The first review read `17cc429` (1.5.1) and is
`2026-11-13-application-code-review.md`; since then the idle reminder was added and the first
review's findings were fixed. The process (`scripts/`, the hooks, `.claude/`,
`tests/MindfulnessReminder.ProcessTests/`, CI) was left out again, at the owner's word. How
findings are kept and closed is ADR 0084; the plan of this review is
`docs/plans/2026-11-27-review-the-application-code-a-second-time.md`.

The review itself fixed nothing; what was fixed since is in each entry's status and in the
Summary table. Each entry is meant to be enough for a session that has not read the rest: it
starts with the failing test (the rule "Test before fix"), and sets the entry's status to
`fixed` with its commit.

Line numbers are those of `a15a1bd`; each entry also names the member, since the lines move as
fixes land. IDs are numbered within this file (ADR 0084): `CR-05` here is not the `CR-05` of the
first review.

## Severity

| | Meaning |
| --- | --- |
| S1 | Wrong in ordinary use: a reminder not shown or shown during a call, a crash, settings lost |
| S2 | Wrong in a plausible case (sleep and resume, a clock change, a second monitor, a remote session), or a leak that grows over days |
| S3 | A rare case, a cosmetic fault, a misleading text |
| S4 | No wrong behaviour shown: a test that does not prove its requirement, a rule no test reaches, a text that is no longer true |

## Summary

| ID | Severity | Finding | Status |
| --- | --- | --- | --- |
| CR-01 | S3 | Esc on the reminder leaves the keyboard focus on `Cancel` in the Settings window behind it | fixed in `63e8678` |
| CR-02 | S3 | `--detect` with a number too large for an `int` takes one reading, not ten minutes | fixed in `ce039f1` |
| CR-03 | S3 | `--detect <seconds>` measures its run on the wall clock | fixed in `679255d` |
| CR-04 | S3 | The tray menu works under the crash dialog: Exit is followed by a restart, Save stores and does not apply | fixed in `3c70ee6` |
| CR-05 | S3 | A copy started in a locked session counts down, reads the input and shows reminders behind the lock | fixed in `2c6aab0`, `240f348` and `8955dcd` |
| CR-06 | S3 | When a tick sees the key that locks, the reminder that was open is gone after the unlock | open |
| CR-07 | S4 | A tick between a lock and an unlock reads the input and can show the idle reminder | fixed in `2c6aab0` |
| CR-08 | S4 | `Suppression` cleared at an unlock and at a return from idle is pinned by no test | open |
| CR-09 | S4 | Two tests of R-123 do not show what they name | open |
| CR-10 | S4 | R-013's "closes none" is not asserted | open |
| CR-11 | S4 | The hold the log tracks is cleared at a save and when the reminder appears, and no test shows either | open |
| CR-12 | S4 | `R010_Dispose_is_idempotent` cannot fail | open |
| CR-13 | S4 | R-113: the switches of the summary, and the clamp and the cut of the idle values, are not pinned | open |
| CR-14 | S4 | The idle minutes' check is never compared with the clamp, and the full-screen pause is never read back as off | open |
| CR-15 | S4 | R-081: the tests of `DetectionLog` show neither a reading that changes under one verdict, nor `camera ON`, nor a whole line | open |
| CR-16 | S4 | R-070: the top offset of the work area is not pinned | open |
| CR-17 | S4 | R-004: an empty approval value is not pinned | open |
| CR-18 | S4 | Texts and values that rows quote are asserted loosely or not at all (R-060, R-091, R-092, R-093) | open |
| CR-19 | S4 | Rules of `implemented` rows sit in App, where no test reaches them (R-005, R-043, R-030) | open |
| CR-20 | S4 | Three requirement rows the idle reminder left behind: R-026 against R-125, R-011, R-032 | open |
| CR-21 | S4 | Design notes and two decision records that are no longer true | open |
| CR-22 | S4 | Comments that are no longer true | open |

A status of `fixed in` names the commit of the fix, on `main` once its branch is merged; the
entry below says what was done, what was measured and what is left for the owner to look at.
An entry not marked is open, and a fix session takes the first open one in "Suggested order".

**Sixteen entries are open: CR-06 and CR-08 to CR-22.** On 2026-11-27 the owner asked for the
first five to be fixed in one session; CR-01 to CR-05 were, and CR-07 with CR-05, as its entry
asks (`docs/plans/2026-11-27-fix-the-first-five-findings-of-the-second-review.md`). The owner
made the choices CR-02 and CR-04 left open (ADR 0095, ADR 0096) and left Q8 open. A review of
that branch the same day found ten things, none of them a fault it could show, and a second
review, of the fixes of the first alone, found eight more, one of them a hole in those fixes.
What became of each is in the plan, under "The review of the branch" and "The second review of
the branch", and what changed code is in CR-05's status (`240f348`, `8955dcd`). The first also
left one more unverified claim, U8. The next open entry is
CR-06, which waits for the owner's choice.

**No S1 and no S2 was found.** For a workstation that is unlocked when the copy starts, the five
reviewers and the probes found the three reminders appearing, being held back and replacing one
another as `docs/requirements.md` says; the rows of the idle reminder (R-120 to R-125) match the
code clause by clause. Six S3 and sixteen S4 follow, twelve questions for the owner and seven
claims nobody could confirm.

## How the findings were confirmed

Five reviewers, each with a clean context, read one zone each in full: Core's coordinator,
schedule and idle detector (A); the rest of Core (B); App's composition and adapters (C); App's
windows and theme (D); and, new in this review, every row of `docs/requirements.md` followed to
its code and its tests (E). Their reports were claims: 40 in all, 35 distinct. Each claim was
then followed in the code by the session that wrote this file, and where possible shown by
something that runs:

- **A copy to break.** The probes and the faults were put into a copy of the worktree outside
  the repository, so that the reviewers went on reading untouched files and nothing under
  `src/` or `tests/` of the worktree was ever changed. The Core tests in the copy, before
  anything: `Passed! - Failed: 0, Passed: 487`.
- **Probes.** Seven throwaway tests, each asserting the correct behaviour. Five failed as
  predicted (CR-02, CR-06, CR-07, CR-20 and Q1); the two controls passed.
- **Faults put in by hand.** Twenty, in three runs. Thirteen together (CR-13 to CR-18):
  `Failed: 1, Passed: 488`, the one failure being the probe of CR-02 that ran with them. Six
  together (CR-08, CR-09 b, CR-10, CR-15, CR-18): `Total tests: 487, Passed: 487`. One alone
  (CR-09 a), with the tests of R-123: two neighbours red, the test in question green. Each
  entry names its fault.
- **The mutation run.** `scripts/mutate.ps1` (Stryker.NET 4.16.0), one file at a time, on the
  five Core files that are new or most changed since the first review. Its figures and what
  became of each survivor are under "The mutation run".
- **A WPF probe.** A throwaway program, .NET 8, that references the copy's build of the
  application, opens `SettingsWindow` with a save function that only records the call, and
  shows a `BreakWindow` over it (CR-01).
- **The running copy's log.** The decision log of the owner's tray copy (758 lines, 2026-10-26
  to 2026-11-27) was read, never written (CR-05).
- **Documentation.** Microsoft's page for `GetTickCount64` (Q1).

No tray start was made from the worktree: it would repair the auto-start entry to that build
(R-006). The workstation was locked while the review ran (the log's last line is `2026-11-27
01:20:09  Workstation locked`), so nothing could be looked at on screen. A finding that needs
either says "to be observed in the owner's copy".

## S3

### CR-01. Esc on the reminder leaves the keyboard focus on `Cancel` in the Settings window behind it

- Where: `src/MindfulnessReminder.App/BreakWindow.xaml.cs:161-169`, `OnKeyDown`: `Close()` on
  Esc, the key not marked handled; `BreakWindow.xaml:139` (`IsCancel="True"` on `CloseButton`);
  `SettingsWindow.xaml:345-351` (`CancelButton`, `IsCancel="True"`).
- What happens: Settings is open and the user is typing in one of its boxes. A reminder falls
  due, appears and takes the focus. The user presses Esc. The reminder closes, Settings is
  active again, and the keyboard focus is on its `Cancel` button, not in the box it was in. The
  next Space or Enter, meant for the text or for `Save`, presses `Cancel`: the window closes and
  the edits are gone, with no word. The reminder has two routes for Esc, `OnKeyDown` and the
  `IsCancel` button. The first closes the window and leaves the key unhandled, so WPF goes on
  to look for a cancel button and finds the one of the window that is active by then.
- Contradicts: R-073 (a reminder that falls due while Settings is open "appears with a working
  `Close` button"; nothing says that closing it touches Settings). R-071 says what Esc does to
  the reminder only.
- Confirmed by: the WPF probe, twice, with a control. Its lines: `1. Settings open: active=True,
  focus=TextBox 'UnlockMessageBox' in SettingsWindow`; `2. Reminder shown: reminder active=True,
  Settings active=False, focus=Button 'CloseButton' in BreakWindow`; `4. After Esc: Settings
  closed=False, Settings active=True, focus=Button 'CancelButton' in SettingsWindow`. The
  control closed the reminder with `Close()` and no key: `focus=TextBox 'UnlockMessageBox' in
  SettingsWindow`. The Esc was put through `InputManager.ProcessInput` as a key-down, not
  typed, and the Space or Enter that would follow was not sent. Not run: About behind a
  reminder, whose `CloseButton` is `IsCancel` too.
- Direction: one route for Esc. Either mark the key handled in `OnKeyDown` before `Close()`, or
  drop `OnKeyDown` and leave Esc to the `IsCancel` button, which closes through `OnCloseClick`.
  The window is App (ADR 0042): the check is the probe again, expecting the focus back in the
  box, and the same with About behind.
- Status: fixed in `63e8678` (2026-11-27). `OnKeyDown` marks the Esc handled before `Close()`;
  R-071 says that the key goes no further. The probe again, written anew, the Esc put through
  the input manager as a preview key-down so that the whole route of a key is run. Before:
  `focus=Button 'CancelButton' in SettingsWindow`. After: `focus=TextBox 'UnlockMessageBox' in
  SettingsWindow`. With About behind, which the review had not run: before, `focus=Button
  'CloseButton' in AboutWindow`; after, `focus=AboutWindow '' in AboutWindow`, as it was before
  the reminder appeared. The same probe has Space and Enter leave the reminder open and Esc
  close it. A key-down put in directly, as the review's probe did, skips the preview phase in
  which the reminder swallows Space and Enter: it is enough for Esc and misleading for the other
  two. Not done: a key typed on the keyboard, in the owner's copy.

### CR-02. `--detect` with a number too large for an `int` takes one reading, not ten minutes

- Where: `src/MindfulnessReminder.Core/CommandLineSwitches.cs:202-212`, `Seconds`:
  `int.TryParse` fails above 2,147,483,647 and the method returns zero.
- What happens: `MindfulnessReminder.exe --detect 99999999999` shows the single-reading dialog
  at once. `--detect 2147483647` watches for ten minutes.
- Contradicts: R-082 ("a duration above ten minutes is cut to ten"; the single reading is for
  "not a whole number above 0"). It is the parse of Q4 of the first review in another place:
  R-051 was reworded for stored numbers, R-082 was not, and its test's largest value is
  `--detect=99999`.
- Confirmed by: a probe. `TryGetDetectDuration(["--detect", "99999999999"], out var duration)`
  expecting ten minutes failed; its control with `2147483647` passed. Two reviewers reported
  it (zones B and E).
- Direction: the owner's choice. Either read the digits as a `long`, or treat a run of digits
  that does not fit as the cap, with the row `[InlineData(600, "--detect", "99999999999")]` in
  the R082 theory; or say in R-082, as R-051 does, that a number that does not fit is one that
  does not parse. Recommendation: the first, three lines, and the row holds as written.
- Status: fixed in `ce039f1` (2026-11-27). The owner chose that a whole number above 0 of any
  length is cut to ten minutes, read with `BigInteger` (ADR 0095): a `long` would have left the
  same fault at twenty digits. R-082 says it, and how it differs from R-051. Four rows joined
  the R082 theory. Red before the fix, each with `Expected: 00:10:00`, `Actual: 00:00:00`:
  `99999999999`, `--detect=2147483648` and a number of thirty digits. Green before and after:
  `-99999999999`, one reading.

### CR-03. `--detect <seconds>` measures its run on the wall clock

- Where: `src/MindfulnessReminder.App/App.xaml.cs:259, 264, 272`, `ShowDetection`: `started`
  and `elapsed` come from `DateTimeOffset.UtcNow`.
- What happens: `--detect 60`, and ten seconds in the clock is set back five minutes, by hand
  or by a time sync. `elapsed` is negative, `elapsed < duration` holds for about six minutes,
  and the dialog says `Watched for 60 seconds.` over some 360 readings, the first of them with
  negative times. A run of 600 can pass the ten-minute cap, and a clock set forward ends a run
  early under the same sentence.
- Contradicts: R-081 ("reads once a second for that long, at most ... 10 minutes").
- Confirmed by: reading the three lines. Not run.
- Direction: take the elapsed time from `Stopwatch` or `Environment.TickCount64`. To be looked
  at with `--detect 20` and the clock set back during the run.
- Status: fixed in `679255d` (2026-11-27). `ShowDetection` takes the elapsed time from a
  `Stopwatch`; R-081 says so. No red run was made: showing the fault means setting the system
  clock back, which takes an elevated prompt and moves the clock under the owner's tray copy.
  After the fix, `--detect 3` of the task's build showed its dialog 4.4 s after the start, with
  `Watched for 3 seconds.` and the line `0:01 - 0:03   mic off, camera off, Normal   ->  None`.
  Left for the owner: `--detect 20` with the clock set back during the run. This is an
  exception to the rule "Test before fix", approved with the plan: the choice of clock sits in
  `App.ShowDetection`, where no test reaches, and nothing fails if the wall clock is put back.

### CR-04. The tray menu works under the crash dialog: Exit is followed by a restart, Save stores and does not apply

- Where: `src/MindfulnessReminder.App/App.xaml.cs:438-488`, `ReportCrash`: the dialog at
  468-472, the guard against a second error at 444-447, the tray icon hidden at 476-482, after
  the dialog; the menu's three handlers at 131-133; `OnExit` at 495-504.
- What happens: an unhandled error, and the dialog `Mindfulness Reminder stopped` is up. It
  pumps messages; the comment at 440-443 says that the tray menu keeps running under it.
  (a) The user picks `Exit` in the tray menu. `Shutdown()` runs under the dialog: `OnExit`
  removes the icon and releases the mutex. On OK, `ReportCrash` goes on to
  `Environment.FailFast`, and Windows starts the copy again with `--restarted` if it had run
  for a minute: the copy the user exited is back, with the balloon `Restarted by Windows`.
  (b) The user opens Settings and saves. `SettingsCommit` writes the registry, then
  `ApplySettings` throws `ObjectDisposedException`, the coordinator having been disposed at
  458. That second error returns at the guard, so the window stays open with no line, the
  values stored and not applied.
- Contradicts: R-076 ("not through `Application.Shutdown`"); R-001 for (a); R-044 and R-046
  for (b), which know a Save that closes the window and one that says why it did not.
- Confirmed by: reading, every step that is this application's. What WPF and Windows do with
  them (a `Shutdown` asked for under a native message box runs there; a fail-fast after `OnExit`
  is still a crash to Windows) is the reviewer's account and was not run. To be observed in a
  tray start with a provoked error, which the review could not make.
- Direction: take the menu out of reach before the dialog. Either hide the tray icon first
  (R-076 lists hiding it after the dialog, so the row changes with it), or have the three
  handlers do nothing once `_crashReported` is set. Recommendation: the first; an icon whose
  application has stopped has nothing to offer.
- Status: fixed in `3c70ee6` (2026-11-27). The owner chose the first, with one addition: a
  Settings window already open when the error comes saves under the dialog whatever becomes of
  the icon, so `ReportCrash` takes the icon down and closes Settings and About, all before the
  dialog (ADR 0096, which supersedes that part of ADR 0072; R-076 has the new order). Shown by
  a throwaway program that called the real `ReportCrash` and looked from another thread the
  moment the dialog was up. Before: `tray icon visible=True, tray host disposed=False, Settings
  closed=False, About closed=False`. After: `tray icon visible=False, tray host disposed=True,
  Settings closed=True, About closed=True`. The program ended itself before OK. Still not
  observed, and now without a way in: what a `Shutdown` under the dialog and a fail-fast after
  `OnExit` do in a tray start. Q8 was left open. Whoever measures `ReportCrash` again reads the
  warning in ADR 0096 first: a program that constructs `App` runs the real `OnStartup`.

### CR-05. A copy started in a locked session counts down, reads the input and shows reminders behind the lock

- Where: `src/MindfulnessReminder.Core/ReminderCoordinator.cs:218-241`, `Start`
  (`_schedule.Restart`, `ResetIdle`, `SyncTimer`); `ISessionMonitor.cs`, whose two events say
  what changes and nothing says what the session is now;
  `src/MindfulnessReminder.App/SystemEventsSessionMonitor.cs:56-90`, which forwards transitions
  only.
- What happens: the copy starts while the session is locked, so no `Locked` event comes and
  nothing is suspended. Windows restarts for an update at 03:00, signs the user in and locks;
  the Run entry starts the copy at 03:01. At 03:31 `Periodic reminder shown`, behind the lock
  (`UserAway` holds nothing back), then `window already open, brought to front` every thirty
  minutes. At 08:00 the first key of the PIN is seen by a tick before the unlock arrives:
  `Back from idle after 299 min`, and the idle reminder takes the place of the periodic one.
  Then the unlock: within two seconds it raises that window with the text it has, later it
  replaces it. With the unlock reminder off and the idle one on, the user is met by an idle
  reminder where R-123 says an unlock shows nothing; with both off, by a periodic reminder
  opened hours earlier. With all three on and the default texts the user sees one reminder,
  and only the log is wrong.
- Contradicts: R-120 ("never behind a lock"); R-123 ("Locked time is never idle"; "With the
  unlock reminder off and the idle reminder on, an unlock shows nothing"); ADR 0048.
- Confirmed by: reading, and the premise by the owner's log. Four starts are followed by
  `Workstation unlocked` with no `Workstation locked` between them: 2026-10-28 09:45:36 (the
  unlock 8 s later), 2026-11-03 15:24:56 (3 s), 2026-11-07 08:41:25 (4 s) and 2026-11-09
  07:52:37 (116 s). So on this machine Windows does start the copy behind the lock. In none of
  the four was the lock long enough for a reminder to fall due; the long case was not observed.
  Two reviewers reported it (zones A and C).
- Direction: the coordinator has to be told at `Start`. A member of `ISessionMonitor` that
  says whether the session is locked now, and a `Start` that suspends when it is; a sentence
  for it in R-123 first. What the adapter asks Windows is to be chosen in the fix task and
  checked against the documentation (`WTSQuerySessionInformation` with `WTSSessionInfoEx` is
  the candidate). The Core half is a test on `FakeSessionMonitor` given a state; the adapter is
  looked at by starting a copy while locked. One fix task with CR-07.
- Status: fixed in `2c6aab0`, `240f348` and `8955dcd` (2026-11-27), with CR-07. The monitor is
  asked what the session is (`ISessionMonitor.LockState`; a yes or no, `IsLocked`, until
  `8955dcd`), once by `Start`, after the monitor is started; a start that finds the workstation
  locked suspends the schedule, reads no input and writes `Workstation locked at the start`
  (R-123, R-112, R-024). The adapter asks `WTSQuerySessionInformationW` for `WTSSessionInfoEx`
  (`WindowsSessionLock`, ADR 0094). Checked against Microsoft's pages, and measured with the
  owner locking the workstation, by a throwaway program that called the adapter's own function
  once a second: `SessionFlags` 1 while unlocked, 0 in each of the 26 readings of the lock, 1
  again after the unlock. The tray copy's log has that lock at 08:54:14, and the first of the 26
  readings, which the program takes as it starts, is of 08:54:18: that reading was taken behind
  the lock. Four tests,
  red before the fix; the one of this entry's scenario, a periodic reminder due behind the lock
  and then the first key of the PIN, with the unlock reminder off, gave `Collection: ["Look
  away from the screen", "You were away"]` where nothing is expected.
  `240f348` came of the review of the branch, which found that `2c6aab0` left a start behind a
  lock waiting for an unlock event and nothing else, where nobody had measured what Windows
  reports at a sign-in. The owner chose a safety net: until an unlock or a lock is heard, the
  timer runs and a tick asks again every ten seconds, the question costing 2 to 30 ms a call
  when measured; a tick that finds the workstation unlocked resumes without a reminder and
  writes `Workstation found unlocked`. Seven more tests. Five of them were red before it, and
  so was the one test of `2c6aab0` that had expected the timer stopped; the other two were
  green before it, one a pin of the order of the read and one that proved nothing until
  `8955dcd` had it look at the log. The same commit has a lock heard during such a start write
  no second line, and the adapter read "not locked" when the function cannot be called.
  `8955dcd` came of a second review, of `240f348` alone, by a reviewer with a clean context. It
  found that the yes or no asked every ten seconds had "no" for a failed call and for a state
  Windows does not know as well, so that one such answer in a long lock ended the wait behind
  it: CR-05 again. The answer is now one of three, and only `Unlocked` ends the wait; `Unknown`
  is not a lock at a start and not an unlock afterwards. Three more tests: the one of an answer
  that cannot tell was red before the change (`Expected: null`, `Actual: 00:30:00`), the other
  two pin what already held. Three faults put in by hand and taken out again show the pins: the
  read moved before the monitor's start (`Assert.False() Failure`), a second read at the start
  (`Expected: 1`, `Actual: 2`), and the stamp of the last question compared by subtraction
  after the clock was set back an hour (`Expected: 2`, `Actual: 1`). The three-valued function
  read `Locked` three times, 10:33:06 to 10:33:08, from a process started behind a lock the
  tray copy's log has at 10:32:36; `Unlocked` was not read through it again. Left for the owner: the log of
  their copy after the next start behind a lock has `Workstation locked at the start`, no
  reminder line before the unlock, and shows whether `Workstation found unlocked` ever comes
  without `Workstation unlocked` after it. Not measured: a remote session, a sign-in. Since
  2026-11-27 (ADR 0097) that log is `Logs\MindfulnessReminder.log` beside the executable the
  copy runs from, not `log.txt` under `%LOCALAPPDATA%`, which gets no new line; each line
  carries the process id, so the start and a restart behind it are told apart.

### CR-06. When a tick sees the key that locks, the reminder that was open is gone after the unlock

- Where: `src/MindfulnessReminder.Core/ReminderCoordinator.cs:444-459`, `ShowReturnReminder`,
  which closes the open reminder for the return's; `HandleLock`, 482-489, which closes an idle
  reminder shown within the debounce.
- What happens: the unlock reminder off, the idle and the periodic one on. At 10:05 the
  periodic reminder appears over an empty chair. At 10:30 Win+L, the first input in half an
  hour. If the lock arrives before any tick, nothing is touched and the periodic reminder is
  on screen at the unlock. If a tick comes first, it reads the key as a return: the periodic
  reminder is closed and the idle one queued, and the lock, within two seconds, closes that
  one. After the unlock no window is there, though nobody came back. The fix of R-123 undoes
  the false return's reminder, not what the false return had closed. With the unlock reminder
  on, both orders end with the unlock reminder.
- Contradicts: R-123 ("The input that locks the workstation is no return either").
- Confirmed by: a pair of probes on `CreateIdleCoordinator(IdleSettings with { UnlockEnabled =
  false })`: `Start`, 30 minutes, tick (the periodic reminder), 10 minutes, `Touch`, tick, 400
  ms, lock, 30 minutes, unlock, expecting `IsShowing`: failed. The same without the tick
  between `Touch` and the lock: passed.
- Direction: the owner's choice. (1) The coordinator keeps the message it closed for an idle
  reminder and shows it again when a lock closes that reminder, so both orders end alike.
  (2) Leave the code and say in R-123 that a return a tick saw before the lock has already
  replaced the open reminder. Recommendation: the second. It takes the unlock reminder off and
  a tick in the right second, and the first adds a state to the coordinator for it.
- Status: open.

## S4

At `a15a1bd` the tests named here passed, and went on passing with the fault named in each
entry put into the code. Strengthening one is a change to a test, not a test edited to pass
(the rule "No test edited to pass"): each fix first shows the strengthened test red against
the fault named, then green against the code as it is.

### CR-07. A tick between a lock and an unlock reads the input and can show the idle reminder

- Where: `src/MindfulnessReminder.Core/ReminderCoordinator.cs:516-544`, `HandleTick` and
  `RunTick`, which never look at `_schedule.IsSuspended`.
- What is wrong: only the stopped timer keeps a tick from running behind a lock. The one test
  that raises a tick there, `R024_A_lock_longer_than_the_interval_postpones_...`
  (`ReminderCoordinatorTests.cs:336-361`), uses a coordinator without an input source. No way
  to such a tick was found in the application: `HandleLock` stops the timer and
  `ApplySettings` cannot start it while suspended. CR-05 is the case where the coordinator
  does not know that it is locked.
- Contradicts: R-123 ("nothing is read behind it"), which holds only through the timer.
- Confirmed by: a probe. `CreateIdleCoordinator`, `Start`, 20 minutes, lock, 3 hours, `Touch`,
  tick, expecting no message: failed, a reminder having been shown.
- Direction: `RunTick` returns at once while the schedule is suspended; the probe is the test.
  One fix task with CR-05.
- Status: fixed in `2c6aab0` (2026-11-27), with CR-05. While the schedule is suspended
  `HandleTick` reads no input and shows nothing, and it does not look at the window, so what
  the lock left for the first tick after the unlock stays as it left it. The probe is
  `R123_A_tick_behind_a_lock_reads_nothing_and_shows_nothing`, red before the fix (`Collection:
  ["You were away"]`); it also expects that neither the input nor the activity monitor is read.
  Since `240f348` a tick after a start behind a lock asks one thing, whether the workstation is
  still locked (CR-05); after a lock that was heard it still does nothing, and the test counts
  the questions to show it.

### CR-08. `Suppression` cleared at an unlock and at a return from idle is pinned by no test

- Where: `ReminderCoordinator.cs:321` (`HandleUnlock`) and `:363` (`HandleIdleReturn`), both
  `Suppression = ReminderSuppression.None;`. Tests:
  `R035_An_unlock_forgets_that_a_reminder_was_being_held_back` (917-934) and
  `R122_A_return_ends_a_hold` (1822-1847).
- What is wrong: both tests go on to `Evaluate()` in `ShowReturnReminder`, which sets `None`
  whatever the two lines do. No test looks at `Suppression` after a return that does not read
  the monitor: its reminder switched off, within the debounce, or just closed. Without the
  lines the tooltip would name a pause that is over until the next idle reading, up to ten
  seconds.
- Contradicts: R-035; R-122 ("with the idle reminder on or off").
- Confirmed by: both lines removed, among the six faults: `Total tests: 487, Passed: 487`.
- Direction: two tests. The unlock reminder off, the microphone live, 30 minutes, tick
  (`MicrophoneInUse`), an unlock: expect `None`. The idle reminder off, `IdleMinutes = 1`,
  `RetrySeconds = 300`, the microphone live, a due tick, 70 seconds, `Touch`, tick: expect
  `None`.
- Status: open.

### CR-09. Two tests of R-123 do not show what they name

- Where: `ReminderCoordinatorTests.cs:1874-1890`,
  `R123_Input_made_at_the_lock_screen_is_not_a_return_from_idle`, against `ResetIdle()` in
  `HandleUnlock` (`ReminderCoordinator.cs:315`); and `ReminderCoordinator.cs:446-449`, where
  `_idleShownAt` is stamped for the idle reminder alone.
- What is wrong: (a) the test's tick comes one second after the unlock, inside the debounce of
  the unlock reminder it has just shown, and it asserts `Messages` only. With the reset removed
  the tick does report a return of an hour, the debounce turns it into a raise, and `Messages`
  is unchanged. The behaviour is guarded by its two neighbours. (b) Nothing shows that a lock
  within the debounce closes an idle reminder only: with the stamp taken for the unlock
  reminder too, an unlock reminder would be closed by a lock a second later, under the log
  line of the idle one, and no test fails.
- Confirmed by: (a) `ResetIdle()` removed from `HandleUnlock`, the tests of R-123 run:
  `R123_An_unlock_is_not_a_return_from_idle` red (`Expected: ["Welcome back"]`, `Actual:
  ["Welcome back", "You were away"]`),
  `R123_With_the_unlock_reminder_off_an_unlock_after_idling_shows_nothing` red (`Collection:
  ["You were away"]`), this one green. (b) line 446 widened to `kind == ReminderKind.Idle ||
  kind == ReminderKind.Unlock`, among the six faults: 487 passed.
- Direction: (a) assert that the log has no `Back from idle` line, or tick after the debounce.
  (b) `CreateIdleCoordinator`, `Start`, an unlock, 400 ms, a lock: expect `CloseCount == 0` and
  `IsShowing`.
- Status: open.

### CR-10. R-013's "closes none" is not asserted

- Where: `ReminderCoordinatorTests.cs:608-620`,
  `R013_An_unlock_with_the_unlock_reminder_off_leaves_an_open_reminder_where_it_is`, against
  the switched-off branch of `HandleUnlock` (`ReminderCoordinator.cs:333-337`).
- What is wrong: the test asserts `BringToFrontCount` and `ShowCount`. "closes none" came into
  the row with ADR 0093, and the test was not touched.
- Confirmed by: `_presenter.Close();` added to that branch, among the six faults: 487 passed.
- Direction: add `Assert.Equal(0, _presenter.CloseCount)` and `Assert.True(_presenter.IsShowing)`.
- Status: open.

### CR-11. The hold the log tracks is cleared at a save and when the reminder appears, and no test shows either

- Where: `ReminderCoordinator.cs:264` (`ClearHold()` in `ApplySettings`) and `:595` (after the
  periodic reminder is shown or raised).
- What is wrong: without line 264, a save during a hold leaves `_heldSince` set: the next
  reminder held back for the same reason writes no `Periodic reminder held back` line, and the
  one that appears counts its `shown after N min held back` from before the save. Without line
  595, every reminder after a held one is logged as shown after a hold.
- Contradicts: R-112 (one line when the hold starts, one with the total when the reminder
  appears).
- Confirmed by: the mutation run. Both statements removed, one at a time, and the suite stayed
  green (`ReminderCoordinator.cs:264` and `:595`, `Statement mutation`, `Survived`).
- Direction: two tests on the log. A hold, a save, a hold again for the same reason: expect a
  second `held back` line. A hold, the reminder shown, an interval, the next reminder: expect
  the plain `Periodic reminder shown`.
- Status: open.

### CR-12. `R010_Dispose_is_idempotent` cannot fail

- Where: `ReminderCoordinatorTests.cs:233-243`, against the guard of `Dispose`
  (`ReminderCoordinator.cs:767-770`).
- What is wrong: the test disposes twice and asserts that `Start` then throws. With the guard
  gone the second `Dispose` runs every line again, the fakes accept it, and nothing counts how
  often the timer or the monitor was disposed.
- Confirmed by: the mutation run (`ReminderCoordinator.cs:769`, the guard's `return` removed,
  `Survived`); reported by the reviewer of zone A as well.
- Direction: count the disposals in `FakeTimer` and `FakeSessionMonitor`, and expect one each.
- Status: open. One fix task with CR-08 to CR-11: five small changes to
  `ReminderCoordinatorTests`, no code.

### CR-13. R-113: the switches of the summary, and the clamp and the cut of the idle values, are not pinned

- Where: `tests/MindfulnessReminder.Tests/DecisionLogTests.cs:126-149`,
  `R113_The_summary_reads_every_setting_in_one_line`, against `DecisionLog.Summary`
  (`src/MindfulnessReminder.Core/DecisionLog.cs:118-125`); and `RegistrySettingsStore.Read`
  (`RegistrySettingsStore.cs:127` and `:133`).
- What is wrong: (a) the two summaries asserted are the defaults, all five switches on, and
  one where the periodic, the unlock, the idle and the microphone switch are all off: any swap
  among those four gives the same two texts. (b) The first review's CR-18 pinned the clamps of
  the interval and the retry gap, and Q5 the cuts of the unlock and the periodic message; the
  idle reminder added a third number and a third message, and no expected text in the tests
  contains `clamped IdleMinutes` or `cut IdleMessage`.
- Contradicts: R-113.
- Confirmed by: among the thirteen faults, `OnOff(settings.UnlockEnabled)` replaced by
  `OnOff(settings.IdleEnabled)` in `Summary`, and lines 127 and 133 of `Read` deleted: 488
  passed. Two reviewers reported (b) (zones B and E).
- Direction: (a) a summary with exactly one of the four switches off. (b)
  `R113_A_missing_value_and_two_clamped_numbers_share_one_line` with `IdleMinutes` of `0`,
  which also pins its place between the other two, and an `IdleMessage` of 70 letters,
  expecting `clamped IdleMinutes 0 -> 1` and `cut IdleMessage 70 -> 50`.
- Status: open.

### CR-14. The idle minutes' check is never compared with the clamp, and the full-screen pause is never read back as off

- Where: `tests/MindfulnessReminder.Tests/ReminderSettingsStoreTests.cs:509-517`,
  `R043_The_dialog_idle_minutes_check_matches_the_clamp`, against `ReminderSettings.Normalize`
  (`ReminderSettings.cs:180-185`); and `:188-203`,
  `R052_Both_pauses_and_the_retry_gap_survive_a_round_trip`, against `Read`
  (`RegistrySettingsStore.cs:119-120`).
- What is wrong: (a) the theory asserts `IsIdleMinutesInRange` alone. Its two neighbours also
  expect `Normalize` to leave a number alone exactly when the check accepts it, which is what
  the follow-up of the first review's CR-16 gave them; the idle theory, written later, repeats
  the gap. (b) The round trip saves `PauseWhileFullScreen` as on, its default, and the test of
  the stored flags looks at the string written, never at a `Load`: a store that did not read
  the value back would put the tick back at the next start.
- Contradicts: R-043 ("they agree with the clamp of `Normalize`"); R-052.
- Confirmed by: among the thirteen faults, `> MaxIdleMinutes` changed to `> MaxIdleMinutes + 1`
  in `Normalize`, and the flag read in `Read` or-ed with its default: 488 passed.
- Direction: (a) the two lines the other theories have. (b) save both pauses off and compare
  with `Load()`.
- Status: open.

### CR-15. R-081: the tests of `DetectionLog` show neither a reading that changes under one verdict, nor `camera ON`, nor a whole line

- Where: `src/MindfulnessReminder.Core/DetectionLog.cs`: `SameReading` (100-101), `Line`
  (112-119), `Describe` (127-132); `tests/MindfulnessReminder.Tests/DetectionLogTests.cs`,
  whose helper `At` always passes the camera as off and whose assertions are `StartsWith`,
  `Contains` and `EndsWith`.
- What is wrong: in every test the activity and the verdict change together. With the pause
  for full screen off, a run that goes from `Normal` to `FullScreen` and back under the verdict
  `None` would collapse into one line if `SameReading` compared verdicts alone, which is the
  lost moment the class exists to show.
- Contradicts: R-081 ("one line per run of identical readings"; "`mic ON` and `camera ON`").
- Confirmed by: three faults, all green: `SameReading` reduced to `a.Suppression ==
  b.Suppression`, and `"camera ON "` replaced by the constant `"camera off"` (among the
  thirteen); the separator `"   ->  "` replaced by `" -> "` (among the six).
- Direction: after Q3, which decides the text. One `Assert.Equal` on the whole output of
  `Render` for samples that include the camera on and a reading that changes under one verdict.
- Status: open.

### CR-16. R-070: the top offset of the work area is not pinned

- Where: `src/MindfulnessReminder.Core/WindowPlacement.cs:48`;
  `tests/MindfulnessReminder.Tests/WindowPlacementTests.cs:24-49`.
- What is wrong: both centring tests use an area whose top is 0, and the third lands in the
  branch that pins the window to the area's edge. With a taskbar at the top of the primary
  monitor the reminder would sit that much too high. The left offset is pinned.
- Contradicts: R-070 ("offset by the area's position on the virtual desktop").
- Confirmed by: `area.Top +` dropped from line 48, among the thirteen faults: 488 passed.
- Direction: `CenterIn(new WorkArea(0, 40, 1920, 1040), 440, 260)`, expecting a top of 430.
- Status: open.

### CR-17. R-004: an empty approval value is not pinned

- Where: `src/MindfulnessReminder.Core/RegistryAutoStartManager.cs:128`,
  `IsApprovalRevoked`: `approval is { Length: > 0 } && ...`. The tests always store twelve
  bytes.
- What is wrong: without the length test, a binary value of no bytes under
  `StartupApproved\Run` throws `IndexOutOfRangeException` out of `GetStatus`, which the tray
  menu calls at the start and every time it opens: the crash dialog.
- Contradicts: R-004 ("reading the status never fails").
- Confirmed by: the pattern replaced by `approval is not null`, among the thirteen faults: 488
  passed.
- Direction: `SetBinary(StartupApprovedKeyPath, ValueName, [])` after `Enable()`, expecting
  `Enabled`.
- Status: open.

### CR-18. Texts and values that rows quote are asserted loosely or not at all (R-060, R-091, R-092, R-093)

- Where and what is wrong:
  - R-060, the two pause texts (`src/MindfulnessReminder.Core/TrayTooltip.cs:70-71`).
    `R060_A_held_back_reminder_says_why_instead_of_counting_down` asserts `Contains("paused")`
    and `"mic"` or `"full screen"`, and since the first review's CR-11 the test of the length
    compares `Format` with `Format`. `README.md` quotes the text.
  - R-091, `LicenseInfo.AboutText` (`LicenseInfo.cs:46-52, 63-64`): the tests check its first
    two lines and five fragments, not the blank line before the disclaimer nor its wording.
  - R-092, `<PackageLicenseExpression>` (`Directory.Build.props:20`): no test names it.
  - R-093 (`LicenseHeaderTests.cs:194-204`): the test asks that the `LICENSE` item carries the
    attribute `CopyToOutputDirectory`, not what it is set to.
- Confirmed by: five faults, all green. Among the thirteen: the microphone text reworded to
  `" - paused: mic"`; `Copyright + "\n\n" + Warranty` with one line break; the expression
  changed to `MIT`; `CopyToOutputDirectory="Never"` in the App project. Among the six: the
  words after `ABSOLUTELY NO WARRANTY` replaced.
- Direction: assert each text whole and each value as the row gives it.
- Status: open.

### CR-19. Rules of `implemented` rows sit in App, where no test reaches them (R-005, R-043, R-030)

- Where:
  - R-005: `src/MindfulnessReminder.App/TrayIconHost.cs:140-165`, `OnAutoStartClick`: which
    status makes a click disable and which enable (line 148), and which exceptions become the
    balloon. The `R005_` tests call `Enable` and `Disable` themselves.
  - R-043: `src/MindfulnessReminder.App/SettingsWindow.xaml.cs`, `OnSaveClick`: the idle
    minutes are read when the idle or the periodic reminder is on (line 140, added on
    2026-11-26), a field of a switched-off feature that does not read is saved as its default,
    and the boxes are read from the top down.
  - R-030: `src/MindfulnessReminder.App/WindowsActivityMonitor.cs:259-263`, `IsOpenNow`: a
    record is open when its start is above zero and its stop is present and zero.
- What is wrong: the test project references Core only (ADR 0042), so no change to these lines
  can fail a test: line 148 turned into `!= AutoStartStatus.Disabled` would make a click on an
  entry vetoed in Task Manager delete it, with the suite green. The rows are `implemented`
  and, unlike R-045, R-046, R-100 and R-102, do not say which part is checked by a tray start.
  ADR 0042's list of the small rules still in App names the refusal rule of `OnSaveClick` and
  neither of the other two.
- Contradicts: `CLAUDE.md` ("If a new rule cannot be tested because it sits in the App
  project, it is in the wrong project").
- Confirmed by: reading the three members and the project references. Two reviewers reported
  the click (zones C and E).
- Direction: the owner's choice, rule by rule: move it to Core as a function with tests (from
  a status to the action of a click; from the texts and switches of the window to settings or
  a complaint; from two stored numbers to open or not), or say in the row what is checked by
  hand. Recommendation: move all three; the second is the largest and the one that changed
  most recently.
- Status: open.

### CR-20. Three requirement rows the idle reminder left behind: R-026 against R-125, R-011, R-032

- Where: `docs/requirements.md`.
- What is wrong:
  - R-026: "Switching the periodic reminder off stops the countdown and the timer at once".
    R-125: the timer "runs while ... either the periodic countdown runs or the idle reminder
    is on", and so does `SyncTimer`. `R026_Switching_the_feature_off_stops_the_timer`
    (`ReminderCoordinatorTests.cs:445-454`) passes because its coordinator has no input
    source, an arrangement the application never builds. R-027 was reworded for this, R-026
    was not.
  - R-011: "of the last reminder shown, unlock or periodic". An idle reminder sets the same
    stamp (`ReminderCoordinator.cs:444`).
  - R-032: "both apply to both reminders". There are three, and R-121 has the idle one obey
    them.
- Confirmed by: a probe for the first. `CreateIdleCoordinator`, `Start`,
  `ApplySettings(IdleSettings with { PeriodicEnabled = false })`, expecting the timer stopped:
  `Assert.False() Failure`, `Expected: False`, `Actual: True`. The other two by reading.
- Direction: reword the three rows; no code. The test of R-026 says which coordinator it means,
  or gains a second half on the one with an input source.
- Status: open.

### CR-21. Design notes and two decision records that are no longer true

- Where and what is wrong:
  - `docs/design/periodic-reminder.md:34-38`: `Locked` is raised "for this and nothing else",
    and a window open at the unlock "would raise it instead of showing one". Since ADR 0093 a
    lock also closes an idle reminder (R-123), and an unlock after the debounce replaces an
    open window (R-124). Lines 52-59: the coordinator "keeps two times of its own"; with
    `_idleShownAt` there are three. Line 63: "Two smaller rules" above three bullets.
  - `docs/design/pausing.md:76-79`: the hold is cleared "on a lock, an unlock, a settings
    change, or a clock moved back". A return from idle clears it too (`HandleIdleReturn`).
  - `docs/design/settings-storage.md:78-79`: the clamps are found "by comparing the two
    numbers". Three are compared.
  - ADR 0067 says that the crash handler "marks the exception handled and shuts down", lists it
    among the callers of `Shutdown()`, and has the consequence "Every way out calls
    `Shutdown()`". Since ADR 0072 the handler ends in `Environment.FailFast`. ADR 0067's status
    is still plain `accepted 2026-10-09`, and ADR 0072 names nothing it supersedes.
  - ADR 0042, Consequences: its list of the rules still in App has "the parsing of `--detect`
    and its ten-minute clamp (`App.DetectDuration`)", which moved to Core with the first
    review's CR-10 (`CommandLineSwitches.TryGetDetectDuration`).
- Contradicts: the rule "Design notes"; ADR 0024 for the two records.
- Confirmed by: reading each passage.
- Direction: the notes are corrected in place. The two records change as ADR 0024 allows: a
  status line and a `Supersedes` line for 0067 and 0072, a dated note for 0042.
- Status: open. One sentence of it was corrected on 2026-11-27 with CR-05 (`8955dcd`), which
  added a fourth time to it: `docs/design/periodic-reminder.md` now names the four times the
  coordinator keeps. The rest of that note's passages, the other notes and the two records are
  as the entry found them; ADR 0072's status now names ADR 0096 for one part (CR-04), which is
  not the correction this entry asks for.

### CR-22. Comments that are no longer true

- Where and what is wrong:
  - `src/MindfulnessReminder.Core/IntervalSchedule.cs:68-74`, `Restart`: lists every place the
    countdown restarts and omits the return from idle.
  - `ReminderCoordinator.cs:140-144`, the `debounce` parameter: "How soon after a reminder was
    shown an unlock shows none". It is also the debounce of a return from idle and the time in
    which a lock closes an idle reminder.
  - `IPeriodicTimer.cs:20-25`: "two separate things need it". A third is the reading of the
    last input on every tick (R-125).
  - `tests/MindfulnessReminder.Tests/TrayTooltipTests.cs:56-61`: "NotifyIcon.Text throws above
    63 characters". It is 127 on .NET 6 and later, as `TrayTooltip.cs:27-37` and ADR 0059 say.
  - `src/MindfulnessReminder.App/app.manifest:17`: the comment `Windows 10 / 11` stands over
    five `supportedOS` entries, which are Vista, 7, 8, 8.1 and 10.
  - `Theme/DarkTheme.xaml:23`: "merged into SettingsWindow ALONE". `AboutWindow.xaml:41`
    merges it too.
  - `SettingsWindow.xaml.cs:399-400`, `ClearError`: `ErrorText` is said to be null "while the
    constructor is still running InitializeComponent and the initial Text assignment fires this
    handler". The assignments are at lines 72-84, after `InitializeComponent`.
  - Two reminders where there are three: `BreakWindow.xaml:98-99`, `BreakWindow.xaml.cs:37-38`,
    `SettingsWindow.xaml:273-275`.
  - `DarkMenuRenderer.cs:132` sets `DisabledTextColor` for a disabled item, under a comment
    (124-126) that says the base draws `GrayText` whatever is set; no tray item is ever
    disabled.
- Confirmed by: reading each line.
- Direction: one pass, or each with the next change to its file. Comments, so no test comes
  first.
- Status: open.

## The mutation run

`scripts/mutate.ps1 -Mutate "**/<file>.cs"`, five runs, 1,117 seconds in all. No run had been
timed before.

| File | Tested | Killed | Timeout | Survived | Score | Seconds |
| --- | --- | --- | --- | --- | --- | --- |
| `IdleReturnDetector.cs` | 6 | 6 | 0 | 0 | 100 % | 64 |
| `LastInputReading.cs` | 10 | 7 | 2 | 1 | 90 % | 202 |
| `SettingsCommit.cs` | 9 | 6 | 1 | 2 | 77.8 % | 80 |
| `CommandLineSwitches.cs` | 56 | 46 | 1 | 9 | 83.9 % | 192 |
| `ReminderCoordinator.cs` | 138 | 121 | 1 | 16 | 88.4 % | 567 |

What became of the 28 survivors:

- **Entries.** `ReminderCoordinator.cs:264` and `:595` are CR-11; `:769` is CR-12.
- **Not pinned, and no entry: no row asks for it.** The twelve null and disposed checks at the
  top of five members (`ReminderCoordinator.cs:168-171, 253, 254`, `SettingsCommit.cs:50, 51`,
  `CommandLineSwitches.cs:52, 53, 76, 77`). `ReminderCoordinator.cs:179`: no test passes a
  refresh interval of its own. `:779`: the fake timer's `Dispose` stops it as `Stop` does.
  `:440, :542, :569`: three raises of `CountdownChanged` (a return skipped for a pause, a
  return on a tick, a reminder held back); without one the tooltip is a tick late, at most a
  second. `CommandLineSwitches.cs:58` and `:227`: with the `=` dropped from the prefix
  compared, `--detective` would be read as `--detect`; it goes with Q7. `:125`: two bare
  `--detect` before the text of `--preview`.
- **Equivalent.** `ReminderCoordinator.cs:494` (what the last tick saw of the window, after a
  lock: the unlock starts the measuring anew, so the first tick sees no return) and `:710` (the
  `return` skipped falls into an `Evaluate` that gives the same answer);
  `CommandLineSwitches.cs:205` and `:211` (zero seconds and exactly ten minutes come out the
  same either way); `LastInputReading.cs:69` (`>=` against `>` at exactly 24.8 days, one
  millisecond in 49.7 days).

Stryker could not compile 148 of its mutants in each run, among them 37 of the 215 of
`ReminderCoordinator.cs` and 7 of the 13 of `IdleReturnDetector.cs`. Those were not tested, so
the scores are of the rest. Why they do not compile was not looked at: the tool is the
process's.

## Questions for the owner

Each comes with a recommendation (the rule "Questions to the owner"). None was decided here.

- **Q1. R-022 against R-122 and R-125, on the first tick after a sleep without a lock.** R-022:
  "due at 09:30, asleep from 09:20 to 11:00: the reminder appears at 11:00". Microsoft's page
  for `GetTickCount64` gives it as the time since the system was started and sends the reader
  to `QueryUnbiasedInterruptTime` for the time spent in the working state, so the count runs
  through a sleep, which ADR 0092 left unmeasured. A sleep longer than the idle minutes is then
  idle, and a first tick that sees the key that woke the machine is a return (R-125): the idle
  text appears in place of the periodic one, or, with the idle reminder off, nothing, and the
  next reminder is due a whole interval later. A probe shows the second: the idle reminder
  off, 100 minutes, `Touch`, tick, expecting one message: failed, none shown. Recommendation:
  R-022 says that a return on that tick takes the reminder's place, the count is measured once
  across a real sleep, and no code changes.
- **Q2. A reminder replaced under the pointer.** Someone who comes back to an open reminder and
  reaches for the mouse moves it first. The move is the return: the next tick, at most a
  second later, closes the reminder and queues the idle one, which opens 600 ms after. The
  click that was on its way lands on whatever is under the middle of the screen, or on the new
  reminder's `Close`. R-124's "a return from idle whose input closed the open reminder is
  served by it" covers Esc and a click with no move before it, and so does the sentence of
  `README.md` (lines 83-84). ADR 0093 records the gap, not the click. Two reviewers raised it
  (zones D and E); nobody observed it. Recommendation: look at it in the owner's copy with a
  one-minute interval; if the click does go through, show a reminder that replaces another
  without the delay, which exists for the moment of an unlock.
- **Q3. R-081's line against the padded output.** `DetectionLog.Describe` writes `"mic ON "`
  and `"camera ON "` as wide as `off`, so a held line reads `mic ON , camera ON , FullScreen`,
  with a space before each comma, where the row shows `mic off, camera off, <state>` and says
  `mic ON` replaces it. The dialog is a message box in a proportional font, where the padding
  aligns nothing. Recommendation: drop the padding; CR-15 then pins the line.
- **Q4. R-080 against the dialog.** The row names a blank line after the camera line and one
  before the banner. `App.xaml.cs:249` writes a third, before `With the current settings:`.
  Recommendation: the row follows the dialog.
- **Q5. R-060 says "while a reminder is held back".** With the periodic reminder on, an unlock
  or a return skipped during a call leaves `Suppression` at the reason, so the tooltip reads
  `paused while your mic is on` with nothing held back and a whole countdown hidden. R-034
  explains it ("the reason of the last reading"); R-060 reads as if only a reminder held back
  showed the reason. Recommendation: reword R-060 in R-034's terms; no code.
- **Q6. An `IOException` from a registry write.** `RegistryRefusal.IsReadRefusal` counts it and
  `IsWriteRefusal` does not. While registering it is a refusal (R-003); from Save or from the
  tray checkbox it ends in the crash dialog (R-005 and R-046 name two exceptions). No row says
  why they differ. Recommendation: count it as a refusal of a write too, one rule in the three
  places, and name it in the two rows.
- **Q7. `--preview=text`, and any switch the application does not know, are a tray start.**
  `--detect=30` is read and `--preview=Breathe` is not, which the tests pin as intended. The
  consequence is written nowhere: a mistyped switch run from a worktree build with no tray
  copy running registers auto-start on a first run, or repairs the Run path to that build
  (R-003, R-006). Recommendation: an argument that starts with `--` and is not one of the
  application's own starts nothing; a row for it, with the prefix cases of the mutation run.
- **Q8. The crash dialog before the restart (R-076, ADR 0072).** While it waits for OK, which
  can be hours when the error came with nobody there, there are no reminders, the unlock is
  not heard, and a second copy exits on the mutex. Since ADR 0072 the restart, the balloon,
  the `Crashed:` line and the event in the Application log carry what the dialog was for.
  Recommendation: decide it with CR-04, which changes the same lines; until then it stays.
  Left open by the owner on 2026-11-27, when CR-04 was fixed: the dialog stays (ADR 0096).
- **Q9. Esc in a modal editor (ADR 0081, "nobody types it mid-sentence").** In Vim it is typed
  all the time, so a reminder that takes the focus there is dismissed unread and the key is
  lost to the editor. A recorded decision. Recommendation: leave it.
- **Q10. A message that is only half a character.** `IsMessageAcceptable`
  (`ReminderSettings.cs:340-349`) accepts a lone high surrogate, and `NormalizeMessage` then
  reads it as the default text: Save stores `Ground yourself` without the refusal a blank
  message gets, where R-043 says the check agrees with `Normalize`. It needs a deliberate
  paste, like Q6 of the first review. Read, not probed. Recommendation: leave it.
- **Q11. R-120 says "a failed call is never a return from idle".** The plan of the idle
  reminder records, left at the owner's word, that a run of failed reads longer than the idle
  minutes while the user works ends in a false return at the first good read. The row states
  more than the code gives. Recommendation: say so in the row.
- **Q12. The log's stamps at the autumn clock change.** They are local time with no offset
  (ADR 0073), so in the repeated hour the lines go back by an hour and look out of order, with
  no `Clock moved back` line, the schedule running on UTC. Recommendation: leave it; a dated
  note in the ADR if a reader of the log is ever caught by it. Answered by the owner on
  2026-11-27, with the move of the log to NLog: every line carries its offset from UTC, so the
  repeated hour reads `+03:00` and then `+02:00` and the lines are in order (R-110, ADR 0097;
  `R110_The_hour_repeated_in_autumn_reads_as_two_offsets`). The stamp is rendered from a
  `DateTimeOffset`, not by NLog. Not observed at a real clock change.

## Unverified claims

Reported by a reviewer, not confirmed and not disproved. None is a finding until someone
observes it.

- **U1. A right-click on the scroll bar of Settings opens WPF's stock light menu.** The fix of
  the first review's CR-08 gave the text boxes a dark menu; the scroll bar added on 2026-11-26
  (`SettingsWindow.xaml:75-80`, the `ScrollBar` style at `Theme/DarkTheme.xaml:475-508`) would
  have WPF's own (Scroll Here, Top, Bottom and the rest), against R-075. To check: on a screen
  where Settings scrolls, a right-click on the bar; or the throwaway program of ADR 0089 with
  the window's height limited.
- **U2. The height limit of Settings is worked out at the scale the process started with.**
  `SettingsWindow.xaml.cs:69`, `MaxHeight = SystemParameters.WorkArea.Height`. If WPF converts
  the work area with the system DPI of the start, then after the primary monitor's scale
  changes with the tray copy running, the limit is wrong by the ratio of the two, and at a
  larger scale Settings is taller than the screen with `Save` and `Cancel` out of view (R-042).
  This is on the primary monitor itself, not the second-monitor case the owner left. To check:
  start the copy, change the scale of the primary monitor, open Settings.
- **U3. A finger that goes down on a text box does not drag the fields of Settings.** The
  box's own content host would take the touch and, having nothing to scroll, not pass it on to
  `FieldsScroller` (`SettingsWindow.xaml:79`), against R-042 ("the wheel or a finger"). The
  reviewer is unsure, and `docs/design/windows.md` says it was not tried. It needs a touch
  screen.
- **U4. The two message boxes are drawn without visual styles.** `app.manifest` has no
  dependency on version 6 of the common controls, and both dialogs (`--detect`, the crash) are
  WPF's `MessageBox.Show`; `EnableVisualStyles` (`App.xaml.cs:123`) is Windows Forms' and comes
  after `--detect` has returned. To check: `MindfulnessReminder.exe --detect` and a look at
  the OK button, which the review could not take with the workstation locked.
- **U5. `SystemEventsSessionMonitor.cs:105`: "keeps the process pinned by SystemEvents' own
  thread".** The reviewer holds that `SystemEvents` makes its window on the subscribing thread
  when that thread is STA, so that here there is no such thread. The unsubscription is right
  either way. To check: the source of `Microsoft.Win32.SystemEvents`.
- **U6. "An empty one would remove the registration" (`ApplicationRestart.cs:28-29`).** The
  reviewer remembers that an empty command line only clears the registered arguments and that
  `UnregisterApplicationRestart` is what removes a registration. No behaviour depends on it.
  To check: Microsoft's page for `RegisterApplicationRestart`.
- **U7. Whether the restart of ADR 0072 was measured with the mutex held.** If Windows could
  start the new copy before the old process's handle is closed, that copy would exit silently
  as a second instance (R-002) and nothing would come back. The record says "0.2 s after the
  exit" and does not say whether the probe held a mutex.
- **U8. An Esc held past the keyboard's repeat delay still cancels Settings behind a reminder.**
  Raised by the review of the branch that fixed CR-01, on 2026-11-27, from reading: the fix
  handles the key-down that closes the reminder, and the repeats the keyboard sends while the
  key stays down (after 250 ms to 1 s) arrive once the reminder is gone, at the Settings
  window, whose `Cancel` is `IsCancel`. It was so before the fix as well. Left by the owner as
  a claim. To check: Settings open with an edit, a reminder over it (a one-minute interval),
  Esc held for a second.

## Rejected claims

None. Every claim of a defect or a test gap was confirmed or left unverified above.

## What the first review leaves open

Not copied here; each is in `2026-11-13-application-code-review.md`.

- **CR-05 of that review** (a sign-out that is cancelled still ends the tray copy): open, and
  the owner's to observe and decide. The code is unchanged.
- **U1 of that review** (a capture record left open would hold every reminder back): unchanged,
  with one more consequence since the idle reminder: every reading that gives a reason also
  marks the user present (`ReminderCoordinator.Evaluate`), so the idle reminder would never be
  shown either.
- **U2 of that review** (the overdue tick before the lock after a sleep) has changed shape:
  since ADR 0093 an unlock more than two seconds after the reminder that opened behind the lock
  replaces it, so "the unlock would raise it" holds only within the debounce. It has an idle
  sibling: a tick that sees the key that woke the machine before the lock arrives shows the
  idle reminder, which the lock closes only when it comes within two seconds (R-123). Neither
  was observed.
- **U6 of that review** (a remote session): unchanged. CR-05 above is its relative: a start
  with no lock event at all.
- The open half of that review's CR-07: whether typing in Settings can leave half a pair at
  the 50th unit is still not checked.

## Found sound

So that the next review does not start from nothing. Read by a reviewer in full and found to
match its requirement rows; not probed further unless an entry above says so.

- The idle reminder, row by row (R-120 to R-125): the 32-bit wrap of the stamp, a stamp ahead
  of the count, a failed read at a tick and at a reset, a busy reading stamped with the tick's
  own count, the threshold (`>=`), the timer in every combination of the three switches, locked
  and unlocked. `IdleReturnDetector`: all six mutants killed.
- The order of a return in `HandleUnlock`, `HandleIdleReturn` and `ShowReturnReminder` (R-012 to
  R-014, R-121, R-122, R-124, ADR 0093): every path that shows or raises outside the debounce
  reads the pauses first, a skip never touches an open window, and the coordinator never calls
  `Show` while `IsShowing`.
- `IntervalSchedule` and `IsWithin` on all three stamps, each boundary exclusive where its row
  says so; the fix of the first review's CR-02 and CR-03 covers the newer `_idleShownAt` too.
- `ReminderSettings`, `RegistrySettingsStore`, `SettingsCommit`, the auto-start pair at every
  refusal point, `FakeRegistryStore` against `WindowsRegistryStore`, `DecisionLog` and
  `FileDecisionLog`, `CrashReport`, `ApplicationRestart`, and `CommandLineSwitches` in every
  order of the switches a reviewer could build, CR-02 apart. (`FileDecisionLog` was replaced on
  2026-11-27 by `LogSetup`, `DecisionLogFile` and `NLogDecisionLog`, with NLog, ADR 0097; this
  review did not read those, and `DecisionLog.FormatLine` became `Stamp` and `Fold`.)
- App's start-up order, the mutex, the crash handler's order (CR-04 apart), the three P/Invokes
  of the adapters, and each adapter against the comments of its Core interface.
- `WpfReminderPresenter` against every sentence of `IReminderPresenter`, `IsShowing` on all
  five routes; `BreakWindow`'s Enter and Space; the validation, the texts and the enabling of
  the Settings window, word for word against R-042, R-043 and R-046; the dark theme's keys and
  disabled triggers, and the seven colours of `DarkMenuRenderer` against the XAML.
- Every log line of R-112 against `DecisionLog` and a test of its exact text; the eleven value
  names and their reading order.
- The fixes of the first review as they stand at `a15a1bd`, with the neighbours named in
  CR-13 and CR-14.

## Not covered

- The process: `scripts/`, the hooks, `.claude/`, `tests/MindfulnessReminder.ProcessTests/`,
  CI. Left out at the owner's word; it has never been reviewed.
- Anything that needs a tray start of the reviewed build, or a look at the screen: CR-04, the
  adapter half of CR-05, Q2, U1, U2 and U4.
- A touch screen (U3), a second monitor, a remote session, a real sleep and resume (Q1).
- The 148 mutants Stryker could not compile, and the mutation of the Core files not named
  under "The mutation run".
- `README.md`'s wording (Q2 apart), the missing XML comments (ADR 0069) and the analyzer
  findings `CLAUDE.md` counts.

## Suggested order

By severity, then by what unblocks what. Each line is one task.

1. CR-01: one line and the probe again. Nothing to decide. Done on 2026-11-27 (`63e8678`).
2. CR-05 with CR-07, after a sentence for R-123: the one finding whose premise is in the
   owner's log. Done on 2026-11-27 (`2c6aab0`, `240f348`, `8955dcd`).
3. CR-02 with CR-03: the two faults of `--detect`; CR-02 after the owner's choice. Done on
   2026-11-27 (`ce039f1`, `679255d`).
4. CR-04, with Q8 decided beside it: both are about the crash dialog. CR-04 done on 2026-11-27
   (`3c70ee6`); Q8 left open.
5. CR-06, after the owner's choice; if it is the recommended one, it is a row. **The next open
   one.**
6. CR-08 to CR-12 together: tests of `ReminderCoordinatorTests`, no code. Before any further
   change to the coordinator.
7. CR-13 with CR-14: the tests of the settings store and of the log's summary.
8. CR-16, CR-17 and CR-18 together: small tests, no code.
9. CR-15, after Q3.
10. CR-19, after the owner's choice: the largest of the S4, since rules move to Core.
11. CR-20, CR-21 and CR-22: rows, notes, records and comments; one pass, no code.
12. Q1 to Q12 as the owner answers them; U1 to U7 as someone observes them. U4 is a minute:
    `--detect` and a look.
