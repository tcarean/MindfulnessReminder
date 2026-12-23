# Code map: every file, one line each

> Moved unchanged on 2026-10-09 (ADR 0035) from `CLAUDE.md`, "Structure". Where a paragraph became a
> decision record, its number is given after it. **Covers:** `src/MindfulnessReminder.Core/`,
> `src/MindfulnessReminder.App/`,
> `tests/MindfulnessReminder.Tests/MindfulnessReminder.Tests.csproj`,
> `tests/MindfulnessReminder.ProcessTests/`, `Directory.Build.props`. A
> change to the code this describes means this note is updated in the same task, or deleted with the
> decision it explains. A section this map names in quotation marks is now the note of the same
> subject: "The periodic reminder" is `periodic-reminder.md`, "Pausing for what the user is doing"
> is `pausing.md`, "The tray tooltip" is `tray-tooltip.md`, "The dark theme" is `dark-theme.md`.

## Structure

- `src/MindfulnessReminder.Core/` — `net10.0`, **no UI dependencies**, and one package, NLog,
  for the log (ADR 0097). Every rule the app has lives here, which is what makes it
  unit-testable; the test project references this and nothing else.
  - `ReminderCoordinator.cs` — the single place that decides when a reminder appears. The
    three sources of one (an unlock, a return from idle, and the periodic schedule) go through
    it, so the rules about not stacking windows are written once. Owns the debounce, the
    already-showing check, the `IntervalSchedule` and the `IdleReturnDetector`.
  - `IdleReturnDetector.cs` — says when the user comes back and after how long: the distance
    between two inputs on the system tick count, from the moment the user was last known to
    be there. `LastInputReading.cs` — the tick count and the stamp of the last input as two
    64-bit numbers, and the arithmetic that puts the 32-bit stamp there. See
    `idle-reminder.md`.
  - `IntervalSchedule.cs` — the deadline arithmetic for the periodic reminder. No timer, no
    events, no UI. Read "The periodic reminder" below before touching it.
  - `ReminderSettings.cs` — `record(bool PeriodicEnabled, int IntervalMinutes)` plus ten
    init-only properties: the switch for all reminders, the unlock switch, the idle switch and
    its minutes, the three messages, the two pauses and their retry gap. Also the three
    `...Active` properties, which say whether a reminder runs, the bounds, `Normalize()`,
    `NormalizeMessage()` and `IsMessageEmpty()`. Everything that builds settings goes through
    `Normalize`. The properties are init-only rather than more positional parameters so that
    `new ReminderSettings(true, 30)` goes on meaning what it always meant.
  - `ISettingsStore.cs` / `RegistrySettingsStore.cs` — settings persistence over
    `IRegistryStore`, under the key the auto-start marker already uses.
  - `SettingsCommit.cs` — what Save in the Settings window does once the boxes read: write,
    then apply, and report a write the registry refused instead of throwing; and the tray's
    click on `Reminders enabled`, the same with one switch flipped. See "Settings storage".
  - `TrayTooltip.cs` — the hover text, as a pure function. It is a separate type because of
    the 63-character limit; see "The tray tooltip".
  - `SuppressionPolicy.cs` — `ReminderSuppression` and the pure rule behind the two pause
    settings: which switch governs which signal, and which wins when both apply.
  - `ForegroundState.cs` — the enum, plus `UserNotificationState.FromShellState`, the
    QUERY_USER_NOTIFICATION_STATE table. In Core, taking the raw integer, so the table is
    testable and the adapter has nothing left to get wrong.
  - `ActivitySnapshot.cs` — what the adapter gathers and the policy reads; the line between
    a Windows question and a rule.
  - `DetectionLog.cs` — the timeline `--detect <seconds>` renders. See "Pausing for what the
    user is doing".
  - `IPeriodicTimer.cs`, `IClock.cs`, `ISessionMonitor.cs`, `IReminderPresenter.cs`,
    `IRegistryStore.cs`, `IAutoStartManager.cs`, `IActivityMonitor.cs`,
    `ILastInputSource.cs` — the seams. Each
    exists so a rule can be tested off a real machine; none has a second implementation in
    production.
  - `RegistryAutoStartManager.cs` / `StartupRegistrar.cs` — auto-start over `HKCU\...\Run`,
    plus the once-only registration on first run.
  - `RegistryRefusal.cs` — which exceptions count as Windows refusing a registry read or
    write, so the settings store, auto-start and the tray item all treat the same ones as a
    refusal rather than an error.
  - `CommandLineSwitches.cs` — the three switches (`--preview`, `--detect`, `--restarted`) and
    the two ways of finding one in the arguments, so App parses and Core decides on the same
    strings; `TryGetPreviewText`, which says whether `--preview` was given and picks the text
    it shows; and `TryGetDetectDuration`, which reads how long `--detect` watches for, with
    its fallback to one reading and its ten-minute cap (`MaxDetectDuration`), which holds for a
    number of any length (ADR 0095). App asks these
    two and parses nothing itself.
  - `ApplicationRestart.cs` — the values handed to `RegisterApplicationRestart` (the command
    line `--restarted`, `RESTART_NO_REBOOT`) and the two decisions around them: which start
    registers (the tray copy, never `--preview` or `--detect`) and which start is a restart,
    so the tray can say so (ADR 0072).
  - `CrashReport.cs` — the crash dialog's text as a pure function: type, message when there is
    one, the file a load failure names, the inner exceptions, the banner (ADR 0072).
  - `IDecisionLog.cs` — the seam the decision log is written through, one text per event
    (`Write`, and `Fatal` with the exception for a crash), and `NullDecisionLog`, the default
    that drops them. `DecisionLog.cs` — every text the log can hold (the start line, the
    coordinator's decisions, the settings and auto-start lines, the crash line, the exit line),
    the stamp (`Stamp`: the local time and its offset) and the folding of line breaks (`Fold`);
    pure functions, all tested. The coordinator, the settings store and the registrar take an
    `IDecisionLog` and write at the point of each decision; the coordinator remembers when a
    hold began so that a held-back reminder gets one line at the start, one per change of
    reason and one, with the total, when it appears (ADR 0073).
  - `LogSetup.cs`, `DecisionLogFile.cs`, `NLogDecisionLog.cs` — the log as a file, with NLog:
    the folder `Logs` beside the executable or its fallback, the rolling, the line's layout and
    the loggers' names; the open log App disposes last, which gives one `IDecisionLog` per
    logger; and the writer, which folds, stamps and swallows every error, so a log can never
    take the tray down. In Core so the tests run the real configuration against temp folders
    (ADR 0097). See `logging.md`.
  - `WindowPlacement.cs`, `Version.cs`, `LicenseInfo.cs`, `AutoStartStatus.cs`.
- `src/MindfulnessReminder.App/` — `net10.0-windows`, `WinExe`, `AssemblyName` is
  `MindfulnessReminder`, so the binary is `MindfulnessReminder.exe`, and `PlatformTarget` x64,
  so that binary is x64 whatever SDK builds it (ADR 0080). A **thin adapter layer**:
  every file here is either a window or a Windows API behind a Core interface. Nothing here
  decides anything, which is why none of it is unit-tested.
  - `App.xaml.cs` — composition root. `ShutdownMode` is `OnExplicitShutdown`; there is no
    main window. Also holds the single-instance mutex, the restart registration right after
    it, the crash handler (the tray icon taken down and Settings and About closed, then the
    dialog with `CrashReport.Format`, then `Environment.FailFast`, never `Shutdown`: ADR 0072
    and ADR 0096), the `--restarted` balloon, the
    decision log (opened by `LogSetup.Open` right after the mutex and the restart registration,
    beside the executable with `%LOCALAPPDATA%` as the fallback, its first line written then,
    one logger each handed to the store and a Save, the coordinator and the registrar, given
    the crash at `FATAL` before the dialog and an exception of another thread through
    `AppDomain.UnhandledException`, and closed in `OnExit` after the exit line, before the
    mutex is released: ADR 0073, ADR 0097), the lifetimes of the Settings and About windows (both
    modeless and single-instance; `TrayIconHost` only raises the request), and `--preview` /
    `--detect` — both of which run BEFORE the mutex is claimed, so they work alongside the copy
    already in the tray and write no log.
  - `RestartRegistration.cs` — the one P/Invoke that registers the executable with Windows for
    a restart after a crash; it returns the HRESULT for the log's start line and nothing acts
    on it.
  - `TrayIconHost.cs` — the icon and its five-item menu.
  - `BreakWindow.xaml(.cs)` — the reminder; takes its message in the constructor and has no
    text of its own. `SettingsWindow.xaml(.cs)` — the settings.
    `AboutWindow.xaml(.cs)` — the licence notice, a window rather than a `MessageBox` since
    the dark theme; it displays `LicenseInfo.AboutText` and composes nothing itself.
  - `SystemEventsSessionMonitor.cs`, `DispatcherPeriodicTimer.cs`,
    `WpfReminderPresenter.cs`, `WindowsRegistryStore.cs`, `WindowsActivityMonitor.cs`,
    `WindowsLastInputSource.cs` — the adapters. `WindowsActivityMonitor` reads the
    `ConsentStore` capture-usage keys and calls `SHQueryUserNotificationState`, and interprets
    neither; `WindowsLastInputSource` calls `GetLastInputInfo` and reads the tick count, and
    interprets neither.
  - `WindowsSessionLock.cs` — the one P/Invoke that asks whether the session is locked now,
    which `SystemEventsSessionMonitor` answers `ISessionMonitor.LockState` with, one of three
    values, the third for "cannot tell": the coordinator
    asks it at its start and, after a start behind a lock, every ten seconds until the unlock
    (ADR 0094).
  - `Theme/DarkTheme.xaml` — the dark palette and the control templates that go with it.
    Merged into `SettingsWindow` **alone** (and into `AboutWindow`, since 432edfd: ADR 0064). See "The dark theme".
  - `ImmersiveDarkMode.cs` — the one P/Invoke that darkens a window's title bar.
  - `DarkMenuRenderer.cs` — the same palette again, for the Windows Forms tray menu.
- `tests/MindfulnessReminder.Tests/` — xUnit, `net10.0`. References **Core only**.
- `tests/MindfulnessReminder.ProcessTests/` — xUnit, `net10.0`, references no project: the tests of
  `scripts/`, which start the real scripts and git in throwaway folders under `%TEMP%`. Every
  class carries `Category=Process`, which the gate leaves out unless a change touches
  `scripts/` or this project (ADR 0075).
  - `ScriptRunner.cs` — starts a script, git or a hook with its output captured and every
    `GIT_*` variable, `CLAUDECODE`, `CI` and `PSModulePath` removed; `ProcessJson()`, a minimal
    `process.json`; `MakeJunction`, a junction for the tests of a root reached through one.
    `Repo.cs` — the repository root, found from the test binaries.
  - `HookTests.cs` — the Claude Code commit gate and Stop hook, on two throwaway projects;
    it also holds `WindowsFact` and `WindowsTheory`. `GitHookTests.cs` — `pre-commit`,
    `pre-merge-commit` and `commit-msg`. `InstallHooksTests.cs` — `install-hooks.ps1`.
  - `VerifyTests.cs` — the real gate on a one-library solution. `VerifyScopeTests.cs` —
    `Test-ProcessPathsChanged`, the choice whether the process tests run.
  - `ReleaseTests.cs`, `MergePublishTests.cs` — `release.ps1` and the publish merge it uses.
    `DecisionsCheckTests.cs`, `DesignCheckTests.cs` — the two checks of `docs/`.
- `README.md` — **the** user-facing documentation, and the single source for it.
  `screenshots/settings.PNG` — the picture of the Settings window it shows (ADR 0105).
- `Directory.Build.props` — `<Version>` and `<Copyright>` for the whole solution.
- `LICENSE` — the verbatim GNU GPL v3 text. `THIRD-PARTY-NOTICES.md` — NLog's licence, copied
  next to the executable beside `LICENSE` (R-094).

See ADR 0042 for the line between Core and App, ADR 0041 for the hybrid of WPF and Windows Forms,
ADR 0097 for NLog, ADR 0045 and ADR 0044 for the version and the copyright.
