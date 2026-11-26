# Remind me when I come back from idle

## Context

People who walk away without locking never see the unlock reminder. The owner asked for a third
reminder, "Remind me when I come back from idle": its own switch (on by default), its own message,
and a configurable number of idle minutes (default 20). Locked time is not idle (the unlock
reminder owns that), and full screen, a presentation or a live microphone/camera mean "not idle".

Separately: a return (unlock or idle) restarts the "Remind me while I work" countdown, and a
reminder already on screen is closed when the return's reminder appears, so two never show at once.

Owner's answers in this session (2026-11-26), which the ADRs record:

1. "Not idle" during full screen / mic / camera **follows the two pause switches** (reuses
   `SuppressionPolicy`; R-032 stays: both off, the monitor is never read).
2. With the idle reminder **switched off, idle is still measured** and a return still restarts the
   periodic countdown (as an unlock does with its reminder off, R-013). The minutes box stays
   editable then.
3. At a return, **any open reminder is replaced**, not only a periodic one.

Assumptions I made (say so if one is wrong):

- Idle minutes: 1 to 480, the bounds of the interval.
- A return that goes through an unlock is the unlock reminder's alone: with the unlock reminder
  off and the idle one on, nothing appears after an unlock.
- A return within the 2 s debounce of the last reminder shown replaces nothing: an open window is
  raised with its text (this is what absorbs the second `SessionUnlock` Windows can send).
- A return whose reminder a pause holds back is skipped, like an unlock (R-014), and an open
  window is then left as it is. Same when that return's reminder is switched off (R-013).
