# Review the application code a second time

Saved, once approved, as `docs/plans/2026-11-27-review-the-application-code-a-second-time.md`.
Branch `claude/Review-the-application-code-a-second-time`, worktree
`.claude/worktrees/Review-the-application-code-a-second-time`.

## Context

The first review of the application read commit `17cc429` (1.5.1) and is closed but for CR-05,
which waits for the owner (`docs/reviews/2026-11-13-application-code-review.md`). Since then 72
commits landed: the idle reminder (five new source files, R-rows of its own, ADR 0092 and ADR
0093), the fixes of CR-01 to CR-22 and the answers to Q1 to Q9. Measured on 2026-11-27: 1,930
lines added under `src/` and 2,125 under `tests/MindfulnessReminder.Tests/`; 33 of the 71
requirement rows are new or reworded. The idle reminder was reviewed on its branch, never
together with the rest.

On 2026-11-27 the owner asked for another round over the whole project, ending in one documented
list to fix in order of severity in separate sessions, and then chose: the application now,
without the scripts. Assumption stated: "the scripts" is the whole process (`scripts/`, the
hooks, `.claude/`, `tests/MindfulnessReminder.ProcessTests/`, CI), since the rules and skills
cannot be checked against scripts nobody reads.

This task finds and documents (ADR 0084). It fixes nothing: nothing under `src/` or `tests/` is
changed in what gets committed.

Read at `a15a1bd` (Release 1.6.0): Core 35 files and 3,859 lines, App 20 files and 3,225 lines,
the tests of Core 25 files and 5,615 lines.

## Scope

In:

- `src/MindfulnessReminder.Core/` and `src/MindfulnessReminder.App/`: every `.cs` and `.xaml`,
  the two `.csproj`, `app.manifest`.
- `tests/MindfulnessReminder.Tests/`, for two questions: does each `R###_` test fail when its
  row's behaviour is removed, and does a fake behave like the adapter it stands in for.
- `docs/requirements.md`, the design notes and the ADRs, as the statement of what the code
  should do. Code and a row that disagree are a finding.

Out: the process (above), the README's wording, missing XML comments (ADR 0069), the analyzer
findings `CLAUDE.md` counts, and what the first review already lists (CR-05, U1, U2, U6, the
answered questions) unless the code changed under it or a fix is incomplete.

## Steps

### 1. Worktree

`git worktree add .claude/worktrees/Review-the-application-code-a-second-time -b claude/Review-the-application-code-a-second-time main`,
then save this plan to `docs/plans/`.

### 2. Five reviewers in parallel

Five `general-purpose` subagents, each with a clean context, each reading every file of its
zone in full, plus that zone's notes and ADRs. None is told what to expect. Zones A to D are cut
by layer as in the first review, so "Found sound" can be compared; E is new and cuts across.

| Zone | Files | Reads first |
| --- | --- | --- |
| A. Core, when a reminder appears | `ReminderCoordinator`, `IntervalSchedule`, `IdleReturnDetector`, `LastInputReading`, the seams it drives (`IClock`, `IPeriodicTimer`, `ISessionMonitor`, `IActivityMonitor`, `ILastInputSource`, `IReminderPresenter`); their four test files | `periodic-reminder.md`, `idle-reminder.md`, `two-reminders.md`, `pausing.md`; ADR 0046 to 0048, 0052, 0053, 0055, 0092, 0093 |
| B. Core, the rest | `ReminderSettings`, `RegistrySettingsStore`, `SettingsCommit`, `RegistryAutoStartManager`, `StartupRegistrar`, `RegistryRefusal`, `AutoStartStatus`, `DecisionLog`, `FileDecisionLog`, `CrashReport`, `ApplicationRestart`, `Version`, `LicenseInfo`, `SuppressionPolicy`, `ForegroundState`, `ActivitySnapshot`, `TrayTooltip`, `DetectionLog`, `WindowPlacement`, `CommandLineSwitches`; their tests and the two fakes | `settings-storage.md`, `tray-tooltip.md`, `versioning-and-licence.md`; ADR 0059, 0061, 0070, 0072, 0073, 0085, 0088, 0090 |
| C. App, composition and adapters | `App.xaml`, `App.xaml.cs`, `WindowsActivityMonitor`, `WindowsLastInputSource`, `SystemEventsSessionMonitor`, `DispatcherPeriodicTimer`, `WindowsRegistryStore`, `RestartRegistration`, `TrayIconHost`, the csproj and manifest; the Core interface each adapter fills | `code-map.md`, `pausing.md`, `idle-reminder.md`; ADR 0042, 0063, 0067, 0072, 0086, 0092 |
| D. App, windows and theme | `BreakWindow`, `SettingsWindow`, `AboutWindow`, `WpfReminderPresenter`, `DarkTheme.xaml`, `DarkMenuRenderer`, `ImmersiveDarkMode` | `windows.md`, `dark-theme.md`; ADR 0058, 0060, 0064 to 0066, 0081, 0086, 0087, 0089, 0091, 0093 |
| E. Across: every requirement row to its code and its tests | `docs/requirements.md` row by row, the 33 new or reworded rows and the idle section first; whatever file a row leads to | `docs/requirements.md`, `code-map.md`, `RepoInvariantTests` |

