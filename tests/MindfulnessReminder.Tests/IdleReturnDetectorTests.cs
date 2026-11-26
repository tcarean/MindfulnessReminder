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
/// What idle is (R-120): the distance between two inputs on the system tick count, counted from
/// the moment the user was last known to be there. The numbers are milliseconds on that count;
/// no timer and no wall clock are involved, which is the point.
/// </summary>
public class IdleReturnDetectorTests
{
    private const long Start = 453_000_000;

    private static readonly long Minute = (long)TimeSpan.FromMinutes(1).TotalMilliseconds;

    private readonly IdleReturnDetector _detector = new();

    [Fact]
    public void R120_An_input_after_a_stretch_reports_how_long_the_stretch_was()
    {
        _detector.Reset(new LastInputReading(Start, Start));

        var stretch = _detector.Observe(new LastInputReading(Start + 25 * Minute + 300, Start + 25 * Minute));

        Assert.Equal(TimeSpan.FromMinutes(25), stretch);
    }

    [Fact]
    public void R120_A_reading_with_no_new_input_reports_nothing()
    {
        _detector.Reset(new LastInputReading(Start, Start));

        Assert.Null(_detector.Observe(new LastInputReading(Start + Minute, Start)));
        Assert.Null(_detector.Observe(new LastInputReading(Start + 40 * Minute, Start)));
    }

    /// <summary>
    /// Each input ends the stretch before it and starts the next: someone typing is never away,
    /// however long the typing goes on.
    /// </summary>
    [Fact]
    public void R120_Each_input_starts_the_next_stretch()
    {
        _detector.Reset(new LastInputReading(Start, Start));

        var first = _detector.Observe(new LastInputReading(Start + 15 * Minute, Start + 15 * Minute));
        var second = _detector.Observe(new LastInputReading(Start + 30 * Minute, Start + 30 * Minute));

        Assert.Equal(TimeSpan.FromMinutes(15), first);
        Assert.Equal(TimeSpan.FromMinutes(15), second);
    }

    /// <summary>
    /// A film or a call with no input: the reading that found it starts the stretch anew, so the
    /// input that follows ended a short one.
    /// </summary>
    [Fact]
    public void R120_A_moment_the_user_was_known_to_be_there_starts_the_stretch_anew()
    {
        _detector.Reset(new LastInputReading(Start, Start));

        _detector.MarkPresent(Start + 89 * Minute);
        var stretch = _detector.Observe(new LastInputReading(Start + 90 * Minute, Start + 90 * Minute));

        Assert.Equal(TimeSpan.FromMinutes(1), stretch);
    }

    [Fact]
    public void R120_A_moment_before_the_last_input_does_not_move_the_stretch_back()
    {
        _detector.Reset(new LastInputReading(Start, Start));
        _detector.Observe(new LastInputReading(Start + 10 * Minute, Start + 10 * Minute));

        _detector.MarkPresent(Start + 5 * Minute);
        var stretch = _detector.Observe(new LastInputReading(Start + 30 * Minute, Start + 30 * Minute));

        Assert.Equal(TimeSpan.FromMinutes(20), stretch);
    }

    /// <summary>
    /// An unlock: whatever came before it is forgotten, the inputs made at the lock screen
    /// included, and the stretch starts at the reading's "now".
    /// </summary>
    [Fact]
    public void R120_A_reset_starts_the_stretch_at_its_own_moment()
    {
        _detector.Reset(new LastInputReading(Start, Start));

        _detector.Reset(new LastInputReading(Start + 60 * Minute, Start + 15 * Minute));

        Assert.Null(_detector.Observe(new LastInputReading(Start + 60 * Minute + 1000, Start + 15 * Minute)));
        Assert.Equal(
            TimeSpan.FromSeconds(5),
            _detector.Observe(new LastInputReading(Start + 60 * Minute + 5000, Start + 60 * Minute + 5000)));
    }

    /// <summary>
    /// The input a reset already knew of is not a new one, even when the reset came after it.
    /// </summary>
    [Fact]
    public void R120_An_input_made_before_a_reset_is_not_reported_after_it()
    {
        _detector.Reset(new LastInputReading(Start + 30 * Minute, Start + 30 * Minute - 200));

        Assert.Null(_detector.Observe(new LastInputReading(Start + 31 * Minute, Start + 30 * Minute - 200)));
    }

    /// <summary>A detector nobody reset has nothing to measure from: its first reading is one.</summary>
    [Fact]
    public void R120_The_first_reading_of_a_detector_that_was_never_reset_reports_nothing()
    {
        Assert.Null(_detector.Observe(new LastInputReading(Start + 90 * Minute, Start + 90 * Minute)));
        Assert.Equal(
            TimeSpan.FromMinutes(2),
            _detector.Observe(new LastInputReading(Start + 92 * Minute, Start + 92 * Minute)));
    }

    [Fact]
    public void R120_A_stamp_older_than_the_last_one_seen_reports_nothing()
    {
        _detector.Reset(new LastInputReading(Start, Start));
        _detector.Observe(new LastInputReading(Start + 10 * Minute, Start + 10 * Minute));

        Assert.Null(_detector.Observe(new LastInputReading(Start + 40 * Minute, Start + 9 * Minute)));
    }

    /// <summary>
    /// A reading that could not get the stamp knows of no input. It is not a return, and it
    /// does not end the stretch: the input that does come reports all of it.
    /// </summary>
    [Fact]
    public void R120_A_reading_of_no_input_reports_nothing_and_leaves_the_stretch_running()
    {
        _detector.Reset(new LastInputReading(Start, Start));

        Assert.Null(_detector.Observe(LastInputReading.NoInput(Start + 40 * Minute)));

        var stretch = _detector.Observe(new LastInputReading(Start + 45 * Minute, Start + 45 * Minute));

        Assert.Equal(TimeSpan.FromMinutes(45), stretch);
    }

    /// <summary>
    /// A detector reset on such a reading has seen no stamp: the first one it is shown is older
    /// than the reset and ends a stretch of nothing, and the measuring goes on from the reset.
    /// </summary>
    [Fact]
    public void R120_A_reset_on_a_reading_of_no_input_measures_from_the_reset()
    {
        _detector.Reset(LastInputReading.NoInput(Start));

        Assert.Equal(TimeSpan.Zero, _detector.Observe(new LastInputReading(Start + 1_000, Start - 5_000)));
        Assert.Equal(
            TimeSpan.FromMinutes(25),
            _detector.Observe(new LastInputReading(Start + 25 * Minute, Start + 25 * Minute)));
    }

    /// <summary>An input stamped before the moment the stretch started ended a stretch of nothing.</summary>
    [Fact]
    public void R120_An_input_stamped_before_the_stretch_started_reports_no_time()
    {
        _detector.Reset(new LastInputReading(Start, Start));
        _detector.MarkPresent(Start + 10 * Minute);

        var stretch = _detector.Observe(new LastInputReading(Start + 10 * Minute, Start + 10 * Minute - 500));

        Assert.Equal(TimeSpan.Zero, stretch);
    }
}
