# 0105. The README presents the app to someone deciding whether to download it

Date: 2026-12-23
Status: accepted 2026-12-23
Supersedes: 0068 in part (what the README covers); 0077 in part (what the README holds)

## Context

ADR 0068 made `README.md` the only user documentation and had it cover every switch, setting,
tooltip and window; ADR 0077 took the maintainer's material out and kept the rest, down to
`--preview`, `--detect` and the log. By 2026-12-23 it was 252 lines, with the download in one
paragraph and no picture. The owner asked that day for a README strictly for someone who uses the
app: it is the first thing a visitor sees, the visitor decides from it whether the app does what
they want and downloads it, so it has to help promote the app. The owner gave the order: what the
app does, the screenshot `screenshots/settings.PNG`, where to get the latest release, how to
build the app from its source.

## Decision

`README.md` presents the application to someone deciding whether to download it, in this order:

1. what it does and what that is good for, in the words of the person who would use it, with a
   link to the latest release in the introduction;
2. the screenshot of the Settings window, `screenshots/settings.PNG`;
3. "Download": the steps from the latest release to a running, set-up app, and how to update;
4. "Build and run": what to install, the clone, the one line of ADR 0078, where the app is;
5. "Licence".

A feature is described when it helps a reader choose the app; a limit is stated when leaving it
out would mislead them. `--preview`, `--detect`, the log, the restart after a crash and the finer
rules of the countdowns are not in it: they are in `docs/requirements.md` and `docs/design/`.

Everything ADR 0077 keeps out of the README stays out, and its sentences stay plain (ADR 0079):
promotion comes from what the app does for the reader, not from superlatives or from claims the
code does not bear out. The README is still the only user documentation (ADR 0068).

## Alternatives rejected

- **The full reference kept below the presentation.** The owner asked for information strictly
  for a user; 150 lines on detection and logs under the download is what the page had.
- **The reference moved to a user guide under `docs/`.** ADR 0068 rejected a second guide because
  it drifts from the first; the requirement rows already state the same behaviour.
- **A second screenshot, of the reminder itself.** The owner named one picture; another can be
  added to `screenshots/` when there is one.

## Consequences

- A new option no longer brings a README paragraph by itself: `/new-feature` step 8 and
  `/wrap-up` step 9 ask whether it would help someone choose the app, and whether what the README
  says still holds.
- A change to the Settings window makes the screenshot stale; `/wrap-up` step 9 names it. The
  owner takes the new one, since the window opens only in a full tray start (ADR 0042).
- The README describes `main`. Between a merge and the next release published on GitHub it can
  name a feature or a runtime that the latest download does not have yet.
- Someone who wants to know why a reminder did not appear no longer finds the log or `--detect`
  in the README.
- Guards: none by test. `/wrap-up` step 9 reads the README.
