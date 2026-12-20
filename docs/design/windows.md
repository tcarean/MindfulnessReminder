# The windows the app shows

> Moved unchanged on 2026-10-09 (ADR 0035) from `CLAUDE.md`, "Windows the app shows". Where a
> paragraph became a decision record, its number is given after it. **Covers:**
> `src/MindfulnessReminder.App/BreakWindow.xaml`, `src/MindfulnessReminder.App/BreakWindow.xaml.cs`,
> `src/MindfulnessReminder.App/SettingsWindow.xaml.cs`,
> `src/MindfulnessReminder.App/AboutWindow.xaml`,
> `src/MindfulnessReminder.App/WpfReminderPresenter.cs`, `src/MindfulnessReminder.App/App.xaml.cs`,
> `src/MindfulnessReminder.App/app.manifest`.
> A change to the code this describes means this note is updated in the same task, or deleted with
> the decision it explains.

## Windows the app shows

| window | modality | focus | why |
|---|---|---|---|
| `BreakWindow` | modeless, `Topmost` | takes it | It has to be seen. Shown after a ~600 ms delay because a window created into a freshly unlocked desktop lands behind everything. |
| `SettingsWindow` | **modeless**, not topmost | ordinary | A modal `ShowDialog` disables every other window in the process, so a reminder falling due while it sat open would appear with a dead Close button. Single-instance: reopening raises the existing one. |
| `AboutWindow` | **modeless**, not topmost | ordinary | Same reasoning, and single-instance the same way. Its Close button *is* `IsDefault`, unlike the reminder's: this window was opened on purpose, so Enter closing it is what the user means. |

`BreakWindow` is deliberately **not** `IsDefault` on its Close button, and it swallows Enter
and Space in `OnPreviewKeyDown`. Since the reminder became periodic it arrives mid-work and
takes the focus, and the focused button answers both keys, so the next Enter or Space already
on its way would both dismiss an unread reminder and be lost to whatever was being typed. It
must be *Preview*: plain `KeyDown` bubbles up from the focused button, which would already have
handled the key. A Space swallowed there never presses the button, so its key-up clicks nothing.
Esc still closes it, and so does a click on Close; Alt+F4 and the system menu's Close, which
nobody presses mid-sentence, close it as they close any window. If another key ever turns out
to be likely mid-sentence, the same handler is the place.

`OnKeyDown` marks the Esc handled before it closes the window. An Esc left unhandled goes on,
once every handler has run, to WPF's search for a cancel button, and by then the reminder is
gone and the active window is the one behind it. Measured on 2026-11-27 with a throwaway
program that put an Esc through the input manager: with the focus in `UnlockMessageBox` of a
Settings window behind the reminder, it ended on `CancelButton`, where the next Space or Enter
would have closed Settings and lost the edits; with About behind, on its `CloseButton`. With
the key handled the focus is back in the box, and on the About window itself, as after a
`Close()` with no key. The same program shows Space and Enter leaving the reminder open and
Esc closing it.

See ADR 0060 and ADR 0081; About's own reasons are ADR 0066.

**The scale the windows are drawn at.** The process is per-monitor DPI aware, declared in
`app.manifest` and nowhere in the code: WPF declares the process system-aware as it loads,
before `App.OnStartup` runs, so a call there has no effect (ADR 0086). WPF has its own
per-monitor support, which is expected to draw each window at the scale of its monitor and to
follow a change of scale; of the application's windows only the reminder was looked at. The one
place that works in pixels is `BreakWindow.MoveToPrimaryScreen`. `Screen.WorkingArea` is in physical
pixels and the window's `Left` and `Top` are in units of the window's own scale, so the
placement converts with the window's `CompositionTarget.TransformFromDevice`. That transform is
the scale of the monitor the handle is on, which Windows picks and which is not always the
primary one. Assigning `Left` then carries the window onto the primary monitor, and the change
of scale arrives inside that assignment, before `Top` is assigned: the size in pixels and what
`Left` and `Top` mean change under a placement worked out for the other monitor, and it is
left off-centre. `OnDpiChanged` therefore places the window again, and it queues that
placement on the dispatcher instead of making it: made from inside the change, it is
overwritten when the first placement resumes. The same override is expected to re-centre a
reminder that is open while the user changes the primary monitor's scale; that was not
measured.

Measured on 2026-11-13 with `--preview`, the handle made to start on the second monitor, and a
trace of what the window saw (taken out again):

| Primary, second monitor | No second placement | Placed again inside the change | Queued | Centred is |
| --- | --- | --- | --- | --- |
| 150 %, 100 % | 1110, 570 | not traced | 630, 315 | 630, 315 |
| 100 %, 125 % | 548, 286 | 685, 286 | 740, 390 | 740, 390 |

