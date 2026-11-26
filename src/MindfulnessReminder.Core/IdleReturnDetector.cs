// SPDX-License-Identifier: GPL-3.0-or-later
//
// Copyright (C) 2026 Tudor Carean
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <https://www.gnu.org/licenses/>.

namespace MindfulnessReminder.Core;

/// <summary>
/// Says when the user comes back, and after how long (R-120). It keeps the moment the user was
/// last known to be there and, when a reading shows an input newer than the last one it saw,
/// reports the stretch that input ended. Whether the stretch is long enough to be "idle" is the
/// caller's to say, with the minutes of the settings.
///
/// Every number is a millisecond on the system tick count, the clock Windows stamps an input
/// with. Nothing here counts ticks of a timer or reads the wall clock, so a tick that came late,
/// a sleep and a clock that was set do not change what is measured (ADR 0092).
/// </summary>
public sealed class IdleReturnDetector
{
    /// <summary>The stamp of the newest input seen; <c>null</c> before the first reading.</summary>
    private long? _lastInput;

    /// <summary>
    /// When the user was last known to be there: the latest of the last input, the last
    /// <see cref="MarkPresent"/> and the last <see cref="Reset"/>.
    /// </summary>
    private long _presentSince;

    /// <summary>
    /// Starts measuring anew, at an unlock, at a save of the settings and at the start: the
    /// stretch begins at the reading's own moment, and the input it already knows of is not
    /// reported later.
    /// </summary>
    /// <param name="reading">The reading taken now.</param>
    public void Reset(LastInputReading reading)
    {
        _lastInput = reading.LastInputMilliseconds;
        _presentSince = reading.NowMilliseconds;
    }

    /// <summary>
    /// Records that the user is there without having touched anything: a call, a film in full
    /// screen. The stretch starts anew at that moment; a moment before the one already kept
    /// changes nothing.
    /// </summary>
    /// <param name="nowMilliseconds">The moment, on the system tick count.</param>
    public void MarkPresent(long nowMilliseconds)
        => _presentSince = Math.Max(_presentSince, nowMilliseconds);

    /// <summary>
    /// Looks at a reading and, when it shows an input newer than the last one seen, reports the
    /// stretch that input ended, which then starts anew at the input.
    /// </summary>
    /// <param name="reading">The reading taken now.</param>
    /// <returns>
    /// How long the user had not been known to be there when the input came, zero or more;
    /// <c>null</c> when the reading shows no new input, and for the first reading of a detector
    /// that was never <see cref="Reset"/>, which only starts the measuring.
    /// </returns>
    public TimeSpan? Observe(LastInputReading reading)
    {
        if (_lastInput is not { } last)
        {
            Reset(reading);
            return null;
        }

        if (reading.LastInputMilliseconds <= last)
        {
            return null;
        }

        var stretch = Math.Max(0, reading.LastInputMilliseconds - _presentSince);

        _lastInput = reading.LastInputMilliseconds;
        MarkPresent(reading.LastInputMilliseconds);

        return TimeSpan.FromMilliseconds(stretch);
    }
}
