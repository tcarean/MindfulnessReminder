# Two reminders, two switches, two messages

> Moved unchanged on 2026-10-09 (ADR 0035) from `CLAUDE.md`, "Two reminders, two switches, two
> messages". Where a paragraph became a decision record, its number is given after it. **Covers:**
> `src/MindfulnessReminder.Core/ReminderSettings.cs`,
> `src/MindfulnessReminder.Core/ReminderCoordinator.cs`,
> `src/MindfulnessReminder.Core/IReminderPresenter.cs`,
> `src/MindfulnessReminder.App/WpfReminderPresenter.cs`,
> `src/MindfulnessReminder.Core/RegistrySettingsStore.cs`,
> `src/MindfulnessReminder.App/SettingsWindow.xaml`,
> `src/MindfulnessReminder.App/SettingsWindow.xaml.cs`,
> `src/MindfulnessReminder.App/BreakWindow.xaml`, `src/MindfulnessReminder.App/BreakWindow.xaml.cs`,
> `src/MindfulnessReminder.App/App.xaml.cs`. A change to the code this describes means this note is
> updated in the same task, or deleted with the decision it explains.

## Two reminders, two switches, two messages

A third reminder, on the return from idle, was added on 2026-11-26 with a switch
(`IdleEnabled`), a number of minutes (`IdleMinutes`) and a message (`IdleMessage`) of its own;
`idle-reminder.md` describes it, and what follows holds for it as for the other two unless it
says otherwise.

Added in 1.4.0. The unlock reminder got its own switch, and each reminder got its own
message. `UnlockEnabled`, `UnlockMessage` and `PeriodicMessage` on `ReminderSettings`, all
init-only, all with the old behaviour as their default.

**The two are independent, and the tests say so from both sides.**
`R027_Switching_the_periodic_reminder_off_leaves_the_unlock_reminder_alone` and
`R013_Switching_the_unlock_reminder_off_shows_nothing_on_unlock`. Nothing about one switch is
allowed to read the other.

**The unlock gate sits AFTER the schedule restart and BEFORE everything else** in
`HandleUnlock`. The restart belongs to the periodic reminder -- with the unlock reminder off,
a lock of three hours is still followed by a whole interval, not by a deadline set before the
lock. Everything below the gate is the unlock reminder acting, in `ShowReturnReminder`, which
the return from idle shares: the debounce, the activity read, and the window, shown in place of
a reminder left open (`idle-reminder.md`, ADR 0093). With the switch off none of it runs, and
in particular the registry is not walked to decide whether a reminder that is not going to
appear would have been held back.

See ADR 0055 for this paragraph and the two above it.

**One switch is over all of them.** `RemindersEnabled`, added on 2026-12-20, is the tray menu's
`Reminders enabled` and the first checkbox in Settings. It does not touch the reminders' own
switches, so switching it back on restores exactly what was there. `PeriodicActive`,
`UnlockActive` and `IdleActive` are the two switches of a reminder taken together, and they are
what decides whether something runs: `IntervalSchedule.Restart` asks the first, the unlock gate
the second, `SyncTimer` the third. `PeriodicEnabled`, `UnlockEnabled` and `IdleEnabled` alone
are what is stored, shown in Settings and written in the log's summary. `HandleIdleReturn` still
asks `IdleEnabled`: it is reached only from a tick, and `HandleTick` does nothing while the
switch for all is off.

`ApplySettings` closes the open or queued reminder when the switch is off, whichever reminder it
is. No other save closes a window: switching off the reminder that is on screen leaves it there.

See ADR 0103.

Every way out of `HandleUnlock` leaves a line in the decision log, after the `Workstation
unlocked` line itself: skipped because the switch is off, or the one for all reminders (two
different lines), raised because a window is open
within the debounce, skipped within the debounce (with how long ago the last one was shown),
skipped for a pause (with the reason), shown (with the message), or shown in place of the open
one. So an unlock that showed nothing can be explained from the file (ADR 0073). A return from
idle writes `Back from idle after <N> min` and then the same lines, as `Idle reminder ...`.

**The coordinator picks the text, the presenter draws it.** `IReminderPresenter.Show` takes
the message, because the coordinator is the one thing that knows which reminder this is.
`BringToFront` takes nothing: a window already open -- or already in its 600 ms queue --
keeps the text it opened with rather than having it swapped under the user's eyes when the
periodic reminder falls due over it. A return does not swap the text either: after the
debounce it closes the open window and shows its own (`Close`, then `Show`).

See ADR 0056 and ADR 0093.

**Messages are normalized like numbers are clamped.** `NormalizeMessage` turns line breaks
and tabs into spaces, trims, reads nothing at all as `DefaultMessage`, and cuts at
`MaxMessageLength` (50). The 50 are UTF-16 units, as the `TextBox` counts them, so a cut
can fall between the two units of a character that takes two. After the cut, and also when
there was none, the last unit is looked at: a high surrogate there is the first half of
such a character, and it is dropped, and the look repeated, since a hand-written value
can have another half before it (ADR 0088). It is asked whatever the length because the
version that cut through a pair could save the result, 50 units that no cut touches again.
Only the end is guarded: a stored message with half a pair in its middle is passed on as it
is. The registry goes through it without telling the user, a blank or over-long stored message
being named only in the log (`docs/design/settings-storage.md`); the dialog refuses a blank
message with `IsMessageAcceptable` instead, but only for a reminder that is switched on --
the same rule the numbers follow, for the same reason. The `TextBox` `MaxLength` reads the
constant through `x:Static`, so the box and the clamp cannot drift apart.

See ADR 0057.

**The window stays a fixed size, and the text scales down to fit.** 50 characters can wrap
to three lines at 30 px, one more than fits above the Close button; a `Viewbox` with
`StretchDirection="DownOnly"` shrinks such a message and leaves every shorter one, the
default included, drawn exactly as before. Growing the window instead would have meant
placing it after layout rather than in `OnSourceInitialized`. The `TextBlock` inside the
`Viewbox` has an explicit `Width`; without it a `Viewbox` measures its child with unlimited
space and nothing wraps. The row the `Viewbox` sits in is what the window leaves after the
dot, the button and the margins: 82 px, where two lines need 79.6, so two lines are at full
size. The `Close` button's border is always 2 thick and only its colour follows the focus;
a border that came and went with the focus changed the button's height, the row's with it,
and so the size of a scaled message.

See ADR 0058 and ADR 0091.

`--preview "some text"` shows a message without saving it, through the same normalization
the saved one gets. It is the way to see what a candidate message looks like at the cap.
Which argument is the text is Core's to say (`CommandLineSwitches.TryGetPreviewText`), so
that a test reaches it: the first one after the switch that is not a switch of the
application's own, nor the number of seconds of a bare `--detect`: the next argument after
it that is not a switch, as `TryGetDetectDuration` reads it, wherever that `--detect`
stands, before `--preview` as well. A switch is passed over, not read as "no text", because
ignoring `--restarted` (R-102) means the command line reads as it would without it:
`--preview --restarted "Breathe"` shows `Breathe`. The one call answers both whether the
switch was given and what its text is, so `App.PreviewMessage` only normalizes the answer.

See ADR 0057.
