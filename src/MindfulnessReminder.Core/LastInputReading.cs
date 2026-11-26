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
/// When the keyboard or the mouse was last used, and what time it is on the same clock: the
/// system tick count, in milliseconds since Windows started (R-120). Both numbers are 64-bit,
/// so they never start over; the wall clock has no part in them.
/// </summary>
/// <param name="NowMilliseconds">The tick count when the reading was taken.</param>
/// <param name="LastInputMilliseconds">
/// The tick count at the last input; at most <paramref name="NowMilliseconds"/>.
/// </param>
public readonly record struct LastInputReading(long NowMilliseconds, long LastInputMilliseconds)
{
    /// <summary>
    /// Half the range of the 32-bit stamp, 24.8 days. A distance above it is not a wait: it is
    /// a stamp later than the count it is compared with, wrapped around.
    /// </summary>
    private const uint HalfRange = 0x8000_0000;

    /// <summary>How long ago the last input was; never negative.</summary>
    public TimeSpan Idle => TimeSpan.FromMilliseconds(Math.Max(0, NowMilliseconds - LastInputMilliseconds));

    /// <summary>
    /// Puts the stamp Windows keeps of the last input on the 64-bit count. The stamp is the 32
    /// low bits of the count as it was at the input, and they start over every 49.7 days, so the
    /// distance is taken in 32 bits, where the wrap cancels out, and subtracted from the count.
    /// </summary>
    /// <param name="tickCount">
    /// The 64-bit tick count, read after the stamp: milliseconds since Windows started.
    /// </param>
    /// <param name="lastInputTick">The stamp, as <c>GetLastInputInfo</c> gives it.</param>
    /// <returns>
    /// The reading. A stamp later than the count, an input that landed between the two calls,
    /// reads as an input now, not as one 49.7 days old.
    /// </returns>
    public static LastInputReading FromTickCounts(long tickCount, uint lastInputTick)
    {
        var distance = unchecked((uint)tickCount - lastInputTick);

        return distance >= HalfRange
            ? InputNow(tickCount)
            : new LastInputReading(tickCount, tickCount - distance);
    }

    /// <summary>
    /// The reading of a source that cannot say when the last input was: an input now, so that
    /// nobody is ever taken for away on the word of a call that failed.
    /// </summary>
    /// <param name="tickCount">The 64-bit tick count: milliseconds since Windows started.</param>
    /// <returns>A reading whose last input is its own moment.</returns>
    public static LastInputReading InputNow(long tickCount) => new(tickCount, tickCount);
}
