# The periodic reminder: one timer, one deadline on the wall clock

> Moved unchanged on 2026-10-09 (ADR 0035) from `CLAUDE.md`, "The periodic reminder". Where a
> paragraph became a decision record, its number is given after it. **Covers:**
> `src/MindfulnessReminder.Core/ReminderCoordinator.cs`,
> `src/MindfulnessReminder.Core/IntervalSchedule.cs`,
> `src/MindfulnessReminder.Core/IPeriodicTimer.cs`, `src/MindfulnessReminder.Core/IClock.cs`,
> `src/MindfulnessReminder.Core/ISessionMonitor.cs`,
> `src/MindfulnessReminder.App/SystemEventsSessionMonitor.cs`,
> `src/MindfulnessReminder.App/WindowsSessionLock.cs`,
> `src/MindfulnessReminder.App/DispatcherPeriodicTimer.cs`. A change to the code this describes
> means this note is updated in the same task, or deleted with the decision it explains.

## The periodic reminder

Added in 1.1.0. The shape of it is more considered than the feature looks, and the four
decisions below are load-bearing.

**One timer, ticking every second, driving a deadline.** `IPeriodicTimer` is *not* armed for
the reminder interval. It ticks at `ReminderCoordinator.DefaultTickInterval` (1 s) and
`IntervalSchedule` holds a deadline that each tick is compared against. Two things need that
tick — deciding whether the interval has elapsed, and redrawing the tooltip countdown — and
a one-shot timer armed for the interval would have needed a second timer beside it. The
requirement was explicitly for one timer.

See ADR 0046.

**The deadline is on the wall clock, never a count of elapsed ticks.** A `DispatcherTimer`
does not tick while the machine sleeps, so accumulating ticks would silently stretch a
30-minute interval by however long the lid was shut. Comparing against `IClock.UtcNow`
instead means a reminder that came due during sleep fires on the first tick after waking,
which is the wanted behaviour. Do not "fix" this into a stopwatch.

See ADR 0047.

**A lock suspends the schedule; an unlock restarts it in full.** `ISessionMonitor` raises
`Locked` for this and nothing else — no reminder is ever shown on lock. Without the suspend,
the deadline would pass behind the lock screen, the window would be created where nobody can
see it, and it would then already be open when the unlock reminder tried to appear, so the
coordinator would raise it instead of showing one. `Resume` grants the whole interval afresh
regardless of how long the lock lasted, which is the requirement, and is why no time is
carried across a lock.

See ADR 0048; `ISessionMonitor` and its `Locked` event are ADR 0063.

**A lock that was there before the start is asked about, not heard.** The two events report
changes, and a copy that Windows starts in a session it signed in and locked by itself gets no
`Locked` for it. `Start` therefore reads `ISessionMonitor.LockState` once, after the monitor is
started, so that an unlock between the two is still heard; when the answer is `Locked`, `Start`
suspends the schedule as `HandleLock` does, writes `Workstation locked at the start` and leaves
the rest to the unlock. `SystemEventsSessionMonitor` passes the question on to
`WindowsSessionLock`, the one call to `WTSQuerySessionInformationW`, which reads the lock flag
out of the answer by its offset. The answer has three values, not two: `Locked`, `Unlocked`, and
`Unknown` for a call that failed or cannot be made, an answer it cannot read and a state
Windows does not know. `Unknown` is never a lock at a start and never an unlock afterwards.