What each looks for:

- A: wrong logic against the rows; the order of a return (restart, debounce, pauses, window);
  sequences that cross features (a lock during an idle stretch, a save during a hold, a return
  during a call, sleep and resume, the clock or the tick count jumping or wrapping); state left
  wrong after any of them or after an exception.
- B: boundary values, a stored value read forgivingly and written back, what a refused write
  leaves behind, lines the log loses or doubles, a fake kinder than the registry.
- C: P/Invoke signatures and marshalling, handles and keys not released, events never
  unsubscribed, the thread each callback arrives on, the mutex, the crash and restart paths,
  an adapter that decides instead of adapting (ADR 0042), each Core promise against its adapter.
- D: window lifetime and reuse, focus and topmost, several monitors and DPI, the keys the
  reminder swallows, validation and scrolling in Settings, anything that grows over weeks.
- E: a row the code does not do, error clause included; a test that would stay green with the
  row's behaviour gone; behaviour in the code that no row states; a row, a note and an ADR that
  say different things.
- All: a fix of CR-01 to CR-22 that covers the reported scenario and not its neighbour.

Each returns claims in one shape: file, member and line; what is wrong; a concrete scenario
(state and input, then the wrong result); the row or ADR it contradicts; how sure it is; how to
confirm it. Not wanted: style, naming, missing comments, a proposal that undoes an ADR (a
decision that looks wrong is reported apart, as a question). Each forms its claims first, then
drops those already in the first review's file.

The reviewers only read, and only inside the worktree: no build, no test run, no edit, nothing
outside the repository. Their brief says that the Grep tool returns nothing under
`.claude/worktrees/` and to use `Select-String` or Read.

### 3. A mutation run, while they read

`scripts/mutate.ps1 -Mutate ...` in the background, on the five Core files that are new or most
changed since `17cc429`: `ReminderCoordinator.cs`, `IdleReturnDetector.cs`,
`LastInputReading.cs`, `SettingsCommit.cs`, `CommandLineSwitches.cs`. It fetches the pinned
Stryker tool if it is not there and changes no source file. No run was ever timed: if it has
not ended in 45 minutes, or fails, it is stopped and the review says so under "Not covered".
A survivor is a claim like any other. Equivalent mutants are dropped; the rest are grouped by
requirement row, one S4 entry per row at most. No probe is built in the worktree until the run
has ended. The owner can strike this step; the reviewers' "this test cannot fail" claims are
then checked by hand mutations, as in the first review.

### 4. Verification, by me

A report is a claim, not a finding. For each one I open the code and follow the scenario. Then:

- Core: a throwaway test in the worktree that asserts the correct behaviour, run with
  `dotnet test --filter`; its output goes into the entry and the test is deleted (the real one
  belongs to the fix, the rule "Test before fix"). A "test cannot fail" claim: the fault put in
  by hand, the suite run, the fault reverted.
- App: `--preview` and `--detect` where they reach the code. No tray start from the worktree
  (R-006); a finding that needs one is marked "to be observed in the owner's copy".
- A claim about a Windows API is checked against its documentation.
- The decision log of the owner's running copy may be read, never written, to see whether a
  scenario has happened. Nothing else outside the repository is touched.

I read the seams across zones myself (A's coordinator against C's composition and D's
presenter). A claim I cannot confirm is listed as unverified; one I disprove as rejected.
Each entry is written to the file as soon as it is confirmed, so the file holds the state.

### 5. The list

`docs/reviews/2026-11-27-second-application-code-review.md`, in the shape of the first (ADR
0084): the commit read, the severity table S1 to S4 with the first review's meanings, a Summary
table, how the findings were confirmed, then one entry per finding:

