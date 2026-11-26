# Apply the owner's answers to Q2 to Q9 of the first review, and measure U4

## Context

`docs/reviews/2026-11-13-application-code-review.md` left eight questions for the owner (Q2 to
Q9), each with a recommendation, and six unverified claims (U1 to U6). On 2026-11-26 the owner
answered all eight with "the recommendation" and asked for U4 to be measured. Four answers
change behaviour (Q3, Q5, Q7, Q8), two only reword a requirement row (Q2, Q4), two change
nothing (Q6, Q9). U4 is a measurement, not a fix.

Branch `claude/Apply-the-answers-to-the-review-questions-and-measure-U4`, in the worktree
`.claude/worktrees/Apply-the-answers-to-the-review-questions-and-measure-U4`. This plan is
saved there as `docs/plans/2026-11-26-apply-the-answers-to-the-review-questions.md`. One small
commit per question, each with the gate green.

## The answers, one by one

Each follows the rule "Requirements first": the row in `docs/requirements.md`, then the test,
shown red, then the code.

### Q2. R-025 promises what its example shows (row only)

- `docs/requirements.md` R-025: the first sentence becomes "A clock moved backwards by more
  than the time gone since the deadline was armed does not postpone the reminder", and the row
  gains: a smaller jump cannot be told from a wait and postpones the reminder by as much.
  Example added: a 30-minute interval armed at 09:30, the clock set back from 09:50 to 09:35:
  the reminder still comes at 10:00 on the clock.
- `docs/design/periodic-reminder.md` ("The clock can move backwards"): the same limit, one
  sentence. No code, no test: `R025_...` tests already pin the guard as it is.

### Q3. R-112: the citation, and a line when a jump restarts the countdown

- R-112: "(R-012, R-025)" becomes "(R-012, R-023)". The clause "a clock moved back (R-025)
  ends a hold without a line of its own" is replaced: a clock moved back writes
  `Clock moved back: countdown restarted`, on the tick that notices it, during a hold or not,
  and ends a hold. Nothing is written while nothing is counted (periodic reminder off, or
  locked), since no jump is looked for then.
- Tests, in `ReminderCoordinatorTests`:
  `R112_A_clock_moved_back_logs_that_the_countdown_restarted` (start, +1 s tick, clock back one
  hour, tick: exactly that one line) and
  `R112_A_clock_moved_back_during_a_hold_logs_the_restart_after_the_hold` (the two lines in
  order). The existing `R112_A_clock_moved_back_during_a_hold_ends_the_hold_in_the_log` clears
  the log after the jump tick, so it stays as it is.
- Code: `DecisionLog.ClockMovedBack()` in `src/MindfulnessReminder.Core/DecisionLog.cs`;
  `ReminderCoordinator.HandleTick`, the `JumpRestartedCountdown` branch, writes it beside
  `ClearHold()`.
- `docs/design/pausing.md` line 73 area: mention the line.

### Q4. R-051: a number that does not fit is one that does not parse (row and a pinning test)

- R-051: "a number that does not parse" gains "(one too large for a 32-bit integer included)",
  with the example `99999999999` reads as 30 while `99999` reads as 480.
- New test `R051_A_number_too_large_for_an_integer_reads_as_the_default` in
  `ReminderSettingsStoreTests`, with the log suffix `defaults used for PeriodicIntervalMinutes`.
  It passes at once: the code stays. Said so in the commit.

### Q5. A blank or over-long stored message is named in the `Settings loaded` line

- R-113 and R-051: a stored message that is blank (it reads as the default text without
  saying it) joins the `defaults used for` list, in reading order; an over-long one adds
  `; cut <name> <length read> -> <length kept>` after the clamps, lengths in UTF-16 units
  after trimming. A message only trimmed, or stored as the default text, adds nothing.
  Example: `...; cut UnlockMessage 70 -> 50`.
- Tests, in `DecisionLogTests`: `R113_A_blank_stored_message_is_named_among_the_defaults`,
  `R113_An_over_long_stored_message_is_reported_as_cut`,
  `R113_A_message_that_is_only_trimmed_adds_nothing`.
- Code, `src/MindfulnessReminder.Core/RegistrySettingsStore.cs`: `ReadText` adds the name to
  `fallbacks` when `ReminderSettings.NormalizeMessage(text)` is the default and the trimmed
  text is not; `Read` builds a `cuts` list beside `clamps` (`AddCut`, when the trimmed length
  is above `MaxMessageLength`). `DecisionLog.SettingsLoaded` gets a `cuts` parameter (its two
  callers are both in this file).
- `docs/design/settings-storage.md`: one sentence.

### Q6. A message of invisible characters: nothing changes

Recorded in the ADR and the review file only.

### Q7. The restart balloon says who restarted it

- R-102: the balloon becomes
  `Restarted by Windows. If an error caused it, the details are in the Windows Application log.`
- Code: the string in `src/MindfulnessReminder.App/App.xaml.cs` (`OnStartup`). App, so no unit
  test (ADR 0042); a tray start with `--restarted` is listed for the owner's copy.
- `README.md` lines 56 to 60: the new text, and that the same balloon follows a restart by
  Windows after a hang or an installer.

### Q8. A checkbox clears the complaint too

