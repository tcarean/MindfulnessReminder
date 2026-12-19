# 0102. The dark theme takes the blue-grey neutrals of Home Productivity Tracker

Date: 2026-12-19
Status: accepted 2026-12-19

## Context

The dark theme of Settings, About and the tray menu (ADR 0064, ADR 0065) had neutrals with a
green cast, chosen to echo the light card of the reminder. The owner's other tray app, Home
Productivity Tracker, has a dark theme with the same keys for the neutrals the two share, a
`DarkMenuRenderer` with the same colour fields, and the same teal accent, `#2A7A6E`, but
blue-grey neutrals. Its theme has keys this one does not need, and its renderer draws a
disabled item's text itself where this one leaves it to the base renderer. The owner
asked, in chat on 2026-12-19, for this app's dark theme to have the shade of that one.

## Decision

The twelve neutral brushes of `Theme/DarkTheme.xaml` and the six neutral colours of
`DarkMenuRenderer` take Home Productivity Tracker's values, key for key:

| brush | was | now |
|---|---|---|
| `WindowBackgroundBrush`, menu background | `#1B211F` | `#191C28` |
| `SurfaceBrush`, menu hover | `#2A302E` | `#242838` |
| `SurfaceHoverBrush` | `#343B39` | `#2E3348` |
| `SurfacePressedBrush` | `#202624` | `#1D202D` |
| `SurfaceDisabledBrush` | `#232826` | `#202330` |
| `ControlBorderBrush`, menu border | `#3A423F` | `#363B51` |
| `ControlBorderHoverBrush` | `#4E5854` | `#4A516D` |
| `ControlBorderDisabledBrush` | `#2E3634` | `#2A2E3F` |
| `SeparatorBrush`, menu separator | `#333B38` | `#2E3346` |
| `TextPrimaryBrush`, menu text | `#E6EAE8` | `#E5E7EF` |
| `TextSecondaryBrush` | `#9AA6A2` | `#959CB7` |
| `TextDisabledBrush`, menu disabled text | `#5E6A66` | `#585F7B` |

The accent, its hover, pressed and focus shades, and the error colour were already the same in
both apps and do not change. Only colours are copied, no code: a disabled tray item, of which
there is none today, still has its text drawn in the system's grey by the base renderer, not
in `#585F7B`. The reminder window stays light and is not touched (ADR 0060).

## Alternatives rejected

- **Keep the green cast.** The owner asked for the change.
- **A palette shared between the two apps.** They are separate repositories with no common
  package, and this one takes no package beyond NLog (ADR 0097); the values are copied, as the
  menu already copies the XAML (ADR 0064).

## Consequences

The dark windows and the tray menu of the two apps read as one family; the light reminder card
keeps its green cast, which is now its own rather than the theme's. A later change of shade in
Home Productivity Tracker does not reach this app by itself: it is copied here by hand, in the
XAML and in `DarkMenuRenderer` together.
