# 0095. A `--detect` duration of any length is a number, and is cut to ten minutes

Date: 2026-11-27
Status: accepted 2026-11-27

## Context

The second review of the application (`docs/reviews/2026-11-27-second-application-code-review.md`,
CR-02). R-082 says that a duration above ten minutes is cut to ten, and that the single reading
is for a value that is "not a whole number above 0". `CommandLineSwitches.Seconds` read the
value with `int.TryParse`, which fails above 2,147,483,647, so `--detect 99999999999` took one
reading where `--detect 2147483647` watched for ten minutes. The review left the choice to the
owner and recommended reading the digits as a `long`; the other two it listed were to treat a
run of digits that does not fit as the cap, and to say in the row, as R-051 does for a stored
number, that a number that does not fit is one that does not parse.

On 2026-11-27 the owner chose that a whole number above 0 of any length is cut to ten minutes.

## Decision

`Seconds` reads the value with `BigInteger.TryParse`, with the styles and the culture it had: a
whole number above 0 is a duration however many digits it has, and above 600 it is ten minutes.
`System.Numerics` is part of the shared framework; no package is added (ADR 0041).

## Alternatives rejected

- **A `long`, the review's recommendation.** Three lines too, and the same fault nineteen digits
  further out: a number of twenty digits would still take one reading.
- **Counting the digits by hand, or catching the overflow.** A second reading of the number
  beside the framework's, for what one call does.
- **Rewording R-082 as R-051 was reworded (ADR 0090, Q4).** A stored number that does not fit
  has a default to fall back on, and the default is a sane setting. Here the fallback is the
  single reading, the opposite of the long watch that a large number asks for, and it would end
  a run meant to last before the thing to be watched has been started.

## Consequences

- R-051 and R-082 now differ, and R-082 says so: a stored number too large for a 32-bit integer
  reads as its default, a `--detect` number that large is cut to ten minutes.
- Guards: the rows `99999999999`, `--detect=2147483648`, a number of thirty digits and
  `-99999999999` of
  `R082_A_duration_that_is_not_a_whole_number_above_zero_is_one_reading_and_ten_minutes_is_the_most`.
