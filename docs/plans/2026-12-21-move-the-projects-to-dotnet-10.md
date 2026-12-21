# Move the projects to .NET 10

Branch `chore/Move-the-projects-to-dotnet-10`, worktree
`.claude/worktrees/Move-the-projects-to-dotnet-10` (made with `git worktree add ... main`).

## Context

The owner asked, on 2026-12-21, to migrate the application to .NET 10. Today the four projects
target `net8.0` / `net8.0-windows` and `global.json` pins SDK 9.0.318 with `latestPatch` (ADR
0037). .NET 8 and .NET 9 both left support on 2026-11-10 (to be confirmed on Microsoft's .NET
support policy page and cited in the ADR); .NET 10 is the current LTS. SDK 10.0.405 and the
WindowsDesktop runtime 10.0.16 are installed on this machine.

Measured on 2026-12-21, on a throwaway copy of HEAD in the scratchpad, retargeted to
`net10.0` / `net10.0-windows` with `global.json` at 10.0.405:

- `dotnet build -c Release -warnaserror`: one error, `WFO0003` "Remove high DPI settings from
  app.manifest". It is the analyzer the App's csproj mutes today as `WFAC010` (ADR 0086), under
  its .NET 9+ ID. Muting `WFO0003` instead, with the same reason: 0 warnings, 0 errors.
- `dotnet format --verify-no-changes`: clean.
- `dotnet test --filter "Category!=Process"`: 555 passed, 0 failed, on `net10.0`.
- Lock files: the framework key becomes `net10.0`; the two test projects lose the transitive
  `System.Reflection.Metadata` 1.6.0 (the framework provides it). No package version changes,
  no package is added; NLog 6.2.2 and the three test packages stay as they are.

The outcome: the same application, unchanged in behaviour, built by SDK 10.0.4xx and running
on the .NET 10 Desktop Runtime for x64.

## Changes

1. **Projects.** The four csproj files: `net8.0` -> `net10.0`, `net8.0-windows` ->
   `net10.0-windows` (`src/MindfulnessReminder.Core/`, `src/MindfulnessReminder.App/`,
   `tests/MindfulnessReminder.Tests/`, `tests/MindfulnessReminder.ProcessTests/`).
2. **SDK pin.** `global.json`: `10.0.405`, `rollForward` `latestPatch` (same pattern as today).
   CI needs no edit: `actions/setup-dotnet@v4` reads `global.json`.
3. **Lock files.** Regenerate the four `packages.lock.json` with
   `dotnet restore --force-evaluate`; read their diff and tie every line to the two causes above.
4. **DPI analyzer.** App csproj: `NoWarn` `WFAC010` -> `WFO0003`, the comment reworded to the
   new ID (same reason, ADR 0086); `app.manifest`'s comment names `WFO0003`.
5. **Comments.** `Directory.Build.props`: "(net10.0, net10.0-windows)".
6. **ADR 0104** "The projects target .NET 10, built by SDK 10.0.4xx", in
   `docs/decisions/`. Context: the end of support of .NET 8 and 9, the measurement above.
   Decision: the target frameworks, the pin, `WFO0003` in place of `WFAC010`, the release needs
   the .NET 10 Desktop Runtime for x64. Per ADR 0024 it supersedes in part every Decision that
   names .NET 8, with the matching `; <part> superseded by 0104` clause on each Status line:
   0037 (the SDK pin and the target framework), 0041 (the .NET version of the shared
   framework), 0042 (the target frameworks), 0080 (the Desktop Runtime's version), 0082 and 0083
   (the Desktop Runtime's version the README names), 0086 (the muted analyzer's ID). Context and
   Consequences of older ADRs stay as history.
7. **Docs.**
   - `CLAUDE.md`: ".NET 10" in the opening; the SDK line becomes "10.0.405 or a later 10.0.4xx,
     pinned in `global.json`; the projects target .NET 10"; the `--preview` path
     `bin\Release\net10.0-windows\`; the four Layout entries.
   - `docs/design/code-map.md`: the four target frameworks.
   - `README.md`: Download needs "the .NET 10 Desktop Runtime for x64"; Build and run needs git,
     "the .NET 10 SDK, 10.0.405 or a later 10.0.4xx (the version `global.json` asks for), and
     the .NET 10 Desktop Runtime for x64". Plain sentences, no version of the app (ADR 0077,
     ADR 0079).
   - Left as they are: the examples in R-101, R-111 and R-114 and the tests that use the same
     strings (`UIAutomationTypes, Version=8.0.0.0`, `.NET 8.0.33`) are sample inputs, not the
     runtime; `LogSetup.cs`'s comment records a measurement made on .NET 8; plans, reviews and
     the CHANGELOG's old entries are history.
8. **CHANGELOG.** Under `[Unreleased]`, Changed: the app runs on .NET 10 and needs the .NET 10
   Desktop Runtime for x64 in place of .NET 8's; building needs the .NET 10 SDK (ADR 0104).
9. **Version.** Not bumped (the owner's). Said at wrap-up that the new runtime requirement seems
   to warrant one.

No requirement changes: behaviour is unchanged, so no `R-###` and no new test.

## Verification

- `scripts/verify.ps1 -All` green in the worktree (the ProcessTests csproj changes, so the
  process tests run at the commit anyway, about three minutes).
- `dotnet --version` in the worktree prints 10.0.4xx; the test run reports `net10.0`.
- `MindfulnessReminder.exe --preview` and `--preview "text"` from
  `bin\Release\net10.0-windows\`: the reminder window opens and closes as before; the process
  is checked gone afterwards.
- `MindfulnessReminder.exe --detect` and `--detect 10`: the pause checks report as before.
- `scripts/check-decisions.ps1` (part of the gate): both sides of the seven supersessions agree.
- `scripts/mutate.ps1 -Mutate "**/TrayTooltip.cs"` once: whether Stryker 4.16.0 still runs on
  `net10.0` projects. Not in the gate; if it fails, that is reported with its output and becomes
  a task of its own (ADR 0008 already waits on a newer SDK to retry Stryker 5).
- The tray start (auto-start, single instance, unlock, idle, Exit) runs only from the owner's
  copy: listed for the owner to check after the merge, refreshed as `CLAUDE.md` says (Exit,
  `scripts/release.ps1 -Build`, copy `artifacts/<version>/` out, start it), with the .NET 10
  Desktop Runtime installed.
- Commit on the task branch once the gate is green, then stop before the first code review
  (global rule "Stop before the first code review").

## What deviated

- The support dates were confirmed on Microsoft's page before the ADR was written; .NET 11
  turned out to end its support on the same day as .NET 10.
- The preview window was closed through its Close button: `Process.CloseMainWindow` leaves it
  open, on `main`'s .NET 8 build too.
- The code review found one thing the plan had missed: on .NET 10 NuGet audits the transitive
  packages too, and an advisory fails the gate. The owner chose to keep that default; ADR 0104
  and the CHANGELOG record it.
