# 0096. The tray icon and the two windows are gone before the crash dialog opens

Date: 2026-11-27
Status: accepted 2026-11-27
Supersedes: 0072 in part (the tray icon hidden after the crash dialog)

## Context

The second review of the application (`docs/reviews/2026-11-27-second-application-code-review.md`,
CR-04). `App.ReportCrash` disposed the coordinator, wrote the log, showed the dialog
`Mindfulness Reminder stopped`, and only then hid the tray icon and called
`Environment.FailFast` (ADR 0072). The dialog pumps messages, so for as long as it waited for
OK, which can be hours when the error came with nobody there, the tray menu went on working:

- `Exit` ran `Shutdown()` under the dialog. On OK the handler went on to the fail-fast, and
  Windows started the copy the user had just exited again, with the balloon of a restart.
- `Settings...` opened the window, and its Save wrote the registry and then failed to apply,
  the coordinator being disposed. That second error returned at the handler's guard, so the
  window stayed open with no line, the values stored and not applied.

A Settings window that was already open when the error came saves the same way, whatever
becomes of the icon.

The review left the choice to the owner: hide the icon before the dialog, which it recommended,
or have the three menu handlers do nothing once the crash report has started. On 2026-11-27 the
owner chose the first, with Settings and About closed as well.

## Decision

`ReportCrash` takes the tray icon down and closes the Settings and About windows after the log
line and before the dialog, each in its own guard, so that an error taking one of them down
reaches the dialog and the fail-fast all the same. The rest of ADR 0072 stands: the dialog, then
`Environment.FailFast`, never `Shutdown`.

Measured on 2026-11-27 with a throwaway program that called the real `ReportCrash` on an `App`
object whose constructor never ran, with a tray icon, a Settings and an About window of the
task's build, and looked from another thread the moment the dialog was up: before the change,
`tray icon visible=True, tray host disposed=False, Settings closed=False, About closed=False`;
after it, `tray icon visible=False, tray host disposed=True, Settings closed=True, About
closed=True`. The program ended itself before OK, so the fail-fast was not part of what was
measured.

When Settings or About was the active window, the dialog used to take it as its owner, and
that window is now closed first. Measured the same day, with Settings the foreground window
when the error came: the dialog had no owner, was the foreground window, and no visible window
stood above it. In a run where the program was not in the foreground to begin with, neither
was the dialog, as before the change. An open reminder is not closed, so when it is the active
window it can still become the dialog's owner; that was not measured.

## Alternatives rejected

- **The three handlers do nothing once the report has started.** The icon would stay, with a
  menu that opens and answers nothing, and a Settings window already open would still save.
- **Disabling Settings instead of closing it.** Its edits are lost at the fail-fast in either
  case, and a greyed window under an error dialog says less than its absence.
- **No dialog at all, the fail-fast at once (Q8 of the review).** Not decided here: the owner
  left Q8 open. A copy that fails in its first minute is not restarted by Windows (R-100), and
  without the dialog it would be gone with nothing but the log line.

## Consequences

- R-076 gives the new order, and nothing of the stopped application can be used under the
  dialog. An open reminder stays where it is: its Close button closes it and nothing more.
- The user who looks at the tray while the dialog waits sees no icon; the dialog is the one
  thing that says why.
- Not observed: the handler in a tray start with a provoked error, which a worktree build must
  not make, and what Windows does after the fail-fast, which ADR 0072 measured.
- A warning for whoever measures this again: the program must not construct `App`. WPF's
  `Application` constructor queues the Startup callback, whether or not `Run` is called, so a
  constructed `App` runs the real `OnStartup` as soon as anything pumps messages: the mutex, the
  log, and the auto-start repair to the measuring program's own path (R-006). The first runs of
  the program did that, and stopped at the single-instance check only because the owner's tray
  copy was running.
- Guards: none by test; `ReportCrash` is App (ADR 0042).