**That unlock is not taken on trust.** Windows reports no unlock at a sign-in, and what it
reports for a copy started behind a lock was not measured where it matters. So `Start` also
sets `_startedLocked`, which keeps the timer running whatever the switches (`SyncTimer`), and
`HandleTick`, which reads and shows nothing while the schedule is suspended, calls
`AskAfterLockedStart` there: every `DefaultLockedStartRefresh` (10 s, on the wall clock through
`IsWithin`, like the idle reading of the activity monitor) it asks again. The question is a
call into another process, 2 to 30 ms when measured, which is why it is not asked on every
tick. When the answer is `Unlocked`, and only then, `ResumeFromLock` does what an unlock does
to the countdown and to the measuring of idle, writes `Workstation found unlocked` and shows
nothing. A yes or no was tried first, with "no" for everything that is not a lock, and one
failed call in a long lock would have resumed behind it
(`R123_After_a_start_behind_a_lock_an_answer_that_cannot_tell_is_not_an_unlock`);
`HandleUnlock` goes through the same function with its own line, and then on to its reminder.
An unlock or a lock that is heard clears `_startedLocked`, and the asking ends with it: a lock
heard then is the lock of the start, so `HandleLock` writes no second line, and `SyncTimer`
stops the timer as after any lock. After a lock that was heard a tick does nothing at all
(`R123_A_tick_behind_a_lock_reads_nothing_and_shows_nothing`).

See ADR 0094.

**The clock can move backwards.** An NTP correction or a hand-set clock would otherwise
postpone the reminder by however far it jumped. `TryConsumeDue` notices a deadline further
out than a whole interval could put it (the span it was armed with, since 89de6c8: ADR 0047)
and starts over. A jump smaller than the time gone since the deadline was armed leaves the
deadline within that span, looks like a wait, and postpones the reminder by as much as the
clock went back: the wall clock alone cannot tell the two apart (R-025). The other direction
needs no guard and must not get one — see the sleep case above.

The coordinator keeps four times of its own: the last reminder shown (`_lastShownAt`, for the
debounce of a return), the last reading of the activity monitor (`_lastActivityReadAt`, for
the idle refresh), the last idle reminder shown (`_idleShownAt`, for the lock that closes it)
and the last question of a start behind a lock (`_lockAskedAt`). It compares each with the
clock through one function, `IsWithin`: a stamp ahead of the clock is stale, not fresh. Subtracting alone would give a negative age after the
clock moved back, which is below any window, so every unlock would be skipped as a duplicate
and no idle reading taken until the clock caught up with the stamp
(`R011_An_unlock_after_the_clock_moved_back_shows_the_reminder_again`,
`R034_The_tooltip_follows_a_call_after_the_clock_moved_back`,
`R123_After_a_start_behind_a_lock_the_question_is_asked_again_after_the_clock_moved_back`).

See ADR 0047.

Two smaller rules that are easy to break:

- `HandleUnlock` restarts the schedule **before** the unlock reminder's switch, the debounce
  and the pauses. Those decide whether a *window* appears; the schedule is not theirs to skip.
  `HandleIdleReturn` does the same for a return from idle (`idle-reminder.md`).
- The timer does not run for the countdown alone any more: with the periodic reminder off it
  ticks while the idle reminder is on, and after a start behind a lock it ticks whatever the
  switches (`SyncTimer`). Every tick outside a lock, whoever it runs for, reads the last input
  before it looks at the deadline; a tick behind a lock reads none and raises no
  `CountdownChanged`. With all reminders switched off (`RemindersEnabled`, ADR 0103) it stops
  for both, and a tick that comes all the same does nothing; only the wait of a start behind a
  lock still runs it.
- `TryConsumeDue` re-arms as it returns true, so a due reminder that cannot be shown (one is
  already on screen) still leaves a sane schedule instead of a deadline stuck in the past
  that fires on every subsequent tick.

See ADR 0048.

Settings are applied by `ApplySettings`, which **restarts the countdown from zero**. Keeping
the elapsed time would mean changing 30 minutes to 10 with 25 gone either fires immediately
or leaves the tooltip showing a number the new setting cannot explain.

See ADR 0048.

Each of these decisions also goes to the decision log, through the `IDecisionLog` the
coordinator is given: a lock, an unlock, a reminder shown or raised, settings applied. The tick
itself never writes a line; `code-map.md` says how the lines are composed (ADR 0073).
