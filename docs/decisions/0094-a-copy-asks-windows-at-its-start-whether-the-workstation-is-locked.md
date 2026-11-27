# 0094. A copy asks Windows at its start whether the workstation is locked, and a start behind a lock goes on asking until the unlock

Date: 2026-11-27
Status: accepted 2026-11-27

## Context

The second review of the application (`docs/reviews/2026-11-27-second-application-code-review.md`,
CR-05 and CR-07). `ISessionMonitor` reports two changes, a lock and an unlock, and nothing says
what the session is at a given moment. A copy that starts while the workstation is locked
therefore hears no `Locked`, and the coordinator starts as on an unlocked desktop: the countdown
runs, the last input is read every second, the periodic reminder opens behind the lock, and the
first key of the PIN, hours later, is a return from idle on the tick count. With the unlock
reminder off and the idle one on, the user is met by an idle reminder where R-123 says an unlock
shows nothing. R-120 ("never behind a lock"), R-123 and ADR 0048 all assume a lock the
coordinator was told about.

The premise is in the owner's decision log: four starts between 2026-10-28 and 2026-11-09 are
followed by `Workstation unlocked` with no `Workstation locked` between them, the unlock coming
3 to 116 seconds after the start. Windows does start the Run entries of a session it has signed
in and locked by itself, as after a restart for an update. In all four the unlock was heard.

CR-07 is the other half: only the stopped timer kept a tick from running behind a lock, and
`HandleTick` never looked at whether the schedule was suspended.

The fix was reviewed twice on its branch, the same day, and changed each time:

- The first version suspended a copy started behind a lock until `Unlocked` was raised and
  nothing else. The measurement below locked and unlocked a session that was already running,
  and nobody measured what Windows reports when the Run entries start at an ordinary sign-in,
  which raises a logon, not an unlock. A copy that read "locked" there, with no unlock to
  follow, would count and show nothing until the next lock and unlock. The owner chose a safety
  net over waiting for a measurement at a sign-in: the copy asks again while it waits.
- The second version asked a yes or no, and "no" was also what a failed call and a state
  Windows does not know came out as. One such answer among the hundreds of a long lock would
  have ended the wait behind the lock: the countdown running and the input read there, which
  is CR-05 again, in the one case the log shows to happen, to guard one nobody has seen. The
  answer became one of three.

## Decision

- `ISessionMonitor.LockState` says what the session is at the moment of the call: `Locked`,
  `Unlocked`, or `Unknown` when Windows does not say. `ReminderCoordinator.Start` reads it
  once, after the monitor is started, so that an unlock between the two is still heard. When
  the answer is `Locked` the start is as a lock that has just arrived: the schedule is
  suspended, the measuring of idle is not started, and the log gets `Workstation locked at the
  start`. The unlock that follows is an unlock like any other. `Unknown` is not a lock: a copy
  that cannot tell starts as it did before this record.
- Such a start does not take that unlock on trust. Until an unlock or a lock is heard, the
  timer runs, whatever the switches, and every `ReminderCoordinator.DefaultLockedStartRefresh`
  (10 s) a tick asks again. A tick that is told `Unlocked` does what an unlock does to the
  countdown and to the measuring of idle, shows no reminder, and writes `Workstation found
  unlocked`. `Unknown` is not an unlock: the copy goes on waiting and asking. An unlock heard
  after the workstation was found unlocked is an unlock like any other. A lock heard while the
  start still waits is that same lock: it writes no second line, and it ends the asking, since
  a lock that is heard will have its unlock heard.
- Behind a lock a tick reads no input and shows nothing. After a lock that was heard it asks
  nothing either.
- The App answers, in `WindowsSessionLock`, with
  `WTSQuerySessionInformationW(WTS_CURRENT_SERVER_HANDLE, WTS_CURRENT_SESSION, WTSSessionInfoEx)`:
  `Locked` when the answer's `Level` is 1 and its `SessionFlags` is `WTS_SESSIONSTATE_LOCK` (0),
  `Unlocked` when it is `WTS_SESSIONSTATE_UNLOCK` (1). A call that fails, a function that is not
  there to be called, an answer of another level or too short to hold the flags, and any other
  value of the flags, `WTS_SESSIONSTATE_UNKNOWN` among them, are `Unknown`.

