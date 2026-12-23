# Changelog

All notable changes to this project. Format: [Keep a Changelog](https://keepachangelog.com/en/1.1.0/);
versions follow [SemVer](https://semver.org/). The version number itself lives in
`Directory.Build.props`; the owner bumps it.

## [Unreleased]

## [1.7.0] - 2026-12-23

### Changed

- The app runs on .NET 10 and needs the .NET 10 Desktop Runtime for x64 in place of .NET 8's,
  which left support on 2026-11-10. Building it needs the .NET 10 SDK, 10.0.405 or a later
  10.0.4xx, in place of the .NET 9 SDK (ADR 0104).
- The log is written with NLog into `Logs\MindfulnessReminder.log` next to the executable, or
  `%LOCALAPPDATA%\MindfulnessReminder\Logs\` when that folder cannot be written. Past 1 MiB it
  goes on in `MindfulnessReminder_01.log`, `_02` and so on, five files kept, where it used to
  be `log.txt` and one `log.1.txt` of 256 KB in `%LOCALAPPDATA%\MindfulnessReminder\`, which
  stay there untouched. A line now carries the time to a tenth of a millisecond with its
  offset from UTC, the level, the process and thread ids and the logger:
  `2026-10-26 08:17:09.1234 +02:00 INFO  [11452:1] Coordinator Periodic reminder shown: Ground yourself`.
  The texts of the lines are unchanged; the start line also names the log folder (R-110,
  R-111; ADR 0097).
- The dark Settings and About windows and the tray menu are a blue-grey instead of a green-grey,
  the shade of Home Productivity Tracker. The accent and the light reminder window are
  unchanged (ADR 0102).

### Added

- One switch for all reminders: **Reminders enabled**, in the tray menu, where a click works at
  once, and at the top of Settings, where everything else is greyed while it is off. Turning it
  off closes a reminder that is open; the reminders' own switches, minutes and messages are kept.
  It is stored in a new registry value, `RemindersEnabled`, and the tooltip says `reminders off`
  meanwhile. The settings lines of the decision log start with `reminders <on|off>` (R-130 to
  R-132; ADR 0103).
- A crash is logged at `FATAL` with the exception's stack below the line, and so is an
  exception that ends the process from another thread, which the crash dialog never saw. A
  clean exit writes `Exited after <N> min` (R-114, R-115).
- `THIRD-PARTY-NOTICES.md` next to the executable, with NLog's BSD-3-Clause licence (R-094).

### Fixed

- A copy that Windows starts while the workstation is locked, as after a restart for an
  update, waits for the unlock. Until now it counted down and opened reminders behind the
  lock, and the first key of the PIN could bring the idle reminder, also for someone who had
  switched the unlock reminder off. While it waits it asks Windows every ten seconds whether
  the lock is over, so an unlock that Windows does not report cannot leave it waiting. The
  decision log says `Workstation locked at the start`, and `Workstation found unlocked` when
  it resumes that way (R-123; ADR 0094).
- Esc on a reminder that appeared over the Settings window no longer leaves the keyboard focus
  on `Cancel` there, where the next Space or Enter closed Settings and lost the edits: the
  focus is back in the box it was in (R-071).
- `--detect` with a number of seconds too large for a 32-bit integer, such as
  `--detect 99999999999`, watches for ten minutes, as every duration above ten minutes does.
  It used to take a single reading (R-082; ADR 0095).
- `--detect <seconds>` times its run with a stopwatch. A system clock set back during the run
  used to stretch it by as much as the clock had lost, past the ten-minute cap too, and one
  set forward ended it early (R-081).
- While the dialog `Mindfulness Reminder stopped` is up, the tray icon is gone and the Settings
  and About windows are closed. Until now the tray menu still worked under it: `Exit` was
  followed by a restart of the copy just exited, and a Save in Settings stored values that
  were not applied (R-076; ADR 0096).

### Internal

- Five git commands that only read, `git ls-tree`, `git merge-base`, `git show`,
  `git rev-parse` and `git worktree list`, run without a permission prompt, and the prompt for
  `git merge` no longer catches `git merge-base`; every merge, push, rebase, tag and forced
  branch delete still asks (ADR 0098).
- A task branch is named by the kind of its task, `feature/`, `fix/` or `chore/`, where every
  one used to be `claude/`; the commit hooks know the three prefixes and no longer `claude/`
  (ADR 0099).
- A task branch enters `main` as one commit, by a squash and a fast-forward, where it used to
  be a merge commit (ADR 0100).
- A commit message may be up to 140 characters long, where the limit was 100 (ADR 0101).
- NuGet's security audit covers the transitive packages too, the default on .NET 10, where it
  covered only the direct ones: an advisory against any of them fails restore, and with it the
  gate, CI and the build (ADR 0104).

## [1.6.0] - 2026-11-27

### Added

- A third reminder, **Remind me when I come back from idle**: it appears at the first key or
  mouse move after 20 minutes without any, the computer unlocked. Its switch, its minutes (1
  to 480) and its message are in Settings and in three new registry values,
  `IdleReminderEnabled`, `IdleMinutes` and `IdleMessage`. Locked time is not idle, and a call
  or a full-screen application counts as being there while its pause switch is on (R-120 to
  R-125; ADR 0092).
- `--detect` shows how long ago the keyboard or the mouse was last used (R-080).
- The decision log says when the clock was moved back and the countdown started over:
  `Clock moved back: countdown restarted`. Until now the next reminder came at a time nothing
  in the file explained (R-112; ADR 0090).
- The `Settings loaded` line of the decision log names a stored message that was blank, under
  `defaults used for`, and one that was too long, as `cut <name> <length read> -> <length
  kept>`. Both used to be replaced or cut with no trace (R-051, R-113; ADR 0090).

### Changed

- Coming back from idle restarts the countdown of the periodic reminder, as unlocking already
  did, also with the idle reminder switched off (R-122; ADR 0093).
- An unlock, or a return from idle, that finds a reminder still open closes it and shows its
  own, so that two are never on screen. Until now the open one was brought to the front with
  its text; it still is within two seconds of the last reminder, and when a periodic reminder
  falls due over it (R-012, R-124; ADR 0093).
- The Settings window, taller by the new block (668 DIP, from 494), is never taller than the
  screen: on a small or heavily scaled one, what is above Save and Cancel scrolls (R-042).
- With the periodic reminder off and the idle reminder on, the application ticks once a
  second and reads the microphone and full-screen state every ten seconds, where it did
  neither before (R-125).
- The balloon of a copy that Windows started again now reads `Restarted by Windows. If an
  error caused it, the details are in the Windows Application log.` Windows also restarts the
  copy after a hang or an installer, and `Restarted after an error.` then pointed to a log
  with nothing in it (R-102; ADR 0090).

### Fixed

- A reminder message that wraps to two lines is now drawn at full size. It used to be drawn
  about a tenth smaller than a one-line message, and it changed size when the reminder lost
  or regained the focus (R-072; ADR 0091).
- In Settings, the message about a refused Save now goes away when a checkbox is ticked or
  unticked, as it did when a box was edited. Unticking the reminder whose box was refused used
  to leave the message on screen until the next Save (R-043; ADR 0090).
- After the clock is set back (by hand, or by a time sync), the unlock reminder appears again
  at the next unlock, and the tray tooltip goes on following a call or full screen. Both
  stopped until the clock had caught up with the time it was moved back from (R-011, R-034).
- A Save in Settings that Windows refuses to store (a policy, security software) no longer
  ends the application through the crash dialog. The window stays open and says
  `The settings could not be saved: Windows refused the change.`, and nothing is applied
  (R-046; ADR 0085).
- A reminder left open under another always-on-top window is now raised above it when the next
  reminder falls due or the computer is unlocked; raising it used to do nothing (R-012, R-023;
  ADR 0087). Measured with two test windows; not yet seen against another program's window.
  Task Manager set to "Always on top" is expected to go on covering a reminder.
- The application is now per-monitor DPI aware, which it was meant to be and was not: on
  monitors set to different scales Windows no longer stretches its windows from another
  scale. The reminder stays centred on the primary monitor, at that monitor's scale. The tray
  menu, Settings and About have not yet been looked at on such monitors (R-077; ADR 0086).
- A carriage return on its own inside an event's text no longer splits its line of the
  decision log in two; it becomes ` | ` like the other line breaks (R-110).
- A message longer than 50 characters whose 50th falls inside an emoji is now cut before the
  emoji, not through it. The decision log no longer loses a line whose text holds such a half
  character: it writes the line with a replacement character in its place (R-041, R-110;
  ADR 0088).
- `--preview` no longer shows one of the application's own switches as the message:
  `--preview --restarted` shows `Ground yourself`, where it showed `--restarted` (R-045,
  R-102).
- A right-click in a text box of Settings opens a dark Cut, Copy and Paste menu; it was a
  light one over the dark window (R-075; ADR 0089). Measured on the Settings window opened
  by a test program; not yet looked at in the tray copy.

## [1.5.1] - 2026-11-12

### Fixed

- Space no longer closes the reminder. A reminder that appears while you type stays open
  through the spaces and the Enter that follow; Esc or a click on Close closes it (R-071;
  ADR 0081).

### Internal

- The project is the root of its own repository (ADR 0074), and the process it came with is
  its own (ADR 0075): the scripts, git hooks, skills, agent and rules are edited here like
  code; `scripts/sync.ps1` and the gate's comparison with a kit are gone; `kit.json` is
  `process.json` and `.claude/rules/kit/process.md` is `.claude/rules/process.md`; the kit's
  decision records and the project's are one sequence numbered by date, 0001 to 0075 (ADR
  0075 maps the old numbers); `docs/skills.md` is folded into the skills, and `GHID.md` is no
  longer in this repository. The git hooks are installed from `scripts/hooks/`, CI runs the
  gate on GitHub, and a release is tagged `vX.Y.Z`.
- The scripts have tests: `tests/MindfulnessReminder.ProcessTests/`, 112 tests brought from the
  kit and written here, `Category=Process`. The gate runs them when a change touches the
  scripts or those tests (about three minutes instead of about 25 s), and CI, a release and
  `verify.ps1 -All` always do.
- A release also writes `artifacts/MindfulnessReminder-X.Y.Z-win-x64.zip`, a zip of
  `artifacts/X.Y.Z/`, with its SHA-256 beside it (ADR 0076). The README is written for the
  people who use the app: no process, no design rationale, no version history (ADR 0077).
- `scripts/release.ps1 -Build` builds the app the way the README says. It runs the gate, then
  publishes and zips the version in `Directory.Build.props`, and changes no file of the
  repository, so it works on any clone and again after a pull. Any publish now stops, deleting
  nothing, while a program runs from `artifacts/<version>/`. A release and `-Build` look before
  the gate, and a program is also found by its locked executable or DLL, which catches an
  elevated copy. `release.json` names the project after the main checkout's folder, also in a
  linked worktree (ADR 0078).
- The App's executable is x64 whatever SDK builds it (`<PlatformTarget>x64</PlatformTarget>`),
  so the zip's `win-x64` is always true. No runtime is declared, so restore downloads no runtime
  pack and the lock files are unchanged (ADR 0080). The README's rules gained their exceptions
  and its writing rules (ADR 0079).

## [1.5.0] - 2026-10-26

### Added

- The tray copy registers with Windows for an automatic restart: after a crash or a hang of a
  copy that has run for at least a minute, Windows starts it again, and the new copy says so
  in a balloon, `Restarted after an error. The details are in the Windows Application log.`
  (R-100, R-102; ADR 0036).
- A decision log: `%LOCALAPPDATA%\MindfulnessReminder\log.txt`, one timestamped line per
  decision (the start with the runtime and whether Windows will restart the copy, each lock and
  unlock, each reminder shown, skipped or held back and why, the settings read and saved with
  what fell back to a default, the auto-start entry registered or repaired, the crash text),
  capped at 256 KB with one rotation to `log.1.txt`; a write that fails is dropped, never
  reported (R-110 to R-114; ADR 0037).

### Changed

- The "Mindfulness Reminder stopped" dialog names the error's type, its message, the file a
  load failure could not find, and each inner error, above the banner (R-101), and the
  application then ends through a fail-fast, which puts the same text and the stack in the
  Windows Application log and lets Windows restart it (R-076; ADR 0036).

### Fixed

- A .NET or Visual Studio update that removes the runtime under the running copy no longer
  leaves it dead for the day: on 2026-10-26 the first reminder window failed on a missing
  assembly, the dialog showed an empty message, and its `OK` crashed a second time inside WPF's
  shutdown; the dialog now names the missing file and the copy comes back on the new runtime
  (R-076, R-100; ADR 0036).

- With the periodic reminder off, an unlock during a call no longer leaves the tray tooltip
  saying "paused" after the call has ended (R-060).
- A registry key the account may not read or write no longer stops the application at start:
  the settings fall back to their defaults, and auto-start is registered at a later start
  (R-003, R-051).
- An error in a tray-menu action now ends the application with its own "Mindfulness Reminder
  stopped" dialog, instead of the Windows Forms error dialog (R-076).
- A first run that Windows cuts short after writing the startup entry no longer leaves that
  entry behind without its record, which made every later start register it again and undid
  an untick (R-003).
- A first run that finds a startup entry already there now repairs its path and keeps a Task
  Manager veto, as later runs do; it used to lift the veto, at every start while the app's own
  registry key refused writes (R-003).
- A startup entry or a Task Manager veto the account may not read no longer ends the
  application at start or when the tray menu opens: such an entry counts as off, such a veto as
  no veto (R-004).
- Ticking "Run at Windows startup" no longer reports that Windows refused the change, while the
  entry was in fact written, when Task Manager's approval key refuses access: only a veto the
  account can read is lifted (R-005).

### Internal

- The project follows the ClaudeCodeStarterKit process (ADR 0001 to 0006): `scripts/verify.ps1`
  is the gate (the kit's scripts, skills, agent and rules synced, `kit.json`, the test data
  manifest, `dotnet format`, warnings as errors, the tests), package versions live once in
  `Directory.Packages.props` with lock files, and the strictness every project builds with
  moved from the three csproj files to `Directory.Build.props`; `global.json` pins the SDK to
  9.0.318 or a later 9.0.3xx (the projects stay on .NET 8). `CLAUDE.md` was split into
  `docs/requirements.md` (55 rows with IDs), `docs/decisions/` (34 ADRs, 28 of them
  retroactive) and `docs/design/` (9 notes, moved unchanged); `CLAUDE.md` holds only the
  project's rules. `RepoInvariantTests` ties `implemented` rows to tests named `R###_...`
  (176 test methods renamed for 42 rows). There are no validation figures, and
  `docs/validation.md` says why. No behaviour changed; one `dotnet format` pass removed six
  unused usings in five files.
- Every type and method in the code has an XML documentation comment, with a `<param>` for
  each parameter and a `<returns>` for each value (the kit's rule "Documentation comments",
  the kit's ADR 0035): 8 types and 150 methods documented or completed, 12 of them through
  `<inheritdoc/>`. Comments that no longer matched the code were corrected along the way. No
  code changed.

## [1.4.0] - 2026-09-14

The state of the tool when the changelog was started, built between 2026-08-28 and 2026-09-14
in eight commits:

- 1.0.0 (2026-09-01, after the base of 2026-08-28): the reminder window on every unlock,
  centred on the primary monitor; the tray icon with its four-item menu; auto-start under the
  Run key, registered on the first run only, with the Task Manager veto read and a stale path
  repaired; the GPL notice on every source file, the version and copyright from
  `Directory.Build.props`, About.
- 1.1.0 (2026-09-08): a periodic reminder every N minutes while working, one timer driving a
  wall-clock deadline, suspended across a lock; the tooltip countdown; Settings in the tray
  menu; Enter no longer closes the reminder.
- 1.2.0 (2026-09-08): a reminder waits for a call (the microphone or camera in use) or a
  full-screen application; the two pauses and the retry gap in Settings; the tooltip says why
  a reminder is held back; `--detect` and `--detect <seconds>`.
- 1.3.0 (2026-09-08): the Settings window, About and the tray menu are dark; About is a
  window; the application icon.
- 1.4.0 (2026-09-14): a switch and a message for each of the two reminders; messages
  normalized and capped at 50 characters, scaled down to fit the window; `--preview "text"`.

No earlier version was released; the eight commits are in `git log`.