- R-043 gains: the message goes away with any edit of a box and any change of a checkbox.
- Code, `src/MindfulnessReminder.App/SettingsWindow.xaml` and `.xaml.cs`: `Checked` and
  `Unchecked` on `UnlockCheck` and `EnabledCheck` go to a new `OnSwitchToggled`, which calls
  `ClearError()`; `OnPauseToggled` calls it too. `ClearError` already guards the null
  `ErrorText` during `InitializeComponent`.
- Looked at by opening the worktree build's `SettingsWindow` from a throwaway program, as
  CR-08 did (no tray start, no registry write): refuse a Save, untick, read `ErrorText`. If
  that cannot be done, it is listed for the owner's copy.

### Q9. A character of several code points: nothing changes

Recorded in the ADR and the review file only.

## Records

- `docs/decisions/0090-the-answers-to-the-questions-of-the-first-review.md`: the eight answers
  with their reasons, the two log texts and the balloon text.
- `docs/reviews/2026-11-13-application-code-review.md`: each of Q2 to Q9 gets
  "**Answered 2026-11-26:**" with what was done and the commit; the paragraph "Since
  2026-11-14 ..." and "Suggested order" line 11 are made true.
- `CHANGELOG.md`, `[Unreleased]`: Changed (the balloon), Added (the two log lines), Fixed (the
  complaint that outlived its cause).
- Version: not touched. I will say at wrap-up whether the changes seem to warrant a bump.

## U4. Does a two-line message get scaled down?

Measured after the code changes, on the worktree's Release build, with `--preview` (no tray,
no registry, no timer).

- A PowerShell script in the scratchpad starts
  `MindfulnessReminder.exe --preview "<text>"`, finds the window by process id, and reads
  through UI Automation the bounding rectangles of the window and of the message text. The
  text block is 332 wide in a 440 window, so `text width / window width` is 0.7545 when the
  `Viewbox` draws it at full size and less when it scales it down; the ratio does not depend
  on the monitor's scale.
- Three texts: `Ground yourself` (one line, the control), a text of about thirty characters
  that wraps to two lines, and a 50-character one that wraps to three (expected below 0.7545
  by R-072).
- Each is measured twice: with the reminder focused, and after the focus is given to another
  window, to see the 2 px focus border of `Close` change the scale.
- The window is closed in a `finally`; the whole output is captured, never piped through
  `Select-Object -First`; afterwards any `MindfulnessReminder.exe --preview` whose path is
  under the worktree is closed, never the tray copy under `artifacts/`.
- The figures go into the review file under U4, which becomes confirmed or disproved. If it is
  confirmed, that is a new finding for the owner (the comment in `BreakWindow.xaml` and R-072
  say what fits); it is not fixed in this task.

## Verification

- Each new test shown red before its code (Q3, Q5), by running
  `dotnet test MindfulnessReminder.sln --filter "FullyQualifiedName~R112"` and `~R113`.
- `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify.ps1` green before every
  commit; `scripts/check-design.ps1 -Since main` for the notes touched.
- `/wrap-up` at the end: the diff read back, the merge proposed, not run.
- Left for the owner's copy after the merge: the `--restarted` balloon (Q7), and Q8 if the
  throwaway program could not show it.

## What deviated (2026-11-26)

- **Q4:** the pinning test is in `DecisionLogTests`, not `ReminderSettingsStoreTests`: it
  asserts the log line, and that class has the log.
- **Q5:** whether a stored message is blank is asked of a new
  `ReminderSettings.IsMessageEmpty`, not worked out in `ReadText` by comparing the trimmed
  text with the default. The comparison would have named a stored `Ground yourself` with a
  tab between its words, which says the default text, as fallen back; the new function shares
  the rule of `NormalizeMessage` (`TryNormalizeMessage`), so the two cannot disagree. A
  message that is nothing but half a character counts as blank too.
- **ADR 0090** was written with Q3, not at the end: the gate refused a CHANGELOG line that
  cited a record not yet there.
- **Q8** was shown by the throwaway program on both builds, so only the click of the mouse is
  left for the owner's copy.
- **U4** is confirmed, both halves, and entered in the review file as CR-21. The focus was
  taken from the reminder by a window of the measuring script's own; the taskbar refused it.
  The 50-character sentence wraps to two lines, not three, so fifty `W` were measured for a
  text of more lines.
- **CR-21 was fixed in this task**, which the plan had left out: the owner, shown the figures
  and the two directions the same day, chose the recommended one and had it done on this
  branch, which was not yet merged (ADR 0091, `47ae3c8`). No plan of its own: the direction
  and the check, the same measurement again, were already in the entry.
- **U3 and U5 were measured too**, at the owner's word, before the merge. U3 is disproved on
  this machine and listed under the review's "Rejected claims"; U5 is confirmed and entered
  as CR-22, three texts to correct and no code, which the owner then had corrected on this
  branch (`56c6352`).
- **A branch review by a subagent**, at the owner's word, found no defect that blocks the
  merge, one false line of the log (an over-long message of which nothing is kept, named
  twice) and one sentence of R-025 that no test pinned; both are fixed in `336c1a5`. Its
  third finding, a half character dropped with no word in the log from a message within the
  limit, was put to the owner, who left it as it is.
