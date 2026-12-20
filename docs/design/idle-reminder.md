# The idle reminder, and what a return does

> Written on 2026-11-26 with the feature (ADR 0092, ADR 0093). **Covers:**
> `src/MindfulnessReminder.Core/IdleReturnDetector.cs`,
> `src/MindfulnessReminder.Core/LastInputReading.cs`,
> `src/MindfulnessReminder.Core/ILastInputSource.cs`,
> `src/MindfulnessReminder.App/WindowsLastInputSource.cs`,
> `src/MindfulnessReminder.Core/ReminderCoordinator.cs`,
> `src/MindfulnessReminder.Core/IReminderPresenter.cs`,
> `src/MindfulnessReminder.App/WpfReminderPresenter.cs`. A change to the code this describes means
> this note is updated in the same task, or deleted with the decision it explains.

## What is measured

The unlock reminder is seen only by someone who locks. The idle reminder is for the others: it
appears at the first key or mouse move after `IdleMinutes` (20) without any, the workstation
unlocked the whole time.

Three parts, in the order the data passes through them:

- `WindowsLastInputSource` (App) calls `GetLastInputInfo` and then reads
  `Environment.TickCount64`. **The stamp first, the count after it**: an input that lands
  between the two calls is then stamped before the count. It decides nothing.
- `LastInputReading.FromTickCounts` (Core) puts the 32-bit stamp on the 64-bit count. The
  stamp is the 32 low bits of the count at the input and starts over every 49.7 days, so the
  distance is taken in 32 bits, where the wrap cancels out. A distance of half the range or
  more is not a wait but a stamp that cannot be placed, and reads as `NoInput`: a reading whose
  last input is 0, the start of Windows. So does a call that failed. No stamp a detector has
  seen is older than 0, so such a reading is never a new input: it is no return, and it does
  not end the stretch. An input "now" would be the opposite, since after a long silence that
  is what a return looks like (`R120_A_stamp_that_cannot_be_read_is_not_a_return_from_idle`).
  `HasInput` tells the two kinds apart for `--detect`, which prints `not known`.
- `IdleReturnDetector` (Core) keeps two numbers: the stamp of the newest input it has seen, and
  "present since", the moment the user was last known to be there. `Observe` returns nothing
  while the stamp does not move; when it moves, it returns the distance from "present since"
  to the new stamp, and the stretch starts anew at that stamp.

**The stretch is a distance between two stamps on Windows' own clock.** It is not a count of
the timer's ticks, which stop in a sleep and can come late, and not a difference on the wall
clock, which can be set: `R120_A_clock_set_forward_is_not_time_away` and
`R120_Ticks_during_the_stretch_change_nothing` pin both. This is the same reasoning that puts
the periodic deadline on the wall clock and not in a tick counter (`periodic-reminder.md`);
only the clock differs, because the stamp is not on the wall clock.

"Present since" moves forward on four occasions besides an input:

- `Start`, `HandleUnlock` and `ApplySettings` call `Reset` with a fresh reading. The reset
  also records the stamp it found, so the keys pressed at the lock screen are not reported by
  the first tick after the unlock (`R123_Input_made_at_the_lock_screen_is_not_a_return_from_idle`).
  A `Start` behind a lock reads nothing and leaves the reset to the unlock, heard or found
  (`ResumeFromLock`; `periodic-reminder.md`, ADR 0094).
- `Evaluate`, the one place the activity monitor is read, calls `MarkPresent` when the reading
  gives a reason to hold a reminder back. A call or a film in full screen therefore keeps the
  user "there" with no input, at the pace the monitor is read anyway (every 10 s, at a due
  deadline, per retry: `pausing.md`). **No reading is added for idle**, and because the reason
  comes from `SuppressionPolicy`, each of the two pause switches says whether its signal
  counts: with both off the monitor is not read and only input counts (ADR 0092).

The moment handed to `MarkPresent` is `_inputNow`, the tick count of the last reading of the
input source. It is at most one tick old, and it has to be on the tick count, not on `IClock`.

## The tick

