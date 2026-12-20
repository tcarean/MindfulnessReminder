# 0092. A third reminder on the return from idle: idle is the distance between two inputs on the system tick count, the pause switches say what is not idle, and it is measured with the reminder off

Date: 2026-11-26
Status: accepted 2026-11-26; eleven values, the timer while the idle reminder is on superseded by 0103
Supersedes: 0046 in part (the timer running only while the schedule counts down); 0049 in part (the two sources of a reminder); 0061 in part (eight values)

## Context

The unlock reminder (ADR 0049) is seen only by someone who locks the workstation. On 2026-11-26
the owner asked for a reminder for those who walk away without locking: its own switch, on by
default, its own message, and a number of minutes without input after which the user counts as
away, 20 by default. Locked time is not idle, the unlock reminder owning that; a full-screen
application, a presentation, or a microphone or camera in use mean the user is there, though
nothing is typed.

Windows stamps the last keyboard or mouse input of the session (`GetLastInputInfo`) with its
tick count. Measured on 2026-11-26, sixty readings a second apart on Windows 10 19045: the
stamp is the 32 low bits of `GetTickCount64`, to the millisecond (a reading right after an
input gave a distance of 0 to 31 ms); it stands still between inputs while the distance grows
by 1000 ms a second (15 282 ms after 15 s); and the count equalled the wall-clock time since
the boot, 453 036 640 ms against 453 035 394 ms read 1.2 s earlier, on a machine that had not
slept since that boot. Whether the count runs through a sleep was therefore not measured.

Three questions had more than one reasonable answer, and the owner answered each on
2026-11-26: whether "not idle during full screen or a call" follows the two pause switches or
holds whatever they say; whether idle is still measured with the idle reminder switched off;
and what happens to a reminder already open at a return (ADR 0093).

## Decision

- A third reminder, the idle reminder: `ReminderSettings.IdleEnabled` (on), `IdleMinutes` (20,
  from 1 to 480, clamped) and `IdleMessage`, stored as the strings `IdleReminderEnabled`,
  `IdleMinutes` and `IdleMessage`: eleven values where ADR 0061 had eight. The coordinator has
  three sources of a reminder: an unlock, a due deadline, and a return from idle.
- Idle is the distance between two inputs on the system tick count. A Core seam,
  `ILastInputSource`, hands the coordinator the count and the stamp on every tick
  (`LastInputReading`, both as 64-bit milliseconds, the arithmetic of the 32-bit stamp in
  Core); `IdleReturnDetector`, a pure class, keeps the moment the user was last known to be
  there and, when a reading shows a new input, says how long the stretch it ended was. A
  stretch of `IdleMinutes` or more is a return from idle. The stretch starts anew at an
  unlock, at a save of the settings and at the start.
- The two pause switches say what is not idle: a reading of the activity monitor that gives a
  reason to hold a reminder back (`SuppressionPolicy`, each check only with its switch on)
  also starts the stretch anew. No reading is added for it: the readings ADR 0053 allows feed
  it, and with both switches off the monitor is still never read.
- With the idle reminder switched off, idle is still measured while the periodic reminder is
  on, and a return restarts the countdown (ADR 0093), as an unlock does with the unlock
  reminder off (ADR 0055).
- The one timer of ADR 0046 runs while the workstation is unlocked and either the schedule
  counts down or the idle reminder is on. With both off no timer runs.
- A lock stops the timer, so nothing is read behind it; an unlock is never a return from idle.
- A stamp that cannot be read, a call that failed or a stamp that cannot be placed on the
  count, is no input: `LastInputReading.NoInput` puts the last input at 0, the start of
  Windows, which is never newer than one already seen. The tick then sees nothing, and the
  stretch goes on.

## Alternatives rejected

- **A difference on the wall clock**, as the periodic deadline is (ADR 0046). The stamp is not
  on the wall clock; converting it would make a clock set forward by an hour read as an hour
  away.
- **Counting the timer's ticks without input.** A timer does not tick through a sleep, and a
  late tick would shorten the stretch; the rule of ADR 0046 against counting ticks holds here
  for the same reason.
- **Flagging "away" on the tick that sees the threshold passed, and a return on the next
  input.** A machine that sleeps before the threshold is never flagged, so the return after
  the sleep would be missed.
- **A keyboard and mouse hook.** It would run code of the application on every keystroke of
  the session, for what one call a second answers.
- **Not idle during full screen or a call whatever the switches say.** Windows reports a
  browser or an editor in full screen like a film; someone who works that way and switched
  the full-screen pause off would never get the idle reminder, and the monitor would be read
  with both switches off. The owner chose the switches.
- **Measuring nothing while the idle reminder is off.** The periodic reminder would again
  fall due the moment the user sits down. The owner chose to measure.
- **A failed read as an input now**, so that nobody is taken for away. It was written that
  way first, and the review of the branch on 2026-11-26 found it backwards: an input now,
  after a long silence, is exactly a return from idle, shown to an empty chair.
- **A second timer for idle.** One tick already runs every second; a second timer would be a
  second thing to stop at a lock.

## Consequences

- With the periodic reminder off and the idle reminder on, a timer now ticks every second and
  the activity monitor is read every 10 s, where nothing ran before; `Suppression` stays
  `None` then, so the tooltip is unchanged.
- A return is seen on a tick, so the reminder appears up to a second after the input, plus the
  show delay of ADR 0060.
- If the tick count does not run through a sleep, a sleep without a lock is left out of the
  stretch; if it does, it counts. Either is acceptable, and it is not known which holds.
- `GetLastInputInfo` knows the keyboard and the mouse of the session: a game controller is not
  input, and input another program injects is. Neither was measured.
- Guards: `IdleReturnDetectorTests`, `LastInputReadingTests`, the `R120_` to `R125_` tests of
  `ReminderCoordinatorTests` on a fake source, the idle tests of `ReminderSettingsStoreTests`.
  The adapter `WindowsLastInputSource` has no test (ADR 0042); `--detect` prints its reading.
