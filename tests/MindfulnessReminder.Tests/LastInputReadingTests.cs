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

using MindfulnessReminder.Core;

namespace MindfulnessReminder.Tests;

/// <summary>
/// Windows stamps the last input with the 32 low bits of its tick count, which start over every
/// 49.7 days; the reading puts the stamp back on the 64-bit count (R-120).
/// </summary>
public class LastInputReadingTests
{
    /// <summary>The figures of the reading taken on 2026-11-26: 15 282 ms after the last input.</summary>
    [Fact]
    public void R120_The_stamp_is_placed_on_the_64_bit_count()
    {
        var reading = LastInputReading.FromTickCounts(453_091_500, 453_076_218);

        Assert.Equal(453_091_500, reading.NowMilliseconds);
        Assert.Equal(453_076_218, reading.LastInputMilliseconds);
        Assert.Equal(TimeSpan.FromMilliseconds(15_282), reading.Idle);
    }

    /// <summary>
    /// Sixty days up: the count no longer fits 32 bits, and the stamp is still its low half.
    /// </summary>
    [Fact]
    public void R120_A_count_past_the_32_bit_range_still_places_the_stamp()
    {
        const long now = 5_184_000_000;
        var stamp = unchecked((uint)(now - 90_000));

        var reading = LastInputReading.FromTickCounts(now, stamp);

        Assert.Equal(now - 90_000, reading.LastInputMilliseconds);
        Assert.Equal(TimeSpan.FromSeconds(90), reading.Idle);
    }

    /// <summary>
    /// The input came just before the low half started over, the reading just after: the
    /// subtraction wraps, and the distance is still right.
    /// </summary>
    [Fact]
    public void R120_A_stamp_from_before_the_32_bit_count_started_over_is_placed_before_it()
    {
        const long now = 4_294_967_296 + 2_000;
        const uint stamp = uint.MaxValue - 2_999;

        var reading = LastInputReading.FromTickCounts(now, stamp);

        Assert.Equal(TimeSpan.FromSeconds(5), reading.Idle);
        Assert.Equal(now - 5_000, reading.LastInputMilliseconds);
    }

    /// <summary>
    /// A stamp later than the count it is compared with would otherwise read as an input 49.7
    /// days old. It cannot be placed, so it is no input: the next reading, whose count has
    /// passed it, reports it.
    /// </summary>
    [Fact]
    public void R120_A_stamp_ahead_of_the_count_is_no_input()
    {
        var reading = LastInputReading.FromTickCounts(453_091_500, 453_091_516);

        Assert.Equal(LastInputReading.NoInput(453_091_500), reading);
    }

    /// <summary>
    /// The reading of a call that failed: its last input is the start of Windows, which no
    /// input a detector has seen is older than, so it is never a new one.
    /// </summary>
    [Fact]
    public void R120_A_reading_of_no_input_puts_the_last_input_at_the_start_of_Windows()
    {
        var reading = LastInputReading.NoInput(453_091_500);

        Assert.Equal(new LastInputReading(453_091_500, 0), reading);
        Assert.False(reading.HasInput);
        Assert.True(new LastInputReading(453_091_500, 453_076_218).HasInput);
    }
}
