# Add one switch for all reminders

## Context

Today silence takes three checkboxes in Settings and a Save. The owner asked for one on/off switch
for all reminders: a checked item `Reminders enabled` in the tray menu, like `Run at Windows
startup`, and the same checkbox in the Settings window, where every other option is disabled while
it is off.

Owner's answers (2026-12-20), which the ADR records:

1. Switching off **closes** an open reminder and drops one still in its 600 ms delay.
2. The state is **saved** in the registry and survives a restart.
3. While off, the tooltip reads `Mindfulness Reminder X.Y.Z - reminders off`.

Assumptions (say so if one is wrong):

- The tray item acts at once. The Settings checkbox acts on `Save`, like the rest of the window.
- The three reminders' own switches, numbers and messages are kept while the switch is off and
  come back as they were.
- Switching on shows nothing by itself; it starts a whole interval and the measuring of idle anew.
- A tray click while Settings is open also sets the checkbox there, so a later `Save` does not undo
  it. Other unsaved edits in the window stay as typed and unsaved.
- When the registry refuses the write, nothing changes and a balloon says so (as R-046).
- Menu order: `Settings...`, `Reminders enabled`, `Run at Windows startup`, separator, `About`,
  `Exit`. In Settings the checkbox is first, with a separator under it.
- `--preview` and `--detect` ignore the switch.

## Requirements (new block "The switch for all reminders", drafted first)

- **R-130** `RemindersEnabled`, default on. Off: no reminder appears on an unlock, a return from
  idle or a deadline; nothing is counted, no timer runs, neither the last input nor the activity
  monitor is read on a tick; a reminder open or queued when it goes off is closed. The wait of a
  start behind a lock (R-123) still runs. On again: a whole interval from that moment. Example:
  30-minute interval, off at 10:10, on at 11:00: nothing in between, next reminder at 11:30.
- **R-131** The tray item `Reminders enabled`: ticked while on, read each time the menu opens. A
  click saves the settings in force with only this switch flipped, then applies them; a refused
  write changes nothing and shows the balloon `The settings could not be saved: Windows refused
  the change.`
- **R-132** (App only, so `accepted`) The checkbox at the top of Settings; unticked, everything
  under it is greyed and only `Save` and `Cancel` stay available; a tray click while the window is
  open sets it.

Amended rows: R-001 (five menu items), R-042 (layout, measured height), R-043 (nothing is refused
while the switch is off; a box that does not read is saved as its default), R-050 and R-051 (twelve
values, `RemindersEnabled`), R-060 (the tooltip), R-112 (two log lines), R-113 (summary and order),
R-125 (when the timer runs).

## Design

**Core** (`src/MindfulnessReminder.Core/`)

