# Mindfulness Reminder

**Small pauses for long days at the computer.**

You sit down to answer one email, and three hours later your shoulders are up by your ears.
Mindfulness Reminder is a small Windows app that taps you on the shoulder before that happens.
It shows a short message of your choice, at the moments when a pause is easy to take, and it
keeps quiet while you are on a call or watching something in full screen.

[Download the latest version](https://github.com/tcarean/MindfulnessReminder/releases/latest).
It is free and open source, for Windows 10 and 11.

## A pause at the right moment

The reminder appears on top of your other windows:

- when you unlock the computer, before you dive back into work
- when you come back after some time away from the keyboard and the mouse
- while you work, every 30 minutes or at any interval from one minute to eight hours

Use all three or only the ones you like. Each has its own message, so unlocking can say
*Ground yourself* and the one during work can say *Relax your eyes*, *Drink some water* or
whatever you need to hear.

One click on **Close**, or the Esc key, and you are back to what you were doing. Enter and Space
do not close it, so a reminder that appears while you are typing does not vanish before you have
read it.

## Quiet when you are busy

Nobody wants a pop-up in the middle of a presentation. While your microphone or camera is in
use, reminders hold off. This works with Zoom, Teams, Meet, Slack, Discord and any other app,
also when you are muted in the call. Full-screen games, films and presentations are left alone
too. If your next break came due in the meantime, the reminder appears shortly after you finish.

The app only asks Windows whether the microphone or the camera is in use. It never listens or
watches. A meeting you only listen to, without ever turning on your microphone or camera, does
not count as a call.

Need an hour with no reminders at all? Untick **Reminders enabled** in the menu of the tray icon,
and tick it again when you are ready. Your messages and times are kept.

## Set it up once

Everything is in one window:

![The Settings window, with a switch and a message for each of the three reminders, their times in minutes, and the switches that pause them during calls and full screen](screenshots/settings.PNG)

After that, the app stays out of your way as an icon next to the clock. Hover over the icon to
see how many minutes are left until your next break. There is no account to create, and the app
does not connect to the internet.

## Download

1. Go to the [latest release](https://github.com/tcarean/MindfulnessReminder/releases/latest) and
   download `MindfulnessReminder-X.Y.Z-win-x64.zip`, where `X.Y.Z` is the version.
2. Unzip it into a folder where it can stay. There is no installer.
3. Install the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)
   for x64, a free download from Microsoft, if you do not have it yet.
4. Start `MindfulnessReminder.exe`.

Look for the icon next to the clock, or under the small arrow there. Right-click it and choose
**Settings...** to write your own messages and pick your times.

The app starts with Windows from now on, so you do not have to remember it. If you prefer to
start it yourself, untick **Run at Windows startup** in the same menu.

To update, choose **Exit** in the menu, unzip the new version and start it. Your settings are
kept.

## Build and run

You can also build the app yourself from the source code. You need Windows,
[git](https://git-scm.com/downloads), and from
[Microsoft's .NET 10 page](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) the SDK,
10.0.405 or a later 10.0.4xx, and the Desktop Runtime for x64.

Get the source code:

```
git clone https://github.com/tcarean/MindfulnessReminder.git
cd MindfulnessReminder
```

Then build it with one line:

```
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/release.ps1 -Build
```

This runs the tests and then puts the finished app in `artifacts\X.Y.Z\`, where `X.Y.Z` is the
version it prints at the end. Copy that folder to the place where you want to keep the app, and
start `MindfulnessReminder.exe` from there.

For a newer version, run `git pull` and then the same line again.

## Licence

Copyright (C) 2026 Tudor Carean

Mindfulness Reminder is free software. You can use it, share it and change it under the terms of
the [GNU General Public License](LICENSE), version 3 or any later version. It is distributed in
the hope that it will be useful, but without any warranty.

The app writes its log file with [NLog](https://nlog-project.org/), under the
[BSD 3-Clause licence](THIRD-PARTY-NOTICES.md).
