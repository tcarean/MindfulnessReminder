# 0103. One switch over the three reminders, in the tray menu and in Settings: it is stored, keeps the other settings, and closes the open reminder

Date: 2026-12-20
Status: accepted 2026-12-20
Supersedes: 0059 in part (the banner alone without a countdown); 0092 in part (eleven values, the timer while the idle reminder is on)

## Context

Each of the three reminders has a switch of its own (ADR 0055, ADR 0092), so quiet took three
checkboxes in Settings and a Save, and the way back needed the user to remember which of the
three had been on. On 2026-12-20 the owner asked for one on/off switch for all of them: a checked
item `Reminders enabled` in the tray menu, like `Run at Windows startup`, and the same checkbox in
the Settings window, where every other option is disabled while it is off.

Three questions had more than one reasonable answer, and the owner answered each that day: what
becomes of a reminder that is open when the switch goes off (it is closed); whether the state
survives a restart of the application (it does); and what the tooltip says meanwhile (`reminders
off`).

## Decision

- `ReminderSettings.RemindersEnabled`, on by default, stored as the string `RemindersEnabled`:
  twelve values where ADR 0092 had eleven. A registry without it reads as on, so an upgrade
  silences nobody.
- A reminder runs when both that switch and its own are on: `PeriodicActive`, `UnlockActive` and
  `IdleActive` on the settings say so, and the schedule, the timer and the unlock gate ask them.
  The three switches, the numbers and the messages are not touched by it, and the three stay
  independent of each other (ADR 0055).
- While it is off the one timer does not run, the idle reminder's own switch on or not, and
  nothing is counted or measured. The exception of ADR 0094, the wait of a start behind a lock,
  stays: it has to learn that the lock is over whatever the switches say.
- Switching it off closes a reminder that is open and drops one waiting out its show delay.
  Switching off a single reminder still leaves an open window alone.
- The tray item acts at once, through `SettingsCommit.TryToggleReminders`: the settings in force
  with the one switch flipped, written and then applied as a Save is (ADR 0085). A write the
  registry refuses changes nothing and is told in a balloon. The checkbox in Settings acts on
  Save, like everything in that window.
- A tray click while Settings is open sets the checkbox there too and leaves the other boxes as
  they were typed.
- The tooltip reads `<banner> - reminders off` while the switch is off, before any other text.

## Alternatives rejected

- **A click that unticks the three switches, and one that ticks them.** The second click could not
  know which of the three had been on, and would switch on one the user had chosen not to have.
- **A state of the running copy alone, on again at the next start.** The owner chose the stored
  one: a checkbox in Settings that forgot itself would be the only one there that does. The
  tooltip is what keeps a forgotten switch from going unnoticed.
- **Leaving the open reminder on screen.** It is the one thing the user who wants quiet is looking
  at, and a queued one would open half a second after the click.
- **The banner alone in the tooltip.** It is also what a locked workstation and a periodic reminder
  switched off give, so nothing would tell a silenced application from one that is waiting.
- **The tray click saving what is typed in an open Settings window.** It would store edits the user
  has not asked to keep, some of which may not read (R-043).
- **The tray click leaving an open Settings window as it was.** The next Save there would put the
  old state back without a word.

## Consequences

- A new kind of reminder needs an `...Active` property beside its switch, and whatever shows it
  asks that property.
- The log tells the two reasons for a silent unlock apart: `Unlock reminder skipped: switched off`
  and `Unlock reminder skipped: all reminders switched off`. The settings lines start with
  `reminders <on|off>`.
- A tray click writes all twelve values, not one, so a value edited by hand in the registry since
  the start is overwritten by a click as it is by a Save. So are the stored settings when the
  registry refused to be read at the start, which puts the defaults in force (R-051), and can be
  written by the time of the click; unlike a Save, the click does not show the values first.
- Guards: the `R130_` tests of `ReminderCoordinatorTests`, `IntervalScheduleTests` and
  `ReminderSettingsStoreTests`; the `R131_` tests of `SettingsCommitTests`; the `R060_` tests of
  `TrayTooltipTests`. The menu item, the balloon and the Settings window (R-132): none by test
  (ADR 0042); a tray start shows them.