- `CR-NN` (numbered within this file, from CR-01, as ADR 0084 says), a title, the severity;
- where: file, member and line;
- what happens: the scenario and the wrong result;
- contradicts: the row or ADR, or "none stated";
- confirmed by: the output, the run, or "reading";
- direction of the fix and the test that would reproduce it;
- status: `open`.

Sorted S1 first; within a level, the cheaper fix first; findings on the same lines marked as
one fix task. After the entries: questions for the owner, each with a recommendation;
unverified claims; rejected claims; found sound; not covered (the process, first of all); and
"Suggested order", one task per line, which also points to what the first review leaves open
(CR-05, U1, U2, U6) without copying it.

### 6. Records

- No new ADR: ADR 0084 already decides where findings live. No CHANGELOG line, no version bump,
  `CLAUDE.md` unchanged.
- "What happened" at the end of the saved plan: claims per reviewer, how many confirmed,
  rejected and unverified, the mutation run's time and score, and every deviation.

### 7. Gate, commit, proposal

Probes and hand mutations removed, `git status` showing nothing under `src/` or `tests/`,
`scripts/verify.ps1` green, the diff read, one commit on the branch, the merge proposed.

## Verification

- Every entry has a "confirmed by" that is not a reviewer's word.
- `git diff main...HEAD --stat` names only `docs/reviews/2026-11-27-second-application-code-review.md`
  and `docs/plans/2026-11-27-review-the-application-code-a-second-time.md`.
- `scripts/verify.ps1` is green.
- The count in "What happened" adds up: claims = confirmed + unverified + rejected.

## What happened (2026-11-27)

- The five reviewers ran in parallel and read their zones in full. Claims of a defect or a test
  gap: 7 from zone A, 10 from zone B, 7 from zone C, 5 from zone D, 11 from zone E, 40 in all.
  Three were split in two (a comment that could be checked and one that could not; a cosmetic
  fault and a test gap; a text gap and a row against a dialog), and eight parts were made more
  than once (the start behind a lock by A and C; the large number of `--detect`, the idle clamp
  and cut, the quoted texts, the licence expression and the camera reading by B and E; the
  suppression at a return by A and E; the click in the tray by C and E), which leaves 35
  distinct claims.
- Of the 35: 30 confirmed, 5 left unverified (U1 to U5), 0 rejected. Of the 30, 28 became 21
  entries and 2 became questions (Q3, Q4), since which of the row and the code is right is the
  owner's to say. One more entry, CR-11, came from the mutation run alone. So 22 entries: no
  S1, no S2, six S3, sixteen S4.
- The reviewers also raised 20 questions. They are in the list as Q1 to Q12, U6 and U7, and
  under "What the first review leaves open".
- How the 30 were confirmed: seven probe tests (five red as predicted, two controls green);
  twenty faults put in by hand in three runs, the suite green under each; the mutation run; a
  WPF probe in three modes (CR-01); the owner's decision log, read only (CR-05); Microsoft's
  page for `GetTickCount64` (Q1); and reading alone for CR-03, CR-04, CR-19, CR-21 and CR-22.
- The mutation run: five files, one run each, 1,117 seconds in all, well inside the 45 minutes.
  219 mutants tested, 28 survived; the figures per file and what became of each survivor are in
  the review. Stryker could not compile 148 mutants in each run, which was not looked at.
- Deviations:
  - The probes and the faults went into a copy of the worktree in the session's scratch
    folder, not into the worktree as step 4 says. The first report came while four reviewers
    were still reading, and a fault put into the worktree would have been read by them as the
    code. So `git status` showed nothing under `src/` or `tests/` at any time, and nothing had
    to be removed before the gate.
  - A throwaway WPF program was built for CR-01, which step 4 does not name: `--preview` shows
    one window, and the claim is about two.
  - Neither `--preview` nor `--detect` was run. The workstation was locked for the whole
    review, so nothing could be looked at; U4 is left for that reason alone.
  - The entries were written once the verification was done, not one by one as step 4 says; a
    ledger in the scratch folder held the state meanwhile.
  - `scripts/mutate.ps1` restores the pinned tool before each run; whether it fetched Stryker
    or found it there was not looked at. The five reports are under
    `tests/MindfulnessReminder.Tests/StrykerOutput/` in the worktree, which git ignores.
  - The built-in browser was opened once, on Microsoft's page for `GetTickCount64`. Nothing of
    the project went into the request.
  - The reviewer of zone B read the `CLAUDE.md` it was given at its start, not the worktree's;
    the two are the same file at `a15a1bd`.