- `ReminderSettings`: `RemindersEnabled { get; init; } = true`, and the computed `PeriodicActive`,
  `UnlockActive`, `IdleActive` (the global switch AND the reminder's own).
- `IntervalSchedule.Restart` counts on `PeriodicActive`; `ReminderCoordinator.SyncTimer` watches on
  `IdleActive`.
- `ReminderCoordinator`: `HandleUnlock` returns after the resume when the switch is off; `HandleTick`
  does nothing when it is off, after the locked-start question; `ApplySettings` closes an open or
  queued reminder with the existing `IReminderPresenter.Close`.
- `RegistrySettingsStore`: value `RemindersEnabled`, read and written first. A registry from an older
  version lacks it and reads as on.
- `SettingsCommit.TryToggleReminders(store, current, apply, log)`: flips the one switch through the
  existing `TrySaveAndApply`, so the tray's rule is tested in Core.
- `TrayTooltip.Format`: an optional `remindersEnabled = true`; off wins over countdown and pause.
- `DecisionLog`: the summary starts with `reminders <on|off>, `; new lines `Unlock reminder skipped:
  all reminders switched off` and `Open reminder closed: all reminders switched off`.

**App** (`src/MindfulnessReminder.App/`)

- `TrayIconHost`: the item, refreshed on `Opening` from a `Func<bool>`, and an event for the click.
- `App.xaml.cs`: handles the click (toggle, balloon on refusal, update of an open Settings window)
  and passes the switch to the tooltip.
- `SettingsWindow.xaml` / `.xaml.cs`: the checkbox, and one panel around everything under it with
  `IsEnabled` bound to it. The rows' own greying keeps working inside it, and the theme already has
  disabled styles for every control used.

## Existing tests that change because their requirement changes

For your approval with this plan (the rule "No test edited to pass"), all in `DecisionLogTests.cs`:

- the `DefaultSummary` constant, the second literal in
  `R113_The_summary_reads_every_setting_in_one_line` and the literal in
  `R113_An_over_long_stored_message_is_reported_as_cut`: the summary gains `reminders on, `;
- `R113_Loading_an_empty_registry_names_every_value_that_fell_back`: twelve names.

`R062_The_longest_tooltip...` gains the new shape. Any other test that turns red is reported, not
edited.

## Steps

1. `git worktree add .claude/worktrees/Add-a-switch-for-all-reminders -b
   feature/Add-a-switch-for-all-reminders main`; save this plan as
   `docs/plans/2026-12-20-add-a-switch-for-all-reminders.md`.
2. The rows above in `docs/requirements.md`, the new ones as `draft`.
3. Failing tests, output pasted: `ReminderCoordinatorTests`, `IntervalScheduleTests`,
   `ReminderSettingsStoreTests`, `SettingsCommitTests`, `TrayTooltipTests`, `DecisionLogTests`.
4. ADR 0103, `accepted` 2026-12-20 on the approval of this plan; supersedes in part 0059 (the
   tooltip without a countdown) and 0092 (eleven values; when the timer runs).
5. Core, then App, with `scripts/verify.ps1 -SkipTests` green while editing.
6. Docs: design notes `settings-storage`, `tray-tooltip`, `two-reminders`, `periodic-reminder`,
   `idle-reminder`, `windows`, `code-map` and the index where they apply; `CLAUDE.md` (twelve
   values, the switch); `README.md`; `CHANGELOG.md` (Added); requirements to `implemented`.
7. Full gate, `scripts/check-design.ps1 -Since main`, `/wrap-up`: read the diff, commit on the
   branch. Then stop before the first code review, as your global rules say; the merge is proposed
   after it. A new feature seems to warrant a minor version bump, which is your call.

## Verification

- `dotnet test MindfulnessReminder.sln --filter "FullyQualifiedName~R13"`, then the full
  `scripts/verify.ps1` (about 25 s; no script changes, so no process tests).
- A throwaway program in the scratchpad opens the worktree build's Settings window, never `App`
  itself: it measures the new height (668 DIP before), takes pictures with the switch on and off,
  and checks that the content still scrolls while greyed and that `Save` works with the switch off.
- Only in a full tray start, so listed for you after the merge (**Exit**, `scripts/release.ps1
  -Build`, start the new copy): the tray item and its tick, off with a reminder open, the tooltip,
  a click while Settings is open, and the state after a restart.

## What deviated (2026-12-20, at wrap-up)

- In Settings the checkbox and its separator sit above the part that scrolls, not at the top of
  it as the plan's "first" could be read: on a small screen what greys the rest stays in view.
  R-042 says so.
- `HandleIdleReturn` was left asking `IdleEnabled`: only a tick reaches it, and a tick does nothing
  while the switch is off.
- No test outside the list above was edited, and none outside it turned red. The other `R113_`
  tests and `R051_A_number_too_large_for_an_integer_reads_as_the_default` failed until the code was
  written because they use the `DefaultSummary` constant.
- Measured with the throwaway program, which opened the window of the worktree build and the tray
  menu without `App`: 722 DIP, 751 with a refused Save; with the switch off every input greyed and
  `Save` and `Cancel` not; a blank message and an interval of 0 refused with the switch on and
  saved as defaults with it off; a tray click passed to the open window keeps what was typed;
  177 DIP to scroll at a height of 575, the wheel working with the switch on and off; the menu's
  five items and the tick; a reminder queued and closed at once never opens.
- Not looked at, a tray start being needed: the click on the real icon, an open reminder closing,
  the tooltip on hover, the balloon of a refused write, the state after a restart.

## Review of the branch (2026-12-20, before the merge)

One round over the whole diff found nothing above low. Three comment and documentation points were
fixed. One low finding was left in the code and written into ADR 0103: after a start that could not
read the registry, a tray click that can write it stores the defaults in force over the settings
kept there.
