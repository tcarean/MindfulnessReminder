# Mindfulness Reminder

A small break reminder for Windows. It sits in the notification area and, every time you
unlock the computer, shows a window that says **Ground yourself** on top of everything else.
It does the same when you come back after 20 minutes away from the keyboard and the mouse.
While you work, it reminds you again every 30 minutes. If you are on a call or in a
full-screen app, it does not interrupt you. In **Settings...** you can turn each
reminder off, give each one its own message, and change the two numbers of minutes. One click
in the tray menu turns all of them off, and another turns them back on.

## Download

The latest version is on the
[Releases page](https://github.com/tcarean/MindfulnessReminder/releases/latest), as
`MindfulnessReminder-X.Y.Z-win-x64.zip`. Unzip it and start `MindfulnessReminder.exe`. You need
only the .NET 8 Desktop Runtime for x64.

## Build and run

You need git, the .NET 9 SDK, 9.0.318 or a later 9.0.3xx (the version `global.json` asks
for), and the .NET 8 Desktop Runtime for x64, because the app runs on .NET 8. Build from a clone
of the repository: the tests the build runs first use git.

From the repository folder:

```
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/release.ps1 -Build
```

The script runs the tests first and builds nothing if one fails. Then it builds the app into
`artifacts\X.Y.Z\`, where `X.Y.Z` is the version it prints at the end, and writes
`MindfulnessReminder-X.Y.Z-win-x64.zip` and its `.sha256` next to that folder. It changes no
file of the repository, so you can run it again after a `git pull`.

Start `artifacts\X.Y.Z\MindfulnessReminder.exe`. On its first run it adds itself to Windows
startup.

Only one copy runs at a time. Close the running one with **Exit** in the tray menu before you
build again or start a new version; the script stops, and deletes nothing, while the app runs
from the folder it is about to replace. If the app runs at Windows startup, starting a copy
makes Windows start that copy from then on, so after a new version, or after moving the
folder, start it once by hand.

The app writes its log into a `Logs` folder next to `MindfulnessReminder.exe`. Building the
same version again empties `artifacts\X.Y.Z\`, and the log with it. To keep the log, copy the
`X.Y.Z` folder somewhere outside `artifacts` and start the app from there.

## Using it

- Right-click the tray icon for the menu: **Settings...**, **Reminders enabled**, **Run at
  Windows startup**, **About** and **Exit**.
- Untick **Reminders enabled** to turn all reminders off at once, and tick it to turn them back
  on. See [Turning everything off](#turning-everything-off).
- The app adds itself to Windows startup on its first run only. If you untick **Run at
  Windows startup**, it stays off.
- The reminder appears in the middle of the primary monitor, above every other window, with
  one **Close** button. Esc closes it too. Enter does not, so a reminder that pops up while
  you are typing is not dismissed by accident.
- Hover over the tray icon to see when the next reminder is due, for example
  `Mindfulness Reminder X.Y.Z - next in 12 min`, or that reminders are paused:
  `Mindfulness Reminder X.Y.Z - paused while your mic is on`. While all reminders are turned
  off it says `Mindfulness Reminder X.Y.Z - reminders off`.
- **Settings**, **About** and the tray menu are always dark. The reminder window is light, so
  it stands out over dark windows.
- If the app crashes after running for at least a minute, Windows starts it again, as long as
  Windows Error Reporting is on (it is by default). A dialog shows the error first. While it
  is open the app has already stopped, so its tray icon is gone and its Settings and About
  windows are closed. The new copy shows a balloon: `Restarted by Windows. If an error caused
  it, the details are in the Windows Application log.` The error and its stack trace are in
  Event Viewer, under Windows Logs > Application, source `.NET Runtime`, event 1025, and in
  the app's own log. The balloon is the same when Windows restarts the app for another reason,
  such as after an installer closed it.
- It keeps a log in `MindfulnessReminder.log`, in the `Logs` folder next to
  `MindfulnessReminder.exe`, or in `%LOCALAPPDATA%\MindfulnessReminder\Logs\` when it cannot
  write next to the executable. There is one line for each start and exit, lock and unlock,
  each reminder it showed, skipped or held back and why, and each change of settings, and a
  crash adds the error with its stack trace. Every line starts with the date, the time and the
  time zone, as in `2026-10-26 08:17:09.1234 +02:00`. Open the file in any text editor when a
  reminder did not appear when you expected it. Past 1 MB the log goes on in
  `MindfulnessReminder_01.log`, then `_02`, and so on, and only the five newest files are
  kept, about 5 MB in all. The log never leaves your computer.

## Three reminders, three messages

**Remind me when I unlock the computer**, **Remind me when I come back from idle** and
**Remind me while I work** are separate switches in **Settings...**, all on by default. Under
each one is the **Message** that reminder shows. All three start as *Ground yourself* and can
be up to 50 characters long. A message is greyed out while its reminder is off, and you cannot
save an empty message for a reminder that is on.

The switches do not affect each other. With the unlock reminder off, unlocking still restarts
the countdown, so the next periodic reminder comes a full interval after you get back. The
same holds for coming back from idle with that reminder off. With the periodic reminder off,
you still get the other two. The pause switches described below apply to all three.

Only one reminder is on screen at a time. If one is still open when you unlock or come back
from idle, it is closed and the reminder for your return is shown instead. If the first thing
you do when you come back is close the open one, no other follows it.

A long message is drawn smaller instead of making the window bigger, so the reminder always
has the same size and position. To see how a message will look before you save it:

```
artifacts\X.Y.Z\MindfulnessReminder.exe --preview "Take a slow breath"
```

This shows the window once and exits. It does not touch the copy in the tray or your
settings.

## Turning everything off

**Reminders enabled** is one switch for all three reminders. It is in the tray menu, where a
click works at once, and at the top of **Settings...**, where it takes effect when you save.

While it is off, no reminder appears and nothing is counted. If a reminder is on screen when you
turn it off, it closes. In **Settings...** everything below the switch is greyed out, but your
choices are kept: when you turn the reminders on again, each one is as you left it. The countdown
of the periodic reminder then starts from the beginning.

The switch stays as you left it when you restart the app or the computer.

## Coming back from idle

If you walk away without locking the computer, the unlock reminder never appears. The idle
reminder covers that case. When you have not touched the keyboard or the mouse for 20 minutes
and then use one of them again, the reminder appears within a second or two.

The number of minutes is in **Settings...**, under **Remind me when I come back from idle**,
and can be anything from 1 to 480. Coming back also restarts the countdown of the periodic
reminder, so you are not reminded twice in a row. That part works with the idle reminder
switched off as well, which is why the number stays available while the periodic reminder is
on.

Time while the computer is locked does not count as idle. Unlocking has its own reminder, and
you never get both for the same return.

A call or a full-screen app counts as you being there, even when you touch nothing: after a
film or a long meeting, the idle reminder does not appear. This follows the two pause switches
described below. If you switch one of them off, that activity no longer counts.

## Periodic reminders

The periodic reminder is on by default and comes every 30 minutes. Its switch and the
interval are in **Settings...**; the interval is greyed out while the switch is off. You can
set anything from 1 to 480 minutes, and saving the settings starts the countdown again from
the beginning.

The countdown follows the clock, so sleep does not stretch it: a reminder that came due while
the computer was asleep shows up as soon as it wakes. Locking the computer stops the
countdown, and unlocking starts a full interval again. If 10 minutes were left when you
locked it and you come back three hours later, the next reminder is 30 minutes after you
unlock.

## Pausing for calls and full screen

Two switches in **Settings...**, both on by default, hold a reminder back instead of putting
it on top of what you are doing:

- **Pause while the microphone or camera is in use**: a call, a meeting, a recording.
- **Pause during full screen and presentations**: a game, a film, a shared screen, or
  Windows presentation mode.

A periodic reminder that is held back waits. The app looks again every 20 seconds, for as
long as it takes, and shows the reminder at the first look after the call or the full screen
ends. **Check again every N seconds** sets that gap, from 5 to 300; it is shared by both
switches and can be changed while either one is on. An unlock reminder or an idle reminder
that is held back is skipped, not postponed.

While the periodic reminder is on, the tray tooltip shows when this is happening: within about
ten seconds of joining a call it reads
`Mindfulness Reminder X.Y.Z - paused while your mic is on` instead of the countdown, and the
countdown comes back just as quickly when the call ends. With the periodic reminder off, the
tooltip shows only the name and version, and an unlock reminder that was skipped leaves its
reason in the log.

### How it detects them

For the microphone and the camera, it reads the record Windows keeps for its own privacy
indicator, the microphone icon in the notification area: which apps have the microphone or the
camera open right now. That works with any app (Zoom, Teams in the app or in a browser, Slack
huddles, Meet, Webex, Discord), and it still works when you are muted, because these apps keep
the microphone open while muted.

For full screen, it asks Windows the question Windows asks itself before it shows a
notification: is a full-screen app, a game or a presentation in front?

### What it will and will not catch

Anything that keeps the microphone open counts, meeting or not: a voice channel left open,
dictation, screen recording. For as long as the microphone is open, a periodic reminder waits
and an unlock reminder is skipped.

It does not notice a meeting you only listen to, without ever opening your microphone.

### Checking it on your machine

This is hard to try without a real call or a real game, so the app can show you what it
detects:

```
artifacts\X.Y.Z\MindfulnessReminder.exe --detect
```

It opens a message box that lists the apps using the microphone or the camera, says what
Windows reports about full screen, and tells you whether a reminder would be held back with
your current settings.

To check full screen, add a number of seconds:

```
artifacts\X.Y.Z\MindfulnessReminder.exe --detect 60
```

A single reading cannot catch full screen, because typing the command means leaving it. With
a number, it takes one reading a second for that long, up to ten minutes. Start it, switch to
the game and play for a while. When the time is up, a message box shows what it saw:

```
Watched for 60 seconds.

0:01 - 0:04   mic off, camera off, Normal   ->  None
0:05 - 0:48   mic off, camera off, FullScreen   ->  FullScreen
0:49 - 1:00   mic off, camera off, Normal   ->  None

A reminder would have been held back for 44 of the 60 readings.

Mindfulness Reminder X.Y.Z
```

The message box appears only at the end, so nothing gets in the way while it measures. Both
`--detect` and `--preview` can run while the app is in the tray.

## Licence

Mindfulness Reminder: a break reminder for Windows.
Copyright (C) 2026 Tudor Carean

This program is free software: you can redistribute it and/or modify it under the terms of
the **GNU General Public License v3** as published by the Free Software Foundation, either
version 3 of the License, or (at your option) any later version.

It is distributed in the hope that it will be useful, but **WITHOUT ANY WARRANTY**; without
even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the GNU
General Public License for more details.

The full text is in [LICENSE](LICENSE) and at <https://www.gnu.org/licenses/gpl-3.0.html>.
**About**, in the tray menu, shows the notice in short, and every release has a copy of
`LICENSE` next to the executable.

The log is written with [NLog](https://nlog-project.org/), under the BSD 3-Clause licence.
Its notice is in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md), which every release also
has next to the executable.