Checked against Microsoft's pages for `WTSQuerySessionInformationW`, `WTS_INFO_CLASS`,
`WTSINFOEXW` and `WTSINFOEX_LEVEL1_W` on 2026-11-27, and measured the same day on Windows 10
19045 with a throwaway program that called the function of `WindowsSessionLock` in the task's
build once a second, a yes or no at the time, and printed the raw answer beside it:
`SessionFlags` read 1 while unlocked, 0 in each of the 26 readings of a lock, and 1 again from
the first reading after the unlock. The tray copy's log has that lock at 08:54:14, and the
first of the 26 readings, which the program takes as it starts, is of 08:54:18: that reading
was taken behind the lock. The answer was 232 bytes, the level 1, the flags at offset 16. After
the function was given its three answers, the locked one was read through it: three readings of
10:33:06 to 10:33:08 gave `Locked`, the raw flags 0, by a process started behind a lock that
the tray copy's log has at 10:32:36. The unlocked one was not read through it again; its
comparison with 1 rests on the raw value measured above.

The same program timed the question: six runs of 1000 calls took between 2.3 and 29.9 ms a call,
the later runs of each start the faster ones. That is a call into another process, which is why
the question is asked every ten seconds and not on every tick, as the activity monitor is
(ADR 0053).

## Alternatives rejected

- **`OpenInputDesktop`, or the name of the input desktop.** It says that the desktop receiving
  input is not the application's own, which is also true while a UAC prompt is on the secure
  desktop.
- **`WTSRegisterSessionNotification`.** It reports changes, as `SystemEvents.SessionSwitch`
  does (ADR 0063); the lock that was there before the start is not one.
- **Waiting for the unlock event alone after a start behind a lock.** The first version. Not
  shown to fail, and not measured where it matters, a sign-in; if Windows ever said "locked"
  there with no unlock to follow, nothing would bring the copy back.
- **A yes or no from the monitor.** The second version. A "no" that also means "cannot tell"
  is harmless at a start and ends the wait behind a lock.
- **Measuring at a sign-in first.** It needs a program in the owner's Startup folder and a
  sign-out, and one sign-in on one machine would still not speak for the others.
- **Asking on every tick, or after every lock.** After a lock that was heard, the events are
  enough and R-125 has the timer stopped. And at 2 to 30 ms a call, a question a second is the
  kind of cost ADR 0053 keeps off the tick.
- **The unlock reminder when the workstation is found unlocked.** When it was unlocked is not
  known, a sign-in shows none (R-010), and an unlock that is merely late still brings its own.
- **The guard in the tick alone (CR-07 without CR-05).** The coordinator would still not know it
  is locked: `Remaining` would count down.
- **A state that cannot be read counted as locked at a start.** With Remote Desktop Services
  stopped the call fails every time, and the copy would wait for an answer that never comes.
- **Leaving the code and rewording R-120 and R-123.** Reminders opened behind a lock, and an
  idle reminder for a user who switched the unlock reminder off, are the fault, not a wording.

## Consequences

- A copy started behind a lock is back within ten seconds of the unlock even if Windows reports
  none, as long as Windows says "unlocked" when asked. A copy that is told `Locked` at its
  start, hears no unlock and is told nothing but `Unknown` or `Locked` afterwards stays silent
  until the next lock and unlock; Microsoft documents the two flags as reversed on Windows 7
  and Windows Server 2008 R2 only, which .NET 8 does not run on.
- An unlock can be found a moment before it is heard: the log then has `Workstation found
  unlocked` and, right after it, `Workstation unlocked` with the unlock reminder. The countdown
  is restarted twice, to the same effect.
- A lock heard while a start behind a lock still waits ends the asking, so from there the copy
  trusts the unlock event as it does after any lock.
- For as long as a start behind a lock lasts, the timer ticks once a second and Windows is
  asked every ten: after a restart for an update at 03:00 that is unlocked at 08:00, about
  1800 questions.
- The log tells a start behind a lock from one on an unlocked desktop.
- Not measured: a remote session; a start of the tray copy itself behind a lock, and at a
  sign-in, which a worktree build must not make; whether Windows ever fails the call or answers
  `WTS_SESSIONSTATE_UNKNOWN` for a session that is locked. The tray copy's log shows the first
  two after the merge, by the two new lines.
- Guards: the tests of R-123, R-112 and R-125 named `..._behind_a_lock...`,
  `..._found_unlocked...`, `..._cannot_tell...` and
  `R123_Start_asks_whether_the_workstation_is_locked_once_and_after_the_monitor_is_started`, on
  a fake monitor that is given a state and counts the questions. `WindowsSessionLock` itself:
  none by test; the measurement above.
