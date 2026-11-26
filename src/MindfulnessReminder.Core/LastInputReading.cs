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
/// The tick count at the last input; at most <paramref name="NowMilliseconds"/>, and 0, the
/// start of Windows, when the reading knows of none (<see cref="NoInput"/>).
/// </param>
public readonly record struct LastInputReading(long NowMilliseconds, long LastInputMilliseconds)
{
    /// <summary>
    /// Half the range of the 32-bit stamp, 24.8 days. A distance above it is not a wait: it is
    /// a stamp later than the count it is compared with, wrapped around.
    /// </summary>
    private const uint HalfRange = 0x8000_0000;

    /// <summary>
    /// Whether the reading knows when the last input was; <c>false</c> for
    /// <see cref="NoInput"/>, whose <see cref="Idle"/> is the time since Windows started and
    /// says nothing about the user.
    /// </summary>
    public bool HasInput => LastInputMilliseconds > 0;

    /// <summary>
    /// How long ago the last input was; never negative. Only meaningful while
    /// <see cref="HasInput"/> is true.
    /// </summary>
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
    /// The reading. A stamp that cannot be placed, one later than the count or 24.8 days or
    /// more before it, is <see cref="NoInput"/>, not an input 49.7 days old: a stamp that was
    /// only ahead is placed by the next reading, whose count has passed it.
    /// </returns>
    public static LastInputReading FromTickCounts(long tickCount, uint lastInputTick)
    {
        var distance = unchecked((uint)tickCount - lastInputTick);

        return distance >= HalfRange
            ? NoInput(tickCount)
            : new LastInputReading(tickCount, tickCount - distance);
    }

    /// <summary>
    /// The reading of a source that cannot say when the last input was. It knows of no input:
    /// the last one is put at the start of Windows, which nothing a detector has seen is older
    /// than, so the reading is never a new input. An input "now" would be the opposite: after
    /// a long silence that is exactly what a return from idle looks like.
    /// </summary>
    /// <param name="tickCount">The 64-bit tick count: milliseconds since Windows started.</param>
    /// <returns>A reading whose last input is 0 and whose <see cref="HasInput"/> is false.</returns>
    public static LastInputReading NoInput(long tickCount) => new(tickCount, 0);
}