The figures are the window's top-left corner in pixels. With the primary monitor at 150 % the
reminder measured 660 x 390 pixels in a work area of 1920 x 1020; at 100 %, 440 x 260 in
1920 x 1040. The system-aware 1.5.1 was centred in both rows.

Windows honours the start position in about one run in three, so a run proves something only
when the trace shows a change of scale. Whether the window is drawn for a moment at its first
position before the queued placement runs was not looked at.

**Raising a reminder that is already open.** `BreakWindow` is `Topmost` from its XAML, so its
handle is created always-on-top, above everything open at that moment. A reminder left open
can still end up under another always-on-top window opened later (a browser's
picture-in-picture video). `WpfReminderPresenter.BringToFront` therefore sets
`Topmost` to false and then to true before it calls `Activate()`. Setting it to true alone
does nothing: the property already holds that value, WPF sees no change and makes no call to
Windows. And `Activate()` alone is not enough, since Windows grants the foreground only to a
process with recent input. Measured on 2026-11-13 with two always-on-top WPF windows, the
second covering the first: after `Topmost = true` on the first it was still under the second;
after `false` then `true` it was above. Neither assignment takes the keyboard focus;
`Activate()` asks for it, as it did before. Both windows belonged to one test process: the
raise has not yet been seen against another program's window, nor in the tray copy.

The toggle reorders the window among the ordinary always-on-top windows and no further. Task
Manager set to "Always on top" is not one of them: since Windows 8 being `Topmost` "isn't good
enough any more" for it, and it restarts itself to get above (Raymond Chen, "The Old New
Thing", 2023-05-02). It is therefore expected to go on covering a reminder, which was not
measured, and it is not a way to check the raise.

See ADR 0087.

**Closing a reminder to show another.** Since 2026-11-26 the coordinator can ask for the open
reminder to go: `WpfReminderPresenter.Close` stops a queued show, or forgets the open window
and then closes it, so the `Show` that follows queues a new `BreakWindow` with the new text
behind the usual 600 ms. When and why is in `idle-reminder.md` (ADR 0093). Not yet looked at,
since only a tray start runs it: the 600 ms with no window between the two, and where the
focus goes meanwhile.

The Settings window has a third block since the same day, between the unlock and the periodic
one: a checkbox, the idle minutes with a hint that wraps to two lines, and a message box. The
window sizes itself to its content, so it is taller by that block: 668 DIP where 1.5.1 had 494,
and 697 with a one-line message of a refused Save (measured on 2026-11-26 by a throwaway
program that opened the window of the build). That no longer fits every screen: 1366x768 at
125% and 1920x1080 at 175% leave a work area of about 575 DIP.

Since 2026-12-20 the switch for all reminders, `RemindersCheck`, is on top with a separator under
it, and the window is 722 DIP, 751 with that message (measured the same way that day). It is in
a row of its own above the part that scrolls, so it stays in view with the buttons. The grid
inside the `ScrollViewer` has its `IsEnabled` bound to it, and that greys everything: in WPF a
control is enabled only when its ancestors are, so the rows' own greying, bound or set in code,
goes on under it and is back as it was when the switch is ticked. The grid and not the viewer,
because the wheel does not reach a disabled viewer. Measured with the height limited to 575
DIP: 177 DIP to scroll, and one notch of the wheel moved the content by 48 with the switch on
and off alike.

So the window's `MaxHeight` is the work area, set in its constructor, and its rows are in two
parts. Everything between that switch and the buttons sits in a `ScrollViewer`
(`FieldsScroller`) in the one star row of the outer grid; the message of a refused Save and the buttons are in rows of their own
under it, so they never scroll away. `SizeToContent` still decides the height where it fits,
and then the viewer shows no bar and changes nothing. With the height limited to 575 DIP the
program of 2026-11-26 measured a bar, 122 DIP to scroll then, Save and Cancel in view, and the
retry box scrolled into view when focused, which is how a refused Save shows the box it names.
The bar takes 18 DIP from the width, which is why the two one-line hints now wrap as the idle
one does. `Refuse` also calls `BringIntoView` on the box it names: gaining the focus scrolls a box into
view, but a box that has the focus already, left behind by the wheel, stayed out of it (120 DIP
above the viewport in the same program; at its top edge after the change). The viewer has
`PanningMode="VerticalOnly"`, so a finger drags the content; that was not tried, there being no
touch screen. `SystemParameters.WorkArea` is the primary monitor's: on a second monitor that is
smaller the window can still be too tall, and on a larger one beside a small primary it
scrolls though it would fit. Not looked at: the window on a real small screen, and the bar
under the mouse.

`OnSaveClick` reads the boxes from the top of the window down, so the box a refusal names is
the first that does not read.
