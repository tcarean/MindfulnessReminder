# 0090. The answers to the questions of the first review

Date: 2026-11-26
Status: accepted 2026-11-26

## Context

The review of 2026-11-13 (`docs/reviews/2026-11-13-application-code-review.md`) left nine
questions for the owner, each with a recommendation. Q1 was answered that day (ADR 0085). On
2026-11-26 the owner answered Q2 to Q9 together: the recommendation, each time. Four answers
change what the application does, two change only what a requirement row says, and two leave
everything as it is. They are one record because they were one answer; each keeps its number
from the review.

## Decision

- **Q2. R-025 promises what the guard does.** `IntervalSchedule.TryConsumeDue` reads a
  deadline further away than the span it was armed with as a clock moved back. A jump smaller
  than the time gone since the deadline was armed leaves the deadline within that span, and
  the reminder is postponed by as much. The row now says so; the code is unchanged.
- **Q3. A clock moved back gets a line in the decision log.** The tick that finds the
  countdown restarted by a jump writes `Clock moved back: countdown restarted`, during a hold
  or not. R-112 also cites R-023, not R-025, for the periodic reminder that finds its window
  open.
- **Q4. A stored number too large for a 32-bit integer is one that does not parse.** It reads
  as the default and is named under `defaults used for`; R-051 says so. The code is unchanged.
- **Q5. A blank or over-long stored message is named in the `Settings loaded` line.** A
  message that reads as the default text without saying it joins the `defaults used for`
  list, in reading order. An over-long one adds `; cut <name> <length read> -> <length kept>`
  after the clamps, the lengths in UTF-16 units after trimming. A message that is only trimmed
  adds nothing, and an over-long one of which the cut leaves nothing is named among the
  defaults only.
- **Q6. A message made only of invisible characters stays accepted.** `NormalizeMessage` and
  `IsMessageAcceptable` go on asking `char.IsWhiteSpace`.
- **Q7. The balloon of a `--restarted` start names who restarted it.** It reads
  `Restarted by Windows. If an error caused it, the details are in the Windows Application log.`
- **Q8. A change of any checkbox of Settings clears the complaint**, as an edit of a text box
  already did.
- **Q9. A character made of several code points can still be cut between them.** The cut at
  50 stays a cut of UTF-16 units that never leaves half a surrogate pair (ADR 0088).

## Alternatives rejected

- **Q2: making the guard catch a small jump.** The wall clock alone cannot tell a clock set
  back 15 minutes from 15 minutes not yet waited. Telling them apart takes a count of elapsed
  time beside it, and a count of ticks was rejected because every sleep would stretch the
  interval (ADR 0047).
- **Q3: leaving the jump without a line.** A hold then ends in the file with nothing after
  it, and the next reminder comes at a time no line explains.
- **Q4: reading a number that does not fit as the nearest bound.** `99999999999` would read as
  480 like `99999` does. It needs a second parse for a value only a hand edit can produce.
- **Q5: one wording for both cases, or a line of their own.** A blank message did fall back to
  its default, which is what the existing list names; a cut is a different thing and reads
  like a clamp. A second line at start would break "one line per event" (R-110).
- **Q6: refusing U+200B, U+FEFF and their like.** It takes a deliberate paste to save such a
  message, and a list of invisible characters is never complete.
- **Q7: keeping `Restarted after an error.`** Windows also restarts the copy after a hang and
  after an installer closed it (R-100), and the balloon then pointed to a log with nothing in
  it.
- **Q8: clearing the complaint only on typing.** Unticking a reminder or a pause resolves the
  complaint about its box, and the line stayed on screen until the next Save.
- **Q9: backing the cut off to a text-element boundary (`StringInfo`).** It needs such a
  character exactly at the 50th unit, and the result is one odd symbol at the end.

## Consequences

- The decision log has one new line and the `Settings loaded` line one new suffix; a reader
  of an older log finds neither.
- `README.md` quotes the balloon, so it changes with Q7.
- Guards: `R025_A_jump_back_smaller_than_the_time_gone_leaves_the_deadline_where_it_was`
  (Q2); `R112_A_clock_moved_back_logs_that_the_countdown_restarted`,
  `R112_A_clock_moved_back_during_a_hold_logs_the_restart_after_the_hold` (Q3);
  `R051_A_number_too_large_for_an_integer_reads_as_the_default` (Q4);
  `R113_A_blank_stored_message_is_named_among_the_defaults`,
  `R113_An_over_long_stored_message_is_reported_as_cut`,
  `R113_A_message_that_is_only_trimmed_adds_nothing`,
  `R113_An_over_long_message_of_which_nothing_is_kept_is_named_among_the_defaults_only` (Q5).
  None for Q7 and Q8, which are in the App project (ADR 0042).
