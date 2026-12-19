# The dark theme

> Moved unchanged on 2026-10-09 (ADR 0035) from `CLAUDE.md`, "The dark theme". Where a paragraph
> became a decision record, its number is given after it. **Covers:**
> `src/MindfulnessReminder.App/Theme/DarkTheme.xaml`,
> `src/MindfulnessReminder.App/ImmersiveDarkMode.cs`,
> `src/MindfulnessReminder.App/DarkMenuRenderer.cs`,
> `src/MindfulnessReminder.App/SettingsWindow.xaml`,
> `src/MindfulnessReminder.App/SettingsWindow.xaml.cs`,
> `src/MindfulnessReminder.App/AboutWindow.xaml`, `src/MindfulnessReminder.App/AboutWindow.xaml.cs`,
> `src/MindfulnessReminder.App/TrayIconHost.cs`, `src/MindfulnessReminder.App/App.xaml.cs`. A change
> to the code this describes means this note is updated in the same task, or deleted with the
> decision it explains.

## The dark theme

Added in 1.3.0. The Settings window, About and the tray menu are dark. **`BreakWindow` is
deliberately not**, and keeping it that way is the constraint the rest of this section is
arranged around.

**The theme is merged per window, never into `Application.Resources`.** `DarkTheme.xaml`
holds implicit styles — `TextBox`, `CheckBox`, `Button`, `TextBlock`, no `x:Key` — so an
application-wide merge would repaint the reminder with them. Merging it into each window
that wants it makes the exclusion structural instead of something to remember. `AboutWindow`
was the second to take it, and taking it cost one `MergedDictionaries` block. A third dark
window follows the same pattern; **do not promote the dictionary to the application** on the
grounds that it is now in two places.

See ADR 0064.

**Three surfaces, three mechanisms, and nothing shared between them:**

| surface | mechanism |
|---|---|
| the client area | `Theme/DarkTheme.xaml`, merged into `SettingsWindow` and `AboutWindow` |
| the title bar | `ImmersiveDarkMode.Apply`, from each window's `OnSourceInitialized` |
| the tray menu | `DarkMenuRenderer`, applied in `TrayIconHost`'s constructor |

The menu is Windows Forms, so no WPF resource reaches it and the palette is repeated in
`DarkMenuRenderer` as `Color` literals. That duplication is the price of the hybrid design.
Do not "fix" it by moving the palette into Core: a palette is presentation, and Core holds
rules.

See ADR 0064.

**The neutrals are Home Productivity Tracker's.** The backgrounds, lines and text are the
blue-grey of the owner's other tray app, copied key for key; the teal accent was already common
to both. A change of shade changes the XAML and `DarkMenuRenderer` together, the menu's
background, hover, border, separator and texts being the XAML's window background, surface,
control border, separator and texts.

See ADR 0102.

Rules that are easy to break:

- **Every template carries its own disabled trigger.** The stock greying belongs to the
  stock template, and replacing the template throws it away silently — no test fails. The
  interval panel reading as unavailable while the periodic reminder is switched off is a
  requirement, not decoration.
- **`TextBlock`'s implicit style has no `Foreground` setter, only a trigger.** It needs none:
  a label inherits the window's colour, and the trigger greys a disabled one. The style does
  not reach the caption of a `CheckBox`: from a window's resources an implicit `TextBlock`
  style stops at a template, so the `TextBlock` a `ContentPresenter` generates for the
  caption has no style, and it greys by inheriting the `Foreground` the `CheckBox`
  template's trigger sets. Merged into `Application.Resources`, which ADR 0064
  forbids, the style would reach the caption, and a setter would then beat the inherited
  grey, leaving bright text beside a greyed box (measured in all three arrangements, CR-22
  of the review of 2026-11-13). The hints are
  the exception, and they carry their colour and their trigger together in `HintTextStyle`,
  because within one style a trigger outranks a setter.
- **`Window.Background` and `Window.Foreground` use `DynamicResource`.** Attributes on the
  `Window` tag are parsed before `Window.Resources` exists, so a `StaticResource` there has
  nothing to find. Everything inside the tree uses `StaticResource` normally.
- **Focus is a border colour, never a border thickness.** Growing a `TextBox` border by a
  pixel nudges the text inside it every time the box is tabbed into.
