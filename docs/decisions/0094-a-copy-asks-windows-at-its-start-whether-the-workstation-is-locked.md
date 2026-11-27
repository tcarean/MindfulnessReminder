# 0094. A copy asks Windows at its start whether the workstation is locked, and a start behind a lock waits for the unlock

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
in and locked by itself, as after a restart for an update.

CR-07 is the other half: only the stopped timer kept a tick from running behind a lock, and
`HandleTick` never looked at whether the schedule was suspended.

## Decision

- `ISessionMonitor.IsLocked` says whether the workstation is locked at the moment of the call.
  `ReminderCoordinator.Start` reads it once, after the monitor is started, so that an unlock
  between the two is still heard. When it is true the start is as a lock that has just arrived:
  the schedule is suspended, the measuring of idle is not started, no timer runs, and the log
  gets `Workstation locked at the start`. The unlock that follows is an unlock like any other.
- `HandleTick` does nothing while the schedule is suspended.
- The App answers, in `WindowsSessionLock`, with
  `WTSQuerySessionInformationW(WTS_CURRENT_SERVER_HANDLE, WTS_CURRENT_SESSION, WTSSessionInfoEx)`:
  locked when the answer's `Level` is 1 and its `SessionFlags` is `WTS_SESSIONSTATE_LOCK` (0).
  A call that fails, an answer too short to hold the flags and `WTS_SESSIONSTATE_UNKNOWN` are
  all "not locked": a copy that cannot tell behaves as it did before this record.

Checked against Microsoft's pages for `WTSQuerySessionInformationW`, `WTS_INFO_CLASS`,
`WTSINFOEXW` and `WTSINFOEX_LEVEL1_W` on 2026-11-27, and measured the same day on Windows 10
19045 with a throwaway program that called `WindowsSessionLock.IsLocked` of the task's build
once a second: `SessionFlags` read 1 while unlocked, 0 in each of the 26 readings of a lock (the
first of them taken by a process started behind that lock), and 1 again from the first reading
after the unlock. The answer was 232 bytes, the level 1, the flags at offset 16.

## Alternatives rejected

- **`OpenInputDesktop`, or the name of the input desktop.** It says that the desktop receiving
  input is not the application's own, which is also true while a UAC prompt is on the secure
  desktop: a copy started in that moment would wait for an unlock that never comes.
- **`WTSRegisterSessionNotification`.** It reports changes, as `SystemEvents.SessionSwitch`
  does (ADR 0063); the lock that was there before the start is not one.
- **Asking on every tick.** Once started the two events are enough, and R-125 has the timer
  stopped behind a lock: a question a second would be asked for nothing.
- **The guard in the tick alone (CR-07 without CR-05).** The coordinator would still not know it
  is locked: `Remaining` would count down, and the timer would run.
- **A state that cannot be read counted as locked.** With Remote Desktop Services stopped the
  call fails every time, and the copy would show nothing until the first unlock.
- **Leaving the code and rewording R-120 and R-123.** Reminders opened behind a lock, and an
  idle reminder for a user who switched the unlock reminder off, are the fault, not a wording.

## Consequences

- A copy that reads "locked" at its start shows nothing until an unlock is reported. If Windows
  ever said "locked" for a session whose unlock it then does not report, that copy would stay
  silent until the next lock and unlock. Microsoft documents the two flags as reversed on
  Windows 7 and Windows Server 2008 R2 only, which .NET 8 does not run on. Not measured: a
  remote session, and a start of the tray copy itself behind a lock, which a worktree build must
  not make; the tray copy's log shows it after the merge, by the new line.
- The log tells a start behind a lock from one on an unlocked desktop.
- Guards: `R123_A_start_behind_a_lock_counts_and_reads_nothing_until_the_unlock`,
  `R123_With_the_unlock_reminder_off_the_unlock_after_a_start_behind_a_lock_shows_nothing`,
  `R123_A_tick_behind_a_lock_reads_nothing_and_shows_nothing` and
  `R112_A_start_behind_a_lock_is_logged`, on a fake monitor that is given a state.
  `WindowsSessionLock` itself: none by test; the measurement above.
