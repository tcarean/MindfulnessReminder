# 0091. Two lines of the reminder fit at full size, and Close keeps one height

Date: 2026-11-26
Status: accepted 2026-11-26

## Context

ADR 0058 keeps the reminder window at 440 x 260 and scales down a message that does not fit.
Its sources say that three lines are "one more than fits above the Close button", so that two
fit. The review of 2026-11-13 doubted it by arithmetic (U4), and on 2026-11-26 it was measured
on the build of `551ab70`, with `--preview`, the rectangles read through UI Automation, the
monitor at 100 %:

| Message | Height it needs | Scale, `Close` focused | Scale, not focused |
| --- | --- | --- | --- |
| one line | 40 | 1.000 | 1.000 |
| two lines | 79.6 | 0.892 | 0.946 |

The row of the message was what the window leaves after its margins (36 and 60), the dot (14),
the button and the margins of the `Viewbox` (22 and 14): 75 with the button 39 high, and 71
with the button 43 high, which it was while it had the focus, its template giving it a border
2 thick only then. So only one line was drawn at full size, and a longer message changed size
on screen as the focus came and went (CR-21). The owner chose, on 2026-11-26, to make two
lines fit.

## Decision

- The margins of the `Viewbox` in `BreakWindow.xaml` are 15 above and 10 below, which leaves
  the row 82 high: two lines, 79.6, are drawn at full size, and three are still scaled down.
- The border of `Close` is always 2 thick, transparent without the focus and `#8FD6C6` with
  it. The button is 43 high in both states, so the row of the message has one height.
- The window stays 440 x 260 (ADR 0058).

## Alternatives rejected

- **Keeping the scaling and only stopping the rescale** (the constant border alone, and the
  texts corrected to say that one line fits). A message of two lines would stay smaller than
  the default one for want of 9 px.
- **A taller window.** ADR 0058 fixed its size, and its place is computed from it (R-070).
- **A smaller type for every message.** The default message would change for the sake of the
  longer ones.
- **Taking the 9 px from the margin of the window's content** (32 above the dot, 28 under the
  button). The dot and the button would move for every message; the margins of the text move
  only the text, and a one-line message by 1.5 px.

## Consequences

- A one-line message is drawn 1.5 px higher than before. The button is the size it was in
  each state, the 2 px that are transparent without the focus being the 2 px the focused
  border took, and without the focus it sits 2 px higher than it did, where it sits with the
  focus: it no longer moves as the focus changes. Seen in captures of both builds, with and
  without the focus.
- The slack is 2.4 px. A change to the type, the block's width or any margin of that column
  is measured again before it is merged.
- Guards: none by test (ADR 0042). Measured on the worktree build after the change, both
  focus states read from the trace: one line and three messages of two lines at 1.000, the
  button 43 high with and without the focus, fifty `W` (five lines) at 0.416. Looked at in a
  capture of `--preview`, at 100 % only; another scale of the monitor was not looked at.