- **Two button styles rather than one.** A single template would need every hover, pressed
  and focus trigger paired with a second condition asking whether this is the default button.
- **`DwmSetWindowAttribute` failing is not an error.** The attribute is 20 from Windows 10
  build 18985 and 19 on 17763..18984; `Apply` asks for 20, falls back to 19, and then gives
  up. The worst outcome is a light caption, which is not worth a dialog.

See ADR 0065.

**The text boxes carry a context menu of the theme's own.** A `TextBox` with no
`ContextMenu` gets one built by WPF on each right-click, Cut, Copy and Paste in the stock
light templates, and implicit `ContextMenu` and `MenuItem` styles in the theme do not reach
it (measured, ADR 0089). So the theme declares the menu, `TextBoxContextMenu`, and the
implicit `TextBox` style sets it; a window that merges the theme gets it on every text box
with nothing in its own XAML. The parts, in the order the file needs them (a `StaticResource`
is resolved where it is read, so each sits above its first use):

- `DarkContextMenuStyle` and `DarkMenuItemStyle`, keyed, not implicit. The item template is
  for a plain item: a caption and a shortcut, no icon, tick or submenu. The shortcut is a
  `TextBlock` inside the template, which the implicit `TextBlock` style is not relied on to
  reach, so it has its colour set there and the disabled trigger greys it by name.
- `TextBoxContextMenu`: the three items, each with `ApplicationCommands.Cut`, `Copy` or
  `Paste` and with `CommandTarget` bound to the menu's `PlacementTarget`, the box it was
  opened on. Without the target the commands were disabled in a window that was not the
  active one. The menu is one object per window, shared by its boxes, so its items keep the
  enabled state of the last opening until WPF asks the commands again, which it does after
  the click or the key that opens the menu.
- The menu's font is set in its style, the same Segoe UI 13 the two windows carry: a menu
  takes its font from WPF's default style, not from its window (ADR 0089).
- The setter in the `TextBox` style.

A disabled box is expected to open no menu, as before: `ContextMenuService.ShowOnDisabled` is
left at its default. Not looked at.

See ADR 0089.

**About is a window, not a `MessageBox`.** A Win32 dialog cannot be themed, and a white About
box opening out of a dark tray menu reads as a different program. It shows
`LicenseInfo.AboutText` in **one** `TextBlock` rather than laying the banner, the copyright
and the disclaimer out as three: that property is what two tests describe as everything About
shows, in order, and splitting it would leave it displayed nowhere. The notice is the point
of the window; its typography is not.

Opening it also moved out of `TrayIconHost`, which now raises `AboutRequested` exactly as it
raises `SettingsRequested`. Window lifetimes belong to `App`, and the tray host knows about
neither window.

The icon is decoded to its **largest** frame, not its first. An `.ico` holds several sizes and
frame order is not a promise; the window draws at 48 px, and scaling a 16 px frame up is what
makes an About icon look like a mistake. `TrayIconHost.LoadTrayIcon` does the same thing in
the other direction, asking for `SystemInformation.SmallIconSize`.

The remaining `MessageBox` dialogs — the crash report and the `--detect` timeline — stay
light. Both are terminal, in the sense that the app is either dying or exiting straight
after, so neither is worth a window.

See ADR 0066 for About, its opening, the icon and the two dialogs that stay `MessageBox`.

**The scroll bar is the theme's own too.** The Settings window scrolls on a screen too small
for it (`windows.md`), and the system scroll bar is light and 17 DIP wide. The theme has an
implicit `ScrollBar` style: an 8 DIP groove in `SurfaceBrush` with a thumb
(`ScrollBarThumbStyle`) that lightens under the mouse and while dragged, two invisible page
buttons (`ScrollBarPageButtonStyle`) so that a click in the groove scrolls a page, and no
arrows. Its 10 DIP left margin is the gap to the boxes, which exists only while the bar does.
It is written for a vertical bar: nothing in the two windows scrolls sideways, and the text
boxes hide their bars. Each of the three templates carries its disabled trigger, though a bar
with nothing to scroll is not drawn at all. Seen in a capture of the window limited to 575 DIP
on 2026-11-26; not tried with the mouse.