- A periodic reminder that falls due while the user is away still appears (today's behaviour) and
  is replaced at the return. The tray tooltip does not change.
- The reminder appears on the one-second tick that sees the first input, plus the 600 ms show
  delay: 0.6 to 1.6 s after the first key or mouse move.
- With the periodic and the idle reminder both off, nothing is measured and no timer runs.

## Design

**Measuring (ADR 0092).** `GetLastInputInfo` stamps the last keyboard/mouse input on the system
tick count. A new Core seam `ILastInputSource.Read()` returns `LastInputReading(NowMs,
LastInputMs)`, both 64-bit on that same clock; the 32-bit wrap arithmetic is a Core function so it
is tested. A pure `IdleReturnDetector` in Core keeps "present since" (the latest of: the previous
input, a reading of the activity monitor that gave a pause reason, the last unlock, the start) and,
when a reading shows a new input, returns the length of the stretch it ended. The stretch is the
**gap between two inputs on Windows' own clock**, not a count of ticks and not the wall clock, so a
sleep without a lock, a missed tick and a moved clock cannot stretch or fake it. No new registry
reads: "busy" is fed from the reads `Evaluate()` already makes (every 10 s, at due, per retry).

**Coordinator.** `HandleTick` reads the input source first (one syscall per tick), then asks the
detector; a stretch of at least `Settings.IdleThreshold` runs a new `HandleIdleReturn`, which
mirrors `HandleUnlock`: restart the countdown (`IntervalSchedule.Restart`), clear the hold and
`Suppression`, log `Back from idle after <N> min`, then the idle switch, the debounce, the pauses,
and the show. `HandleUnlock` resets the detector. Both returns share one "show the return's
reminder" path: within the debounce an open window is raised; otherwise, once the pauses allow it,
an open window is closed (`IReminderPresenter.Close()`, new) and the return's reminder shown.
`SyncTimer` runs the timer while unlocked and (periodic counting, or an input source exists and
the idle reminder is on). The input source is an optional constructor argument; `null` never sees
idle, so the ~100 existing coordinator tests are untouched by it. With the periodic reminder off,
the 10 s read feeds the detector but leaves `Suppression` at `None`, so R-060 holds.

**Settings.** `ReminderSettings` gains `IdleEnabled` (true), `IdleMinutes` (20, 1..480),
`IdleMessage` (`Ground yourself`), `IdleThreshold`, `IsIdleMinutesInRange`; `Normalize` clamps and
normalizes them. Registry values `IdleReminderEnabled`, `IdleMinutes`, `IdleMessage` (eleven
strings now), read after `PeriodicMessage`. `DecisionLog.Summary` becomes `periodic <on|off> every
<N> min, unlock <on|off>, idle <on|off> after <N> min, pause ..., retry <N> s, messages "<unlock>"
/ "<idle>" / "<periodic>"`; `ReminderKind.Idle`; new lines `Back from idle after <N> min`, `Idle
reminder shown: ...`, `Idle reminder skipped: switched off | one shown <N> s ago | <reason>`,
`Idle reminder: window already open, brought to front`, and `<Unlock|Idle> reminder shown in place
of the open one: <message>`.

**Settings window.** Between the unlock block and "Remind me while I work": checkbox `Remind me
when I come back from idle`; `After` N `minutes without keyboard or mouse`; hint `Between 1 and 480
minutes. Coming back also restarts the countdown below.`; a `Message` box greyed while the
checkbox is off. The minutes box is enabled while the idle or the periodic reminder is ticked
(set in code, as `RetryPanel` is) and refused on Save under the same condition.

**`--detect`** (single reading) gains a line `Last keyboard or mouse input: <N> s ago`, so the
adapter can be looked at from a worktree build without a tray start.

## Requirements (drafted first, status `draft`)

New block "The idle reminder" in `docs/requirements.md`:

- **R-120** What idle is: no input while unlocked, per `GetLastInputInfo`; the stretch and what
  starts it anew; threshold `IdleMinutes` 20, 1..480, clamped. Example: last key 10:00:00, mouse at
  10:25:10 is a return after 25 min; a film in full screen from 10:00 to 11:30 and Esc is none.
- **R-121** A return with `IdleEnabled` shows `IdleMessage`; debounce as R-011; a pause skips it.
- **R-122** Every return restarts the periodic countdown and clears a hold, idle reminder on or
  off. Example: 5 min left at 10:00, back at 10:25, 30 min interval: next due 10:55.
- **R-123** Locked time is never idle and an unlock is never an idle return. Example: no input
  from 10:00, auto-lock 10:15, unlock 11:00: the unlock reminder alone; a mouse move at 11:00:05
  shows nothing.
- **R-124** A return's reminder replaces an open or queued one; the debounce, pause and
  switched-off cases as assumed above.
- **R-125** When the timer runs; the tooltip unchanged.

Amended rows: R-012 (replaced, not raised, after the debounce), R-013, R-027, R-034, R-040, R-041,
R-042, R-043, R-050, R-051, R-052, R-080, R-112, R-113.

## Existing tests that change because their requirement changes

Listed for the owner's explicit approval (the rule "No test edited to pass"):

- `R012_An_unlock_while_a_reminder_is_open_raises_it_instead_of_opening_a_second` and
  `R112_An_unlock_while_a_window_is_open_logs_that_it_was_brought_to_front`
  (`ReminderCoordinatorTests.cs`): an unlock five minutes after a reminder now replaces it. Each
  is rewritten to the new R-012, and a new test keeps the raise inside the debounce.
- `DecisionLogTests.cs`: the `DefaultSummary` constant, the literal in
  `R113_The_summary_reads_every_setting_in_one_line`, and the eight names in
  `R113_Loading_an_empty_registry_names_every_value_that_fell_back` (eleven now).
- `FakePresenter` gets `Close()`. Any other existing test that turns red is reported, not edited.

## Steps

1. Worktree `git worktree add .claude/worktrees/Remind-when-back-from-idle -b
   claude/Remind-when-back-from-idle main`; save this plan as
   `docs/plans/2026-11-26-remind-when-back-from-idle.md`.
2. Measure (rule "Measured numbers"): a PowerShell `Add-Type` sample of `GetLastInputInfo` beside
   `Environment.TickCount64` for a minute, to confirm the two are one clock and what resets the
   stamp; paste the output. Whether the tick count runs through sleep cannot be measured without
   sleeping the machine: recorded as unmeasured in R-120 (either answer is harmless: sleep then
   counts as idle or does not).
3. `docs/requirements.md`: the rows above, `draft`.
4. Failing tests, output pasted: new `IdleReturnDetectorTests.cs` and `LastInputReadingTests.cs`;
   additions to `ReminderCoordinatorTests.cs` (a `FakeLastInputSource` advanced with the clock),
   `ReminderSettingsStoreTests.cs`, `DecisionLogTests.cs`, the settings tests; the rewrites above.
5. ADR 0092 (idle is the gap between two inputs on the system tick count; follows the pause
   switches; measured with the reminder off) and ADR 0093 (a return replaces the open reminder and
   restarts the countdown; amends the "keeps its text" of ADR 0056 in the way ADR 0024 allows),
   both `accepted` with today's date on the approval of this plan.
6. Core: `ILastInputSource.cs`, `LastInputReading.cs`, `IdleReturnDetector.cs` (new, GPL header,
   XML docs); `ReminderSettings.cs`, `RegistrySettingsStore.cs`, `DecisionLog.cs`,
   `IReminderPresenter.cs`, `ReminderCoordinator.cs`. `scripts/verify.ps1 -SkipTests` green while
   editing.
7. App: `WindowsLastInputSource.cs` (new, the one P/Invoke), `WpfReminderPresenter.Close()`,
   `App.xaml.cs` (wiring, the `--detect` line), `SettingsWindow.xaml` and `.xaml.cs`.
8. Docs: new `docs/design/idle-reminder.md` with its `Covers:` sentence; `two-reminders.md`,
   `periodic-reminder.md`, `pausing.md`, `settings-storage.md`, `windows.md`, `code-map.md`,
   `docs/design/README.md`; `CLAUDE.md` (three reminders, eleven values, the idle rule, "Read
   before touching"); `README.md` ("Using it" and a section in a user's words); `CHANGELOG.md`
   (Added: the idle reminder; Changed: a return replaces an open reminder); requirements to
   `implemented` (R-042 and R-080 stay `accepted`).
9. Full gate, `scripts/check-design.ps1 -Since main`, then `/wrap-up`: commit on the branch,
   propose the merge. A new feature seems to warrant a minor version bump; that is the owner's word.

## Verification

- `dotnet test MindfulnessReminder.sln --filter "FullyQualifiedName~R12"` for the new rows, then
  `scripts/verify.ps1` (about 25 s; no script changes, so no process tests).
- From the worktree build: `MindfulnessReminder.exe --detect` shows the new last-input line (wait a
  few seconds before pressing Enter in another window to see it grow); `--preview` still shows the
  reminder unchanged.
- Only in a full tray start, so listed for the owner after the merge (**Exit**,
  `scripts/release.ps1 -Build`, start `artifacts/<version>/MindfulnessReminder.exe`): the Settings
  window's new block in the dark theme and its greying; with the threshold at 1 minute, leave the
  machine untouched for a minute and move the mouse (the idle reminder, and `Back from idle after 1
  min` in `log.txt`); the same in a full-screen video (nothing); a periodic reminder left open,
  then a return (closed and replaced, never two); lock and unlock after idling (the unlock reminder
  alone).

## What deviated (2026-11-26, at wrap-up)

- Three existing tests turned red beyond those the plan names, and were put to the owner, who
  chose the rewrite for each: the expected text of
  `R113_An_over_long_stored_message_is_reported_as_cut` and of
  `R113_A_message_that_is_only_trimmed_adds_nothing` (the summary line, the same cause as the
  three named above), and `R035_An_unlock_forgets_that_a_reminder_was_being_held_back`, in
  which the call now ends before the unlock: an unlock reads the pauses before it replaces an
  open reminder, so a call still running is a reason read afresh, which
  `R124_An_unlock_skipped_for_a_call_leaves_the_open_reminder_as_it_is` covers.
- The amended rows are R-012, R-013, R-027, R-034, R-035, R-040, R-041, R-042, R-043, R-050,
  R-051, R-080, R-112 and R-113: R-035 was not in the plan's list, and R-052 needed no change.
- ADR 0092 also supersedes parts of ADR 0046 (when the timer runs), ADR 0049 (two sources) and
  ADR 0061 (eight values); ADR 0093 parts of ADR 0049 and ADR 0055 besides ADR 0056.
- `DecisionLog.UnlockSkippedOff`, `UnlockSkippedRecent` and `UnlockSkipped` became `SkippedOff`,
  `SkippedRecent` and `Skipped`, which take the reminder; the lines they render are unchanged.
- The measurement was sixty readings of `GetLastInputInfo` beside `GetTickCount64`. Not
  measured: the tick count through a sleep (none since the boot), a game controller, injected
  input.
- `--detect` was run from the worktree build and its dialog read: `Last keyboard or mouse
  input: 527 s ago`, the owner being away from the machine. `--preview` was not run: nothing
  of the reminder window changed.
- `.claude/skills/new-feature/SKILL.md` still says a requirement about a reminder names "which
  of the two it is (unlock or periodic)". It is a process file and was left for the owner.
- Not looked at, a tray start being needed: the Settings window's new block, `Close` followed
  by `Show` in `WpfReminderPresenter`, and the feature as a whole on a real desk.

## Review of the branch (2026-11-26, before the merge)

`/code-review main...claude/Remind-when-back-from-idle` reported six findings, four of them
important. The owner had them fixed on the branch; each fix started from its failing test,
except in the Settings window, which has none (ADR 0042) and was measured instead. They are
recorded here and not in `docs/reviews/`, which is for reviews of code already on `main` (ADR
0084).

- **An idle reminder followed the reminder the user had just closed.** Fixed: a reminder open
  at the previous tick and gone at the tick that sees the return has served it (R-124, ADR
  0093; `R124_A_return_whose_input_closed_the_open_reminder_shows_nothing_more`).
- **The Settings window could be taller than the screen.** Measured: 668 DIP, 494 in 1.5.1.
  Fixed: `MaxHeight` is the work area and what is above the buttons scrolls, with a dark scroll
  bar (R-042). Measured again with the height limited to 575 DIP.
- **The key that locks could be read as a return from idle.** Fixed: a lock within the
  debounce of an idle reminder closes it (R-123, ADR 0093; the `R123_A_lock_...` tests). The
  order of the events on a real machine was not observed.
- **A failed read of the last input was an input now, so a return.** Fixed: it is no input
  (`LastInputReading.NoInput`, R-120, ADR 0092). `InputNow` is gone, and a stamp ahead of the
  count is `NoInput` as well, which changed two of this branch's own tests in
  `LastInputReadingTests`. `--detect` says `not known` for such a reading (R-080).
- **Save read the idle minutes after the three messages.** Fixed: the boxes are read from the
  top down (R-043), which also puts the interval before the periodic message.
- **600 ms with no window when a return replaces a reminder.** Left as it is, for the owner to
  look at in the tray copy.

Still not looked at, a tray start being needed: everything the list above this section names,
the scroll bar under the mouse, and the Settings window on a screen it does not fit.

A second review, of the fixes alone (`bed6758..fdeeab4`), found nothing important and four
minor points. Two were fixed: a refused Save now scrolls the box it names into view when that
box had the focus already (reproduced and measured in the throwaway program), and the
scrolling part of Settings can be dragged by touch (`PanningMode`, not tried on a touch
screen). Two were left, at the owner's word: the height limit comes from the primary monitor
whichever monitor the window opens on, and a run of failed reads of the last input longer than
the idle minutes, while the user works, would end in a false return.
