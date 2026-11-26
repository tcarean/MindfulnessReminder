# 0093. A return, by an unlock or from idle, shows its reminder in place of one left open and restarts the countdown

Date: 2026-11-26
Status: accepted 2026-11-26
Supersedes: 0049 in part (an unlock raising a reminder already on screen); 0055 in part (the already-showing raise below the unlock gate); 0056 in part (an unlock over an open reminder leaving it its text)

## Context

With a reminder for the return from idle (ADR 0092), a user who walks away meets two
reminders: the periodic one, which fell due over an empty chair and is still on screen, and
the one of the return. Until now a reminder that found another open raised it and left it its
text (ADR 0049, ADR 0056), so the user who came back was shown the periodic text, and without
a restart of the countdown the periodic reminder could follow the return's within minutes.
The owner asked on 2026-11-26 that a return restart the countdown of the periodic reminder,
"the purpose is not to bombard the user", and that a reminder already on screen be closed, two
never being open at once; and, asked which reminders that covers, answered: any open one.

## Decision

- A return is an unlock or a return from idle. Every return puts a whole interval on the
  periodic countdown, whether its own reminder is on or off, shown or skipped. The unlock did
  so already (ADR 0048); the return from idle now does too.
- When the reminder of a return is to be shown and a reminder is open, or queued in the show
  delay, the open one is closed (`IReminderPresenter.Close`) and the return's is shown in its
  place, whichever reminder was open.
- The order below the switch of the return's reminder is: the debounce, the pauses, the
  window. Within the debounce of the last reminder shown an open window is raised and keeps
  its text, which is where the second unlock event of one unlock ends (ADR 0049); a return a
  pause holds back is skipped (ADR 0052) and leaves an open window as it is; so does a return
  whose reminder is switched off.
- A periodic reminder that falls due over an open window still raises it and leaves it its
  text (ADR 0056).
- A return from idle whose own input closed the open reminder shows nothing more: a reminder
  open at the previous tick and gone at the tick that sees the return has met the user who is
  back. It is looked at after the debounce and before the pauses, and the countdown restarts
  all the same.
- An idle reminder that a lock follows within the debounce is closed at the lock, and does
  not hold the unlock that follows to the debounce: the input that brought it was the one
  that locked the workstation, seen by a tick before the lock arrived.

Both of the last two came out of the review of the branch on 2026-11-26, before the merge; the
owner accepted them as proposed.

## Alternatives rejected

- **Raising the open reminder, as before.** The user who comes back reads the periodic text,
  and the message of the return is never seen when a periodic reminder happened to be open.
- **Closing only a periodic reminder.** What the owner first described; asked, the owner
  chose one rule for every open reminder.
- **Changing the open window's text in place.** The window would not be raised again by the
  show delay, which exists so that it lands on top after an unlock (ADR 0060), and
  `BringToFront` would have to take a text (ADR 0056).
- **Closing the open reminder before the pauses are asked.** A return during a call would
  close a window and open none, or open one over the call.
- **Not showing a periodic reminder while the user is away.** Not asked for; the reminder
  shown over an empty chair is replaced at the return, which serves the same end.
- **Showing the idle reminder after the user closed the open one.** The first key of someone
  who is back is often the Esc that closes what is on screen; a second reminder a second later
  is what a return is meant to spare them.
- **A close stamp from the presenter, to know who closed the window.** The coordinator
  already sees `IsShowing` on every tick; comparing two ticks needs no new member of
  `IReminderPresenter`, and a second is as fine as the tick that sees the return.
- **Not reading the input on the tick before a lock.** The lock arrives when Windows sends
  it; the tick cannot know one is on its way.

## Consequences

- After the debounce an unlock no longer raises an open reminder: it replaces it, and the
  activity monitor is read once before it does, where the raise read nothing.
- A replaced window is closed and its successor opens after the show delay, so for 600 ms
  there is none.
- A reminder that vanished within a second for another reason than the user (none is known)
  would also count as closed by the return.
- The lock case was reasoned from the code, not observed: how long after Win+L, or after the
  input that ends a screen saver into a lock, Windows raises the lock is not measured.
- Guards: `R012_A_later_unlock_closes_an_open_reminder_and_shows_the_unlock_reminder`,
  `R012_A_second_unlock_within_the_debounce_raises_the_open_reminder`, the `R122_` and `R124_`
  tests of `ReminderCoordinatorTests`, and its `R123_A_lock_...` and `R123_The_unlock_after_...`
  tests for the lock. `WpfReminderPresenter.Close` has no test (ADR 0042) and
  is seen only in a tray start.