Behind a lock `HandleTick` reads no input; after a start behind a lock it asks only whether
the workstation is still locked (`periodic-reminder.md`). Otherwise it reads the input source
first, once, and only then looks at the deadline. A
stretch of `Settings.IdleThreshold` or more runs `HandleIdleReturn` and ends the tick there:
the return has restarted the countdown, so a reminder due on the same tick is not shown beside
the return's (`R125_A_return_and_a_due_reminder_on_one_tick_show_the_return_alone`).

`SyncTimer` runs the timer while the countdown runs, or while an input source was given, the
idle reminder is on and the workstation is not locked; and after a start behind a lock, until
its unlock (`periodic-reminder.md`). With the periodic reminder off and the
idle one on, the timer therefore ticks for idle alone; `RefreshSuppression` still reads the
monitor every 10 s then, for `MarkPresent`, and puts `Suppression` back to `None`, since
nothing is held back and the tooltip must keep to the banner. With the idle reminder off and
the periodic one on, the same ticks still measure idle, for the restart below. With both off,
or with all reminders switched off (`two-reminders.md`, ADR 0103), no timer runs. The stretch
does not carry over that silence: `ApplySettings` resets the detector, so the first key after
switching back on is not a return from it.

The input source is an optional constructor argument. Without one the coordinator never sees a
return and the timer follows the countdown alone, which is what every test written before this
feature relies on.

## What a return does

An unlock and a return from idle are both a return: the user is back. `HandleUnlock` and
`HandleIdleReturn` have the same shape:

1. The countdown gets a whole interval (`Resume` after a lock, `Restart` otherwise), and the
   hold the log was tracking is forgotten. This happens whatever follows, the reminder's own
   switch included: it is why the periodic reminder does not appear a minute after the user
   sat down.
2. The switch of the return's own reminder. Off: a log line, and nothing else is touched.
3. `ShowReturnReminder`, shared by both:
   - within the debounce of the last reminder shown, nothing new: an open window is raised
     with its text. **This comes first** because it is what absorbs the second unlock event
     Windows can raise for one unlock, which finds the window the first one queued;
   - then, for a return from idle, whether its own input closed the open reminder.
     `HandleTick` compares `IsShowing` with what the previous tick left in
     `_showingAtLastTick`: a window there a second ago and gone now was closed by whoever is
     at the keyboard, most often with the Esc or the click that is the return. That reminder
     has met them, so nothing more is shown, and the monitor is not read;
   - then the pauses, read once. Held back means skipped, never postponed, and **an open
     window is left as it is**: closing it before asking would leave a call with no window, or
     with a new one taking the focus;
   - then the window. A reminder left open, whichever it is, is closed with
     `IReminderPresenter.Close` and the return's is shown; otherwise it is just shown.

A periodic reminder that falls due over an open window still raises it and leaves it its text
(`two-reminders.md`). Only a return replaces.

`WpfReminderPresenter.Close` drops a queued show and closes an open window, forgetting the
window before it calls `Window.Close` so that `IsShowing` is false when it returns. The
`Show` that follows queues a new window behind the usual 600 ms, so for that long there is
none. It runs only in a tray start.

A lock can follow a return from idle at once, because the input was the Win+L itself and a
tick fell between the key and the lock. `ShowReturnReminder` keeps the moment an idle reminder
was shown in `_idleShownAt`, and `HandleLock` closes that reminder when the lock comes within
the debounce of it, clearing `_lastShownAt` so that the unlock reminder is not skipped as one
shown two seconds after another. `_showingAtLastTick` is cleared at a lock too: no tick runs
behind it. How long Windows takes to raise the lock was not measured.

A hold can meet a return in one case only: a retry gap longer than the idle minutes. The call
ends between two looks and the user comes back before the next
(`R122_A_return_ends_a_hold`).

## What was measured, and what was not

On 2026-11-26, sixty readings a second apart on Windows 10 19045: the stamp is the 32 low bits
of `GetTickCount64` to the millisecond, it stands still between inputs, and the distance grows
by 1000 ms a second. Not measured: whether the tick count runs through a sleep (the machine
had not slept since its boot), what a game controller or injected input does to the stamp,
and anything of the tray copy, which a worktree build must not start. `--detect` prints the
adapter's reading, `Last keyboard or mouse input: N s ago`, which is how the one Windows call
was looked at.
