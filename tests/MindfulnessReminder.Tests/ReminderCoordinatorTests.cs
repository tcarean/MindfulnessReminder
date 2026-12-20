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

public class ReminderCoordinatorTests
{
    private readonly FakeSessionMonitor _monitor = new();
    private readonly FakePresenter _presenter = new();
    private readonly FakeTimer _timer = new();
    private readonly FakeActivityMonitor _activity = new();
    private readonly FakeLastInputSource _input = new();
    private readonly MutableClock _clock = new(new DateTimeOffset(2026, 8, 28, 9, 0, 0, TimeSpan.Zero));
    private readonly FakeDecisionLog _log = new();

    private ReminderCoordinator CreateCoordinator(
        TimeSpan? debounce = null,
        ReminderSettings? settings = null) =>
        new(
            _monitor,
            _presenter,
            _timer,
            settings ?? ReminderSettings.Default,
            _activity,
            _clock,
            debounce ?? ReminderCoordinator.DefaultDebounce,
            ReminderCoordinator.DefaultActivityRefresh,
            _log);

    [Fact]
    public void R010_Start_starts_the_monitor()
    {
        using var coordinator = CreateCoordinator();

        coordinator.Start();

        Assert.True(_monitor.Started);
    }

    /// <summary>
    /// The number of windows cannot tell one subscription from two: a second handler finds the
    /// first one's window open and raises it. So the raise and the log lines are counted too
    /// (CR-12 of the review of 2026-11-13), and each of the three events is raised once: a
    /// tick heard twice raises the countdown event twice, a lock heard twice writes two lines.
    /// </summary>
    [Fact]
    public void R010_Start_twice_subscribes_only_once()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();
        coordinator.Start();

        var changes = 0;
        coordinator.CountdownChanged += (_, _) => changes++;

        _timer.RaiseTick();
        Assert.Equal(1, changes);

        _monitor.RaiseLocked();
        _monitor.RaiseUnlocked();

        Assert.Equal(1, _presenter.ShowCount);
        Assert.Equal(0, _presenter.BringToFrontCount);
        Assert.Equal(
            ["Workstation locked", "Workstation unlocked", "Unlock reminder shown: Ground yourself"],
            _log.Lines);
    }

    [Fact]
    public void R010_An_unlock_shows_the_reminder()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _monitor.RaiseUnlocked();

        Assert.Equal(1, _presenter.ShowCount);
    }

    [Fact]
    public void R011_A_duplicate_unlock_within_the_debounce_window_is_ignored()
    {
        using var coordinator = CreateCoordinator(TimeSpan.FromSeconds(2));
        coordinator.Start();

        _monitor.RaiseUnlocked();
        _presenter.SimulateClosed();
        _clock.Advance(TimeSpan.FromMilliseconds(900));
        _monitor.RaiseUnlocked();

        Assert.Equal(1, _presenter.ShowCount);
    }

    [Fact]
    public void R011_A_later_unlock_shows_the_reminder_again()
    {
        using var coordinator = CreateCoordinator(TimeSpan.FromSeconds(2));
        coordinator.Start();

        _monitor.RaiseUnlocked();
        _presenter.SimulateClosed();
        _clock.Advance(TimeSpan.FromSeconds(2));
        _monitor.RaiseUnlocked();

        Assert.Equal(2, _presenter.ShowCount);
    }

    /// <summary>
    /// A reminder shown "in the future" is not a recent one. Without that, a clock set back an
    /// hour makes every unlock look like a duplicate of the last reminder until the clock has
    /// caught up with it (CR-02 of the review of 2026-11-13).
    /// </summary>
    [Fact]
    public void R011_An_unlock_after_the_clock_moved_back_shows_the_reminder_again()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _monitor.RaiseUnlocked();
        _presenter.SimulateClosed();
        _clock.Advance(TimeSpan.FromHours(-1));
        _monitor.RaiseLocked();
        _monitor.RaiseUnlocked();

        Assert.Equal(2, _presenter.ShowCount);
        Assert.DoesNotContain(_log.Lines, line => line.Contains("one shown", StringComparison.Ordinal));
    }

    /// <summary>
    /// The second unlock event Windows can raise for one unlock: the reminder the first one
    /// showed, still open or still waiting out its delay, is raised and keeps its text.
    /// </summary>
    [Fact]
    public void R012_A_second_unlock_within_the_debounce_raises_the_open_reminder()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _monitor.RaiseUnlocked();
        _clock.Advance(TimeSpan.FromSeconds(1));
        _monitor.RaiseUnlocked();

        Assert.Equal(1, _presenter.ShowCount);
        Assert.Equal(1, _presenter.BringToFrontCount);
        Assert.Equal(0, _presenter.CloseCount);
    }

    /// <summary>
    /// Until 2026-11-26 the open reminder was raised with its text. A return now shows its own
    /// reminder in place of the one left open, so that two are never on screen (R-124).
    /// </summary>
    [Fact]
    public void R012_A_later_unlock_closes_an_open_reminder_and_shows_the_unlock_reminder()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _monitor.RaiseUnlocked();
        _clock.Advance(TimeSpan.FromMinutes(5));
        _monitor.RaiseUnlocked();

        Assert.Equal(2, _presenter.ShowCount);
        Assert.Equal(1, _presenter.CloseCount);
        Assert.Equal(0, _presenter.BringToFrontCount);
        Assert.True(_presenter.IsShowing);
    }

    [Fact]
    public void R010_Unlocks_are_ignored_before_Start()
    {
        using var coordinator = CreateCoordinator();

        _monitor.RaiseUnlocked();

        Assert.Equal(0, _presenter.ShowCount);
    }

    /// <summary>
    /// Both session events are raised after Dispose, and the log is the witness for the lock,
    /// which shows no window whether it is heard or not.
    /// </summary>
    [Fact]
    public void R010_Dispose_unsubscribes_and_disposes_the_monitor()
    {
        var coordinator = CreateCoordinator();
        coordinator.Start();
        coordinator.Dispose();

        _monitor.RaiseUnlocked();
        _monitor.RaiseLocked();

        Assert.Equal(0, _presenter.ShowCount);
        Assert.Empty(_log.Lines);
        Assert.True(_monitor.Disposed);
    }

    /// <summary>
    /// The tick after Dispose comes with the interval gone, so a coordinator still subscribed
    /// to the timer would show a reminder: a tick before the deadline shows nothing either
    /// way and proves no unsubscription (CR-14 of the review of 2026-11-13).
    /// </summary>
    [Fact]
    public void R021_Dispose_stops_and_disposes_the_timer()
    {
        var coordinator = CreateCoordinator();
        coordinator.Start();
        coordinator.Dispose();

        _clock.Advance(TimeSpan.FromMinutes(ReminderSettings.DefaultIntervalMinutes));
        _timer.RaiseTick();

        Assert.True(_timer.Disposed);
        Assert.False(_timer.IsRunning);
        Assert.Equal(0, _presenter.ShowCount);
    }

    [Fact]
    public void R010_Dispose_is_idempotent()
    {
        var coordinator = CreateCoordinator();
        coordinator.Start();

        coordinator.Dispose();
        coordinator.Dispose();

        Assert.Throws<ObjectDisposedException>(coordinator.Start);
    }

    // ---------------------------------------------------------------- periodic reminders

    [Fact]
    public void R020_The_countdown_starts_with_the_app()
    {
        using var coordinator = CreateCoordinator();

        coordinator.Start();

        Assert.True(_timer.IsRunning);
        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
    }

    [Fact]
    public void R021_A_tick_before_the_interval_shows_nothing()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _clock.Advance(TimeSpan.FromMinutes(29));
        _timer.RaiseTick();

        Assert.Equal(0, _presenter.ShowCount);
    }

    [Fact]
    public void R021_The_reminder_appears_once_the_interval_has_passed()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        Assert.Equal(1, _presenter.ShowCount);
    }

    [Fact]
    public void R021_The_periodic_reminder_repeats_every_interval()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        for (var i = 0; i < 3; i++)
        {
            _clock.Advance(TimeSpan.FromMinutes(30));
            _timer.RaiseTick();
            _presenter.SimulateClosed();
        }

        Assert.Equal(3, _presenter.ShowCount);
    }

    /// <summary>
    /// The deadline is spent even when no window can be opened. Without that, every
    /// subsequent tick would find a deadline still in the past and hammer BringToFront.
    /// </summary>
    [Fact]
    public void R023_A_due_reminder_over_an_open_one_raises_it_and_still_re_arms()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _presenter.SimulateShown();

        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();
        _timer.RaiseTick();
        _timer.RaiseTick();

        Assert.Equal(1, _presenter.BringToFrontCount);
        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
    }

    [Fact]
    public void R024_An_unlock_restarts_the_countdown()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _clock.Advance(TimeSpan.FromMinutes(25));
        _monitor.RaiseUnlocked();

        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
    }

    /// <summary>
    /// The requirement, end to end through the coordinator: 10 minutes left, a long lock,
    /// and the periodic reminder is due a full interval after the unlock. The one window
    /// shown along the way is the unlock reminder, not a periodic one.
    /// </summary>
    [Fact]
    public void R024_A_lock_longer_than_the_interval_postpones_the_reminder_to_a_full_interval_after_unlock()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _clock.Advance(TimeSpan.FromMinutes(20));
        _monitor.RaiseLocked();

        // Nothing may be shown behind the lock screen, however long the machine sits there.
        _clock.Advance(TimeSpan.FromHours(3));
        _timer.RaiseTick();
        Assert.Equal(0, _presenter.ShowCount);

        _monitor.RaiseUnlocked();
        _presenter.SimulateClosed();
        Assert.Equal(1, _presenter.ShowCount);   // the unlock reminder

        _clock.Advance(TimeSpan.FromMinutes(29));
        _timer.RaiseTick();
        Assert.Equal(1, _presenter.ShowCount);

        _clock.Advance(TimeSpan.FromMinutes(1));
        _timer.RaiseTick();
        Assert.Equal(2, _presenter.ShowCount);   // the periodic one, 30 min after the unlock
    }

    [Fact]
    public void R024_Many_lock_unlock_cycles_leave_a_full_interval_after_the_last_unlock()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        for (var i = 0; i < 10; i++)
        {
            _clock.Advance(TimeSpan.FromMinutes(11));
            _monitor.RaiseLocked();

            _clock.Advance(TimeSpan.FromMinutes(i * 17));
            _monitor.RaiseUnlocked();
            _presenter.SimulateClosed();
        }

        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
    }

    [Fact]
    public void R024_A_lock_stops_the_timer_and_clears_the_countdown()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _monitor.RaiseLocked();

        Assert.False(_timer.IsRunning);
        Assert.Null(coordinator.Remaining);
    }

    [Fact]
    public void R016_A_lock_never_shows_a_reminder_by_itself()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _monitor.RaiseLocked();

        Assert.Equal(0, _presenter.ShowCount);
    }

    [Fact]
    public void R027_A_disabled_feature_never_shows_a_periodic_reminder_and_runs_no_timer()
    {
        using var coordinator = CreateCoordinator(settings: new ReminderSettings(false, 30));
        coordinator.Start();

        _clock.Advance(TimeSpan.FromHours(6));
        _timer.RaiseTick();

        Assert.Equal(0, _presenter.ShowCount);
        Assert.False(_timer.IsRunning);
        Assert.Null(coordinator.Remaining);
    }

    /// <summary>The two switches are independent; this is one half of that, the other is below.</summary>
    [Fact]
    public void R027_Switching_the_periodic_reminder_off_leaves_the_unlock_reminder_alone()
    {
        using var coordinator = CreateCoordinator(settings: new ReminderSettings(false, 30));
        coordinator.Start();

        _monitor.RaiseUnlocked();

        Assert.Equal(1, _presenter.ShowCount);
        Assert.Null(coordinator.Remaining);
    }

    [Fact]
    public void R026_Applying_settings_restarts_the_countdown_from_zero()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _clock.Advance(TimeSpan.FromMinutes(25));
        coordinator.ApplySettings(new ReminderSettings(true, 10));

        Assert.Equal(TimeSpan.FromMinutes(10), coordinator.Remaining);
        Assert.Equal(new ReminderSettings(true, 10), coordinator.Settings);
    }

    [Fact]
    public void R026_Switching_the_feature_off_stops_the_timer()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        coordinator.ApplySettings(new ReminderSettings(false, 30));

        Assert.False(_timer.IsRunning);
    }

    [Fact]
    public void R026_Switching_the_feature_back_on_starts_the_timer_again()
    {
        using var coordinator = CreateCoordinator(settings: new ReminderSettings(false, 30));
        coordinator.Start();

        coordinator.ApplySettings(new ReminderSettings(true, 45));

        Assert.True(_timer.IsRunning);
        Assert.Equal(TimeSpan.FromMinutes(45), coordinator.Remaining);
    }

    [Fact]
    public void R021_The_countdown_change_event_fires_on_every_tick_and_on_every_reset()
    {
        using var coordinator = CreateCoordinator();

        var changes = 0;
        coordinator.CountdownChanged += (_, _) => changes++;

        coordinator.Start();          // 1
        _timer.RaiseTick();           // 2
        _monitor.RaiseLocked();       // 3
        _monitor.RaiseUnlocked();     // 4

        Assert.Equal(4, changes);
    }

    /// <summary>
    /// A save that switches the periodic reminder off stops the timer, so no later tick
    /// repairs the tooltip: the save itself has to say that the countdown is gone, or the
    /// tray goes on showing minutes to a reminder that will not come (CR-15 of the review of
    /// 2026-11-13).
    /// </summary>
    [Fact]
    public void R021_A_save_that_switches_the_periodic_reminder_off_raises_the_countdown_change_event()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        var remainingWhenRaised = new List<TimeSpan?>();
        coordinator.CountdownChanged += (_, _) => remainingWhenRaised.Add(coordinator.Remaining);

        coordinator.ApplySettings(new ReminderSettings(false, 30));

        Assert.Equal([null], remainingWhenRaised);
    }

    /// <summary>A periodic reminder counts as shown, so an unlock right after it does not stack.</summary>
    [Fact]
    public void R011_An_unlock_just_after_a_periodic_reminder_is_debounced()
    {
        using var coordinator = CreateCoordinator(TimeSpan.FromSeconds(2));
        coordinator.Start();

        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();
        _presenter.SimulateClosed();

        _monitor.RaiseUnlocked();

        Assert.Equal(1, _presenter.ShowCount);
    }

    // ------------------------------------------------- the two switches and the two messages

    private static readonly ReminderSettings TwoMessages = ReminderSettings.Default with
    {
        UnlockMessage = "Welcome back",
        PeriodicMessage = "Look away from the screen",
    };

    [Fact]
    public void R010_The_unlock_reminder_says_the_unlock_message()
    {
        using var coordinator = CreateCoordinator(settings: TwoMessages);
        coordinator.Start();

        _monitor.RaiseUnlocked();

        Assert.Equal(new[] { "Welcome back" }, _presenter.Messages);
    }

    [Fact]
    public void R021_The_periodic_reminder_says_the_periodic_message()
    {
        using var coordinator = CreateCoordinator(settings: TwoMessages);
        coordinator.Start();

        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        Assert.Equal(new[] { "Look away from the screen" }, _presenter.Messages);
    }

    /// <summary>The other half of independence: the unlock switch alone silences the unlock.</summary>
    [Fact]
    public void R013_Switching_the_unlock_reminder_off_shows_nothing_on_unlock()
    {
        using var coordinator = CreateCoordinator(
            settings: ReminderSettings.Default with { UnlockEnabled = false });
        coordinator.Start();

        _monitor.RaiseUnlocked();

        Assert.Equal(0, _presenter.ShowCount);
    }

    /// <summary>
    /// The restart on unlock belongs to the periodic reminder, not to the unlock one, so the
    /// unlock switch must not be allowed to skip it: with 10 minutes left before a lock, the
    /// next reminder is still a whole interval after the unlock.
    /// </summary>
    [Fact]
    public void R013_Switching_the_unlock_reminder_off_still_restarts_the_countdown_on_unlock()
    {
        using var coordinator = CreateCoordinator(
            settings: ReminderSettings.Default with { UnlockEnabled = false });
        coordinator.Start();

        _clock.Advance(TimeSpan.FromMinutes(20));
        _monitor.RaiseLocked();
        _clock.Advance(TimeSpan.FromHours(3));
        _monitor.RaiseUnlocked();

        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
        Assert.True(_timer.IsRunning);

        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        Assert.Equal(1, _presenter.ShowCount);
    }

    /// <summary>A reminder that is not going to appear has no reason to walk the registry.</summary>
    [Fact]
    public void R013_An_unlock_with_the_unlock_reminder_off_does_not_read_the_activity_monitor()
    {
        using var coordinator = CreateCoordinator(
            settings: ReminderSettings.Default with { UnlockEnabled = false });
        coordinator.Start();

        _monitor.RaiseUnlocked();

        Assert.Equal(0, _activity.ReadCount);
        Assert.Equal(ReminderSuppression.None, coordinator.Suppression);
    }

    /// <summary>
    /// Raising a window left open from before the lock is the unlock reminder acting, and
    /// the switch is off. The window is still there; it is simply not touched.
    /// </summary>
    [Fact]
    public void R013_An_unlock_with_the_unlock_reminder_off_leaves_an_open_reminder_where_it_is()
    {
        using var coordinator = CreateCoordinator(
            settings: ReminderSettings.Default with { UnlockEnabled = false });
        coordinator.Start();
        _presenter.SimulateShown();

        _monitor.RaiseUnlocked();

        Assert.Equal(0, _presenter.BringToFrontCount);
        Assert.Equal(0, _presenter.ShowCount);
    }

    [Fact]
    public void R027_With_both_reminders_off_nothing_ever_appears_and_no_timer_runs()
    {
        using var coordinator = CreateCoordinator(
            settings: new ReminderSettings(false, 30) { UnlockEnabled = false });
        coordinator.Start();

        _monitor.RaiseUnlocked();
        _clock.Advance(TimeSpan.FromHours(6));
        _timer.RaiseTick();
        _monitor.RaiseLocked();
        _monitor.RaiseUnlocked();

        Assert.Equal(0, _presenter.ShowCount);
        Assert.Equal(0, _presenter.BringToFrontCount);
        Assert.False(_timer.IsRunning);
        Assert.Null(coordinator.Remaining);
    }

    /// <summary>
    /// The window on screen keeps the text it opened with. Swapping it for the periodic
    /// message would change a reminder under the user's eyes, and the deadline is served
    /// either way.
    /// </summary>
    [Fact]
    public void R023_A_periodic_reminder_due_over_the_unlock_reminder_raises_it_without_changing_its_text()
    {
        using var coordinator = CreateCoordinator(settings: TwoMessages);
        coordinator.Start();

        _monitor.RaiseUnlocked();
        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        Assert.Equal(new[] { "Welcome back" }, _presenter.Messages);
        Assert.Equal(1, _presenter.BringToFrontCount);
    }

    [Fact]
    public void R013_Applying_settings_that_switch_the_unlock_reminder_off_takes_effect_on_the_next_unlock()
    {
        using var coordinator = CreateCoordinator(TimeSpan.Zero);
        coordinator.Start();

        _monitor.RaiseUnlocked();
        _presenter.SimulateClosed();
        Assert.Equal(1, _presenter.ShowCount);

        coordinator.ApplySettings(ReminderSettings.Default with { UnlockEnabled = false });
        _monitor.RaiseUnlocked();

        Assert.Equal(1, _presenter.ShowCount);
    }

    [Fact]
    public void R044_Applying_new_messages_takes_effect_on_the_next_reminder()
    {
        using var coordinator = CreateCoordinator(TimeSpan.Zero);
        coordinator.Start();

        _monitor.RaiseUnlocked();
        _presenter.SimulateClosed();

        coordinator.ApplySettings(TwoMessages);
        _monitor.RaiseUnlocked();
        _presenter.SimulateClosed();
        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        Assert.Equal(
            new[] { ReminderSettings.DefaultMessage, "Welcome back", "Look away from the screen" },
            _presenter.Messages);
    }

    // ------------------------------------------------------- pausing for what the user is doing

    [Fact]
    public void R030_A_due_reminder_is_held_back_while_the_microphone_is_live()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };

        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        Assert.Equal(0, _presenter.ShowCount);
        Assert.Equal(ReminderSuppression.MicrophoneInUse, coordinator.Suppression);
    }

    /// <summary>The retry gap, not another whole interval: the point is to come back soon.</summary>
    [Fact]
    public void R033_A_held_back_reminder_is_looked_at_again_after_the_retry_gap()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };

        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        Assert.Equal(TimeSpan.FromSeconds(20), coordinator.Remaining);
    }

    [Fact]
    public void R033_A_reminder_stays_held_back_for_as_long_as_the_call_lasts()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };

        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        // An hour of retries, twenty seconds apart, and not one window.
        for (var i = 0; i < 180; i++)
        {
            _clock.Advance(TimeSpan.FromSeconds(20));
            _timer.RaiseTick();
        }

        Assert.Equal(0, _presenter.ShowCount);
        Assert.Equal(180, _activity.ReadCount - 1);
    }

    [Fact]
    public void R033_The_reminder_appears_on_the_first_retry_after_the_call_ends()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };

        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();
        Assert.Equal(0, _presenter.ShowCount);

        _activity.Snapshot = ActivitySnapshot.Idle;

        _clock.Advance(TimeSpan.FromSeconds(20));
        _timer.RaiseTick();

        Assert.Equal(1, _presenter.ShowCount);
        Assert.Equal(ReminderSuppression.None, coordinator.Suppression);
    }

    /// <summary>
    /// A whole interval, not the retry gap. Once the reminder has been shown the schedule is
    /// back to normal, and a countdown left on 20 seconds would fire again immediately.
    /// </summary>
    [Fact]
    public void R033_The_full_interval_returns_once_a_held_back_reminder_has_been_shown()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };
        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        _activity.Snapshot = ActivitySnapshot.Idle;
        _clock.Advance(TimeSpan.FromSeconds(20));
        _timer.RaiseTick();

        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
    }

    [Fact]
    public void R031_A_due_reminder_is_held_back_by_a_full_screen_application()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _activity.Snapshot = ActivitySnapshot.Idle with { Foreground = ForegroundState.FullScreen };

        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        Assert.Equal(0, _presenter.ShowCount);
        Assert.Equal(ReminderSuppression.FullScreen, coordinator.Suppression);
    }

    /// <summary>
    /// The regression behind the guard in IntervalSchedule. A retry gap longer than the
    /// interval used to look like a clock jumped backwards, which reset the schedule and lost
    /// the postponement -- so the reminder appeared in the middle of the call after all.
    /// </summary>
    [Fact]
    public void R025_A_retry_gap_longer_than_the_interval_is_not_mistaken_for_a_clock_jump()
    {
        var settings = new ReminderSettings(true, ReminderSettings.MinIntervalMinutes)
        {
            RetrySeconds = ReminderSettings.MaxRetrySeconds,
        };

        using var coordinator = CreateCoordinator(settings: settings);
        coordinator.Start();

        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };

        _clock.Advance(TimeSpan.FromMinutes(1));
        _timer.RaiseTick();

        Assert.Equal(TimeSpan.FromSeconds(300), coordinator.Remaining);

        // Well inside the retry gap: the postponement has to still be standing.
        _clock.Advance(TimeSpan.FromSeconds(90));
        _timer.RaiseTick();

        Assert.Equal(0, _presenter.ShowCount);
        Assert.Equal(TimeSpan.FromSeconds(210), coordinator.Remaining);
    }

    [Fact]
    public void R014_The_unlock_reminder_is_skipped_while_the_microphone_is_live()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };

        _monitor.RaiseUnlocked();

        Assert.Equal(0, _presenter.ShowCount);
        Assert.Equal(ReminderSuppression.MicrophoneInUse, coordinator.Suppression);
    }

    /// <summary>
    /// Skipped, not postponed: the unlock restarted the schedule on its way past, so a
    /// reminder is already coming, and a one-shot retry beside it would be a second deadline.
    /// </summary>
    [Fact]
    public void R014_A_skipped_unlock_reminder_still_leaves_a_full_interval_running()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };

        _clock.Advance(TimeSpan.FromMinutes(25));
        _monitor.RaiseUnlocked();

        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
    }

    /// <summary>
    /// With the periodic reminder off there is no countdown, so no tick reads the monitor
    /// again, and a reason kept from a skipped unlock would sit in the tooltip long after
    /// the call ended. Nothing is held back either: the unlock reminder was skipped.
    /// </summary>
    [Fact]
    public void R060_With_the_periodic_reminder_off_a_skipped_unlock_leaves_no_reason_behind()
    {
        using var coordinator = CreateCoordinator(
            settings: ReminderSettings.Default with { PeriodicEnabled = false });
        coordinator.Start();

        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };

        _monitor.RaiseUnlocked();

        Assert.Equal(0, _presenter.ShowCount);
        Assert.Null(coordinator.Remaining);
        Assert.Equal(ReminderSuppression.None, coordinator.Suppression);
    }

    /// <summary>
    /// UserAway is what Windows reports behind a lock screen, and it can still be the answer
    /// in the instant after an unlock. If it suppressed, the unlock reminder -- the oldest
    /// behaviour this app has -- would go missing on exactly the event it exists for.
    /// </summary>
    [Fact]
    public void R015_An_unlock_still_shows_its_reminder_when_windows_says_the_user_is_away()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _activity.Snapshot = ActivitySnapshot.Idle with { Foreground = ForegroundState.UserAway };

        _monitor.RaiseUnlocked();

        Assert.Equal(1, _presenter.ShowCount);
    }

    /// <summary>
    /// An unlock grants a whole fresh interval, so whatever was being waited on is gone --
    /// including when a reminder is already on screen, where a stale reason would sit in the
    /// tooltip beside a countdown that is actually running. The call is over by the unlock:
    /// since 2026-11-26 an unlock reads the pauses before it replaces an open reminder (R-124),
    /// so one that is still running is a reason read afresh, not a stale one, and
    /// R124_An_unlock_skipped_for_a_call_leaves_the_open_reminder_as_it_is has that case.
    /// </summary>
    [Fact]
    public void R035_An_unlock_forgets_that_a_reminder_was_being_held_back()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };
        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();
        Assert.Equal(ReminderSuppression.MicrophoneInUse, coordinator.Suppression);

        _activity.Snapshot = ActivitySnapshot.Idle;
        _presenter.SimulateShown();
        _monitor.RaiseUnlocked();

        Assert.Equal(ReminderSuppression.None, coordinator.Suppression);
        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
    }

    [Fact]
    public void R035_A_lock_forgets_that_a_reminder_was_being_held_back()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };
        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        _monitor.RaiseLocked();

        Assert.Equal(ReminderSuppression.None, coordinator.Suppression);
        Assert.Null(coordinator.Remaining);
    }

    [Fact]
    public void R035_Applying_settings_forgets_that_a_reminder_was_being_held_back()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };
        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        coordinator.ApplySettings(new ReminderSettings(true, 10));

        Assert.Equal(ReminderSuppression.None, coordinator.Suppression);
        Assert.Equal(TimeSpan.FromMinutes(10), coordinator.Remaining);
    }

    [Fact]
    public void R032_With_both_pauses_switched_off_nothing_is_ever_held_back()
    {
        var settings = ReminderSettings.Default with
        {
            PauseWhileMicrophoneInUse = false,
            PauseWhileFullScreen = false,
        };

        using var coordinator = CreateCoordinator(settings: settings);
        coordinator.Start();

        _activity.Snapshot = new ActivitySnapshot(true, true, ForegroundState.FullScreen);

        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        Assert.Equal(1, _presenter.ShowCount);
    }

    /// <summary>
    /// With both switches off the monitor is not asked at all -- an answer nobody would look
    /// at is not worth a walk through the registry.
    /// </summary>
    [Fact]
    public void R032_With_both_pauses_switched_off_the_monitor_is_never_read()
    {
        var settings = ReminderSettings.Default with
        {
            PauseWhileMicrophoneInUse = false,
            PauseWhileFullScreen = false,
        };

        using var coordinator = CreateCoordinator(settings: settings);
        coordinator.Start();

        for (var i = 0; i < 120; i++)
        {
            _clock.Advance(TimeSpan.FromSeconds(30));
            _timer.RaiseTick();
        }

        _monitor.RaiseUnlocked();

        Assert.Equal(0, _activity.ReadCount);
    }

    /// <summary>
    /// Ticks where nothing is due still refresh the reading, so the tooltip can say "paused"
    /// during a call rather than only in the minute after a reminder was held back -- but at
    /// the refresh interval, not at the tick interval. At one tick a second, reading on each
    /// would be 1800 registry walks per reminder.
    /// </summary>
    [Fact]
    public void R034_Idle_ticks_refresh_the_reading_at_the_refresh_interval_not_on_every_tick()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        for (var i = 0; i < 100; i++)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            _timer.RaiseTick();
        }

        // 100 seconds at one read per ten, give or take the first tick.
        Assert.InRange(_activity.ReadCount, 10, 11);
    }

    /// <summary>
    /// The reason this refresh exists. Joining a call does not make a reminder due, so
    /// without it the tray icon would go on counting down to a reminder that is not going to
    /// arrive, and the feature would be invisible until the interval happened to elapse.
    /// </summary>
    [Fact]
    public void R034_Joining_a_call_shows_up_in_the_tooltip_without_waiting_for_a_reminder()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };

        _clock.Advance(ReminderCoordinator.DefaultActivityRefresh);
        _timer.RaiseTick();

        Assert.Equal(ReminderSuppression.MicrophoneInUse, coordinator.Suppression);
        Assert.Equal(0, _presenter.ShowCount);
    }

    [Fact]
    public void R034_Leaving_a_call_clears_the_tooltip_without_waiting_for_a_reminder()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };
        _clock.Advance(ReminderCoordinator.DefaultActivityRefresh);
        _timer.RaiseTick();
        Assert.Equal(ReminderSuppression.MicrophoneInUse, coordinator.Suppression);

        _activity.Snapshot = ActivitySnapshot.Idle;
        _clock.Advance(ReminderCoordinator.DefaultActivityRefresh);
        _timer.RaiseTick();

        Assert.Equal(ReminderSuppression.None, coordinator.Suppression);
    }

    /// <summary>
    /// A reading stamped "in the future" is not a fresh one. Without that, a clock set back an
    /// hour stops the idle readings until the clock has caught up with the stamp, and a call
    /// that starts in that hour is not named in the tooltip (CR-03 of the review of
    /// 2026-11-13).
    /// </summary>
    [Fact]
    public void R034_The_tooltip_follows_a_call_after_the_clock_moved_back()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _clock.Advance(TimeSpan.FromSeconds(1));
        _timer.RaiseTick();
        _clock.Advance(TimeSpan.FromHours(-1));
        _timer.RaiseTick();

        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };
        _clock.Advance(ReminderCoordinator.DefaultActivityRefresh);
        _timer.RaiseTick();

        Assert.Equal(ReminderSuppression.MicrophoneInUse, coordinator.Suppression);
    }

    /// <summary>
    /// Switching a pause on has to show in the tooltip at once, not a refresh later. The
    /// full-screen pause is on from the start, so that the tick before the save takes a
    /// reading and stamps it: with both pauses off nothing is ever stamped, and the save would
    /// have no stamp to forget (CR-13 of the review of 2026-11-13).
    /// </summary>
    [Fact]
    public void R035_Applying_settings_takes_a_fresh_reading_on_the_next_tick()
    {
        var microphoneOff = ReminderSettings.Default with
        {
            PauseWhileMicrophoneInUse = false,
            PauseWhileFullScreen = true,
        };

        using var coordinator = CreateCoordinator(settings: microphoneOff);
        coordinator.Start();

        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };

        _clock.Advance(TimeSpan.FromSeconds(1));
        _timer.RaiseTick();
        Assert.Equal(1, _activity.ReadCount);
        Assert.Equal(ReminderSuppression.None, coordinator.Suppression);

        coordinator.ApplySettings(ReminderSettings.Default);

        _clock.Advance(TimeSpan.FromSeconds(1));
        _timer.RaiseTick();

        Assert.Equal(ReminderSuppression.MicrophoneInUse, coordinator.Suppression);
    }

    /// <summary>
    /// Nothing is read behind a lock, so a reading from before it is not trusted after the
    /// unlock: the first tick reads again, however recent the old stamp. The unlock reminder
    /// is off so that the unlock itself reads nothing and the tick is the one that has to
    /// (CR-13 of the review of 2026-11-13).
    /// </summary>
    [Fact]
    public void R035_A_lock_takes_a_fresh_reading_on_the_first_tick_after_the_unlock()
    {
        using var coordinator = CreateCoordinator(
            settings: ReminderSettings.Default with { UnlockEnabled = false });
        coordinator.Start();

        _clock.Advance(TimeSpan.FromSeconds(1));
        _timer.RaiseTick();
        Assert.Equal(1, _activity.ReadCount);

        _monitor.RaiseLocked();
        _monitor.RaiseUnlocked();
        Assert.Equal(1, _activity.ReadCount);

        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };
        _clock.Advance(TimeSpan.FromSeconds(1));
        _timer.RaiseTick();

        Assert.Equal(ReminderSuppression.MicrophoneInUse, coordinator.Suppression);
    }

    // ----- R-112: the decision log -----

    [Fact]
    public void R112_An_unlock_logs_the_event_and_the_reminder_it_shows()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _monitor.RaiseUnlocked();

        Assert.Equal(["Workstation unlocked", "Unlock reminder shown: Ground yourself"], _log.Lines);
    }

    [Fact]
    public void R112_A_lock_logs_one_line()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _monitor.RaiseLocked();

        Assert.Equal(["Workstation locked"], _log.Lines);
    }

    [Fact]
    public void R112_A_periodic_reminder_falling_due_logs_what_it_shows()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        Assert.Equal(["Periodic reminder shown: Ground yourself"], _log.Lines);
    }

    [Fact]
    public void R112_An_unlock_with_the_unlock_reminder_off_logs_the_skip()
    {
        using var coordinator = CreateCoordinator(settings: ReminderSettings.Default with { UnlockEnabled = false });
        coordinator.Start();

        _monitor.RaiseUnlocked();

        Assert.Equal(["Workstation unlocked", "Unlock reminder skipped: switched off"], _log.Lines);
    }

    [Fact]
    public void R112_A_debounced_unlock_logs_how_long_ago_the_last_one_was_shown()
    {
        using var coordinator = CreateCoordinator(TimeSpan.FromSeconds(2));
        coordinator.Start();
        _monitor.RaiseUnlocked();
        _presenter.SimulateClosed();
        _log.Clear();

        _clock.Advance(TimeSpan.FromSeconds(1));
        _monitor.RaiseUnlocked();

        Assert.Equal(["Workstation unlocked", "Unlock reminder skipped: one shown 1 s ago"], _log.Lines);
    }

    [Fact]
    public void R112_An_unlock_during_a_call_logs_the_reason()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();
        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };

        _monitor.RaiseUnlocked();

        Assert.Equal(["Workstation unlocked", "Unlock reminder skipped: microphone or camera in use"], _log.Lines);
    }

    [Fact]
    public void R112_A_second_unlock_within_the_debounce_logs_that_the_window_was_brought_to_front()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();
        _monitor.RaiseUnlocked();
        _log.Clear();

        _clock.Advance(TimeSpan.FromSeconds(1));
        _monitor.RaiseUnlocked();

        Assert.Equal(["Workstation unlocked", "Unlock reminder: window already open, brought to front"], _log.Lines);
    }

    [Fact]
    public void R112_An_unlock_that_closes_an_open_reminder_logs_that_its_own_took_its_place()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();
        _presenter.SimulateShown();

        _monitor.RaiseUnlocked();

        Assert.Equal(
            ["Workstation unlocked", "Unlock reminder shown in place of the open one: Ground yourself"],
            _log.Lines);
    }

    [Fact]
    public void R112_A_periodic_reminder_due_while_a_window_is_open_logs_the_same()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();
        _presenter.SimulateShown();

        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        Assert.Equal(["Periodic reminder: window already open, brought to front"], _log.Lines);
    }

    /// <summary>
    /// The example of R-112: due at 10:00:00 during a call that ends at 10:47:05, looked at
    /// every 20 s, shown at 10:47:20. One line when it is first held back, none for the
    /// retries, one when it finally appears, with the time held back rounded up.
    /// </summary>
    [Fact]
    public void R112_A_held_back_periodic_reminder_logs_once_when_held_and_once_when_shown()
    {
        using var coordinator = CreateCoordinator(settings: ReminderSettings.Default with { IntervalMinutes = 60 });
        coordinator.Start();
        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };

        _clock.Advance(TimeSpan.FromMinutes(60));
        _timer.RaiseTick();

        for (var i = 0; i < 141; i++)
        {
            _clock.Advance(TimeSpan.FromSeconds(20));
            _timer.RaiseTick();
        }

        Assert.Equal(["Periodic reminder held back: microphone or camera in use, looking again every 20 s"], _log.Lines);

        _activity.Snapshot = ActivitySnapshot.Idle;
        _clock.Advance(TimeSpan.FromSeconds(20));
        _timer.RaiseTick();

        Assert.Equal(
            [
                "Periodic reminder held back: microphone or camera in use, looking again every 20 s",
                "Periodic reminder shown after 48 min held back: Ground yourself",
            ],
            _log.Lines);
    }

    [Fact]
    public void R112_A_change_of_reason_while_held_back_logs_again()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();
        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };
        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        _activity.Snapshot = ActivitySnapshot.Idle with { Foreground = ForegroundState.FullScreen };
        _clock.Advance(TimeSpan.FromSeconds(20));
        _timer.RaiseTick();

        Assert.Equal(
            [
                "Periodic reminder held back: microphone or camera in use, looking again every 20 s",
                "Periodic reminder held back: full screen, looking again every 20 s",
            ],
            _log.Lines);
    }

    [Fact]
    public void R112_A_hold_that_ends_on_an_open_window_logs_its_total_with_the_raise()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();
        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };
        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        _activity.Snapshot = ActivitySnapshot.Idle;
        _presenter.SimulateShown();
        _clock.Advance(TimeSpan.FromMinutes(3));
        _timer.RaiseTick();

        Assert.Equal("Periodic reminder: window already open, brought to front after 3 min held back", _log.Lines[^1]);
    }

    /// <summary>
    /// An unlock restarts the countdown (R-024), so the postponement it was waiting on is gone:
    /// the reminder that falls due a whole interval later was not held back, and a new hold is
    /// a first one again.
    /// </summary>
    [Fact]
    public void R112_An_unlock_ends_a_hold_so_the_next_reminder_is_logged_as_a_plain_one()
    {
        using var coordinator = CreateCoordinator(settings: ReminderSettings.Default with { UnlockEnabled = false });
        coordinator.Start();
        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };
        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        _activity.Snapshot = ActivitySnapshot.Idle;
        _monitor.RaiseUnlocked();
        _log.Clear();
        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        Assert.Equal(["Periodic reminder shown: Ground yourself"], _log.Lines);
    }

    [Fact]
    public void R112_A_hold_that_outlasts_a_lock_and_an_unlock_is_logged_again_as_a_new_one()
    {
        using var coordinator = CreateCoordinator(settings: ReminderSettings.Default with { UnlockEnabled = false });
        coordinator.Start();
        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };
        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        _monitor.RaiseLocked();
        _monitor.RaiseUnlocked();
        _log.Clear();
        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        Assert.Equal(["Periodic reminder held back: microphone or camera in use, looking again every 20 s"], _log.Lines);
    }

    /// <summary>
    /// A clock moved back during a hold restarts the countdown inside the schedule (R-025); the
    /// log must not carry the old hold into the reminder that falls due a whole interval later.
    /// </summary>
    [Fact]
    public void R112_A_clock_moved_back_during_a_hold_ends_the_hold_in_the_log()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();
        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };
        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        _clock.Advance(TimeSpan.FromHours(-1));
        _timer.RaiseTick();
        _activity.Snapshot = ActivitySnapshot.Idle;
        _log.Clear();
        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        Assert.Equal(["Periodic reminder shown: Ground yourself"], _log.Lines);
    }

    /// <summary>
    /// The restart of the countdown by a clock moved back is an event a reader of the log looks
    /// for: without its line, the reminder that follows comes at a time nothing explains.
    /// </summary>
    [Fact]
    public void R112_A_clock_moved_back_logs_that_the_countdown_restarted()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();
        _clock.Advance(TimeSpan.FromSeconds(1));
        _timer.RaiseTick();
        _log.Clear();

        _clock.Advance(TimeSpan.FromHours(-1));
        _timer.RaiseTick();
        _clock.Advance(TimeSpan.FromSeconds(1));
        _timer.RaiseTick();

        Assert.Equal(["Clock moved back: countdown restarted"], _log.Lines);
    }

    [Fact]
    public void R112_A_clock_moved_back_during_a_hold_logs_the_restart_after_the_hold()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();
        _log.Clear();
        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };
        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        _clock.Advance(TimeSpan.FromHours(-1));
        _timer.RaiseTick();

        Assert.Equal(
            [
                "Periodic reminder held back: microphone or camera in use, looking again every 20 s",
                "Clock moved back: countdown restarted",
            ],
            _log.Lines);
    }

    [Fact]
    public void R112_A_short_hold_reads_as_one_minute()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();
        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };
        _clock.Advance(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        _activity.Snapshot = ActivitySnapshot.Idle;
        _clock.Advance(TimeSpan.FromSeconds(20));
        _timer.RaiseTick();

        Assert.Equal("Periodic reminder shown after 1 min held back: Ground yourself", _log.Lines[^1]);
    }

    [Fact]
    public void R112_Applying_settings_logs_their_summary()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();

        coordinator.ApplySettings(ReminderSettings.Default with { IntervalMinutes = 45 });

        Assert.Equal(["Settings applied: " + DecisionLog.Summary(ReminderSettings.Default with { IntervalMinutes = 45 })], _log.Lines);
    }

    [Fact]
    public void R112_Idle_ticks_log_nothing_even_when_they_read_the_monitor()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();
        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };

        for (var i = 0; i < 25; i++)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            _timer.RaiseTick();
        }

        Assert.True(_activity.ReadCount > 0);
        Assert.Empty(_log.Lines);
    }

    // ----- The idle reminder (R-120 to R-125) -----

    private static readonly ReminderSettings IdleSettings = new(true, 30)
    {
        UnlockMessage = "Welcome back",
        IdleMessage = "You were away",
        PeriodicMessage = "Look away from the screen",
    };

    /// <summary>A coordinator that is given the last input, which the others are not.</summary>
    private ReminderCoordinator CreateIdleCoordinator(ReminderSettings? settings = null) =>
        new(
            _monitor,
            _presenter,
            _timer,
            settings ?? IdleSettings,
            _activity,
            _clock,
            ReminderCoordinator.DefaultDebounce,
            ReminderCoordinator.DefaultActivityRefresh,
            _log,
            _input);

    /// <summary>Lets time pass on the wall clock and on the system tick count alike.</summary>
    private void Pass(TimeSpan span)
    {
        _clock.Advance(span);
        _input.Now += (long)span.TotalMilliseconds;
    }

    /// <summary>A key or a mouse move, now.</summary>
    private void Touch() => _input.LastInput = _input.Now;

    [Fact]
    public void R121_A_return_from_idle_shows_the_idle_message()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();

        Pass(TimeSpan.FromMinutes(25));
        Touch();
        _timer.RaiseTick();

        Assert.Equal(["You were away"], _presenter.Messages);
    }

    [Fact]
    public void R120_An_input_before_the_idle_minutes_are_up_is_no_return()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();

        Pass(new TimeSpan(0, 19, 59));
        Touch();
        _timer.RaiseTick();

        Assert.Empty(_presenter.Messages);
        Assert.Equal(new TimeSpan(0, 10, 1), coordinator.Remaining);
        Assert.Empty(_log.Lines);
    }

    [Fact]
    public void R120_An_input_at_the_idle_minutes_exactly_is_a_return()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();

        Pass(TimeSpan.FromMinutes(20));
        Touch();
        _timer.RaiseTick();

        Assert.Equal(["You were away"], _presenter.Messages);
    }

    [Fact]
    public void R120_The_idle_minutes_of_the_settings_are_the_threshold()
    {
        using var coordinator = CreateIdleCoordinator(IdleSettings with { IdleMinutes = 5 });
        coordinator.Start();

        Pass(TimeSpan.FromMinutes(5));
        Touch();
        _timer.RaiseTick();

        Assert.Equal(["You were away"], _presenter.Messages);
    }

    /// <summary>
    /// The stretch is what lies between two inputs, whether the timer ticked through it, as
    /// here, or not at all, as after a sleep and in the tests around this one.
    /// </summary>
    [Fact]
    public void R120_Ticks_during_the_stretch_change_nothing()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();

        for (var second = 0; second < 25 * 60; second++)
        {
            Pass(TimeSpan.FromSeconds(1));
            _timer.RaiseTick();
        }

        Assert.Empty(_presenter.Messages);

        Touch();
        Pass(TimeSpan.FromSeconds(1));
        _timer.RaiseTick();

        Assert.Equal(["You were away"], _presenter.Messages);
    }

    /// <summary>
    /// The wall clock is not what idle is measured on: an hour added to it is not an hour away.
    /// </summary>
    [Fact]
    public void R120_A_clock_set_forward_is_not_time_away()
    {
        using var coordinator = CreateIdleCoordinator(IdleSettings with { PeriodicEnabled = false });
        coordinator.Start();

        _clock.Advance(TimeSpan.FromHours(1));
        Pass(TimeSpan.FromMinutes(1));
        Touch();
        _timer.RaiseTick();

        Assert.Empty(_presenter.Messages);
    }

    /// <summary>
    /// Twenty-five minutes in a call without touching anything: every reading of the monitor
    /// finds the user there, so the mouse move after the call ended a stretch of seconds.
    /// </summary>
    [Fact]
    public void R120_A_call_with_no_input_is_not_idle()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };

        for (var reading = 0; reading < 150; reading++)
        {
            Pass(TimeSpan.FromSeconds(10));
            _timer.RaiseTick();
        }

        _activity.Snapshot = ActivitySnapshot.Idle;
        Pass(TimeSpan.FromSeconds(5));
        Touch();
        _timer.RaiseTick();

        Assert.Empty(_presenter.Messages);
        Assert.DoesNotContain(_log.Lines, line => line.StartsWith("Back from idle", StringComparison.Ordinal));
    }

    [Fact]
    public void R120_A_film_in_full_screen_with_no_input_is_not_idle()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        _activity.Snapshot = ActivitySnapshot.Idle with { Foreground = ForegroundState.FullScreen };

        for (var reading = 0; reading < 150; reading++)
        {
            Pass(TimeSpan.FromSeconds(10));
            _timer.RaiseTick();
        }

        Touch();
        Pass(TimeSpan.FromSeconds(1));
        _timer.RaiseTick();

        Assert.Empty(_presenter.Messages);
    }

    /// <summary>
    /// The two pause switches say what "busy" is, here as for a reminder (R-032): with both off
    /// the monitor is never read, and a call does not stand in for the keyboard.
    /// </summary>
    [Fact]
    public void R120_With_both_pauses_off_a_call_does_not_stop_the_measuring()
    {
        var settings = IdleSettings with { PauseWhileMicrophoneInUse = false, PauseWhileFullScreen = false };
        using var coordinator = CreateIdleCoordinator(settings);
        coordinator.Start();
        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };

        for (var reading = 0; reading < 150; reading++)
        {
            Pass(TimeSpan.FromSeconds(10));
            _timer.RaiseTick();
        }

        Touch();
        Pass(TimeSpan.FromSeconds(1));
        _timer.RaiseTick();

        Assert.Equal(["You were away"], _presenter.Messages);
        Assert.Equal(0, _activity.ReadCount);
    }

    [Fact]
    public void R120_A_save_of_the_settings_starts_the_stretch_anew()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();

        Pass(TimeSpan.FromMinutes(25));
        coordinator.ApplySettings(IdleSettings);
        Pass(TimeSpan.FromSeconds(5));
        Touch();
        _timer.RaiseTick();

        Assert.Empty(_presenter.Messages);
    }

    [Fact]
    public void R121_A_return_within_the_debounce_of_the_last_reminder_shows_nothing()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        Pass(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();
        _presenter.SimulateClosed();
        _log.Clear();

        Pass(TimeSpan.FromSeconds(1));
        Touch();
        _timer.RaiseTick();

        Assert.Equal(["Look away from the screen"], _presenter.Messages);
        Assert.Equal(["Back from idle after 30 min", "Idle reminder skipped: one shown 1 s ago"], _log.Lines);
    }

    [Fact]
    public void R121_A_return_during_a_call_is_skipped_not_postponed()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();

        Pass(TimeSpan.FromMinutes(25));
        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };
        Touch();
        _timer.RaiseTick();

        Assert.Empty(_presenter.Messages);
        Assert.Equal(
            ["Back from idle after 25 min", "Idle reminder skipped: microphone or camera in use"],
            _log.Lines);

        _activity.Snapshot = ActivitySnapshot.Idle;
        Pass(TimeSpan.FromMinutes(1));
        _timer.RaiseTick();

        Assert.Empty(_presenter.Messages);
    }

    [Fact]
    public void R121_With_the_idle_reminder_off_a_return_shows_nothing_and_reads_no_monitor()
    {
        using var coordinator = CreateIdleCoordinator(IdleSettings with { IdleEnabled = false });
        coordinator.Start();

        Pass(TimeSpan.FromMinutes(25));
        Touch();
        _timer.RaiseTick();

        Assert.Empty(_presenter.Messages);
        Assert.Equal(0, _activity.ReadCount);
    }

    [Fact]
    public void R122_A_return_puts_a_whole_interval_on_the_countdown()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();

        Pass(TimeSpan.FromMinutes(25));
        Assert.Equal(TimeSpan.FromMinutes(5), coordinator.Remaining);

        Touch();
        _timer.RaiseTick();

        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
    }

    /// <summary>
    /// As an unlock with its reminder off (R-013): nothing appears, and the countdown still
    /// starts over, so the periodic reminder does not meet the user at the door.
    /// </summary>
    [Fact]
    public void R122_A_return_restarts_the_countdown_with_the_idle_reminder_off()
    {
        using var coordinator = CreateIdleCoordinator(IdleSettings with { IdleEnabled = false });
        coordinator.Start();

        Pass(TimeSpan.FromMinutes(25));
        Touch();
        _timer.RaiseTick();

        Assert.Empty(_presenter.Messages);
        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
        Assert.Equal(["Back from idle after 25 min", "Idle reminder skipped: switched off"], _log.Lines);
    }

    [Fact]
    public void R122_A_return_restarts_the_countdown_when_its_reminder_is_skipped_for_a_call()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();

        Pass(TimeSpan.FromMinutes(25));
        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };
        Touch();
        _timer.RaiseTick();

        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
    }

    /// <summary>
    /// The one way a return meets a hold: a retry gap longer than the idle minutes. The call
    /// ends between two looks, the user comes back before the next, and the countdown the
    /// return starts is a plain one.
    /// </summary>
    [Fact]
    public void R122_A_return_ends_a_hold()
    {
        using var coordinator = CreateIdleCoordinator(IdleSettings with { IdleMinutes = 1, RetrySeconds = 300 });
        coordinator.Start();
        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };
        Pass(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();
        Assert.Equal(ReminderSuppression.MicrophoneInUse, coordinator.Suppression);

        _activity.Snapshot = ActivitySnapshot.Idle;
        Pass(TimeSpan.FromSeconds(70));
        Touch();
        _timer.RaiseTick();

        Assert.Equal(ReminderSuppression.None, coordinator.Suppression);
        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
        Assert.Equal(["You were away"], _presenter.Messages);

        _presenter.SimulateClosed();
        _log.Clear();
        Pass(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        Assert.Equal(["Periodic reminder shown: Look away from the screen"], _log.Lines);
    }

    [Fact]
    public void R123_An_unlock_is_not_a_return_from_idle()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();

        Pass(TimeSpan.FromMinutes(15));
        _monitor.RaiseLocked();
        Pass(TimeSpan.FromMinutes(45));
        _monitor.RaiseUnlocked();

        Assert.Equal(["Welcome back"], _presenter.Messages);

        Pass(TimeSpan.FromSeconds(5));
        Touch();
        _timer.RaiseTick();

        Assert.Equal(["Welcome back"], _presenter.Messages);
        Assert.DoesNotContain(_log.Lines, line => line.StartsWith("Back from idle", StringComparison.Ordinal));
    }

    /// <summary>
    /// The password typed at the lock screen is input too, stamped before the unlock: it is not
    /// what the first tick after the unlock reports.
    /// </summary>
    [Fact]
    public void R123_Input_made_at_the_lock_screen_is_not_a_return_from_idle()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();

        Pass(TimeSpan.FromMinutes(15));
        _monitor.RaiseLocked();
        Pass(TimeSpan.FromMinutes(45));
        Touch();
        Pass(TimeSpan.FromSeconds(1));
        _monitor.RaiseUnlocked();
        Pass(TimeSpan.FromSeconds(1));
        _timer.RaiseTick();

        Assert.Equal(["Welcome back"], _presenter.Messages);
    }

    [Fact]
    public void R123_With_the_unlock_reminder_off_an_unlock_after_idling_shows_nothing()
    {
        using var coordinator = CreateIdleCoordinator(IdleSettings with { UnlockEnabled = false });
        coordinator.Start();

        Pass(TimeSpan.FromMinutes(25));
        _monitor.RaiseLocked();
        Pass(TimeSpan.FromMinutes(35));
        _monitor.RaiseUnlocked();
        Pass(TimeSpan.FromSeconds(5));
        Touch();
        _timer.RaiseTick();

        Assert.Empty(_presenter.Messages);
    }

    /// <summary>
    /// A copy that Windows starts behind a lock hears no event for that lock (CR-05 of the
    /// review of 2026-11-27): the start asks the monitor, and then counts and reads nothing
    /// until the unlock, as after a lock. Its timer runs, for the one question of whether the
    /// workstation is still locked. The tick here comes hours after the start, with the first
    /// key of the PIN, which would be a return on the tick count.
    /// </summary>
    [Fact]
    public void R123_A_start_behind_a_lock_counts_and_reads_nothing_until_the_unlock()
    {
        _monitor.LockState = SessionLockState.Locked;
        using var coordinator = CreateIdleCoordinator();

        coordinator.Start();

        Assert.Null(coordinator.Remaining);
        Assert.True(_timer.IsRunning);
        Assert.Equal(0, _input.ReadCount);

        Pass(TimeSpan.FromHours(5));
        Touch();
        _timer.RaiseTick();

        Assert.Empty(_presenter.Messages);
        Assert.Equal(0, _input.ReadCount);
        Assert.Equal(0, _activity.ReadCount);

        Pass(TimeSpan.FromSeconds(3));
        _monitor.RaiseUnlocked();

        Assert.Equal(["Welcome back"], _presenter.Messages);
        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
        Assert.True(_timer.IsRunning);

        Pass(TimeSpan.FromSeconds(5));
        Touch();
        _timer.RaiseTick();

        Assert.Equal(["Welcome back"], _presenter.Messages);
        Assert.DoesNotContain(_log.Lines, line => line.StartsWith("Back from idle", StringComparison.Ordinal));
    }

    /// <summary>
    /// The review's case: a periodic reminder falls due behind the lock the copy was started
    /// in, and a tick sees the first key of the PIN before the unlock arrives. With the unlock
    /// reminder off, the user must be met by nothing.
    /// </summary>
    [Fact]
    public void R123_With_the_unlock_reminder_off_the_unlock_after_a_start_behind_a_lock_shows_nothing()
    {
        _monitor.LockState = SessionLockState.Locked;
        using var coordinator = CreateIdleCoordinator(IdleSettings with { UnlockEnabled = false });
        coordinator.Start();

        Pass(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();
        Pass(TimeSpan.FromHours(4));
        Touch();
        _timer.RaiseTick();
        Pass(TimeSpan.FromSeconds(3));
        _monitor.RaiseUnlocked();

        Assert.Empty(_presenter.Messages);
        Assert.False(_presenter.IsShowing);
    }

    /// <summary>
    /// Only the stopped timer kept a tick from running behind a lock (CR-07 of the review of
    /// 2026-11-27). A tick that comes all the same reads neither the input nor the activity
    /// monitor, and shows nothing.
    /// </summary>
    [Fact]
    public void R123_A_tick_behind_a_lock_reads_nothing_and_shows_nothing()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        Pass(TimeSpan.FromMinutes(20));
        _monitor.RaiseLocked();
        var inputReadsAtTheLock = _input.ReadCount;

        Pass(TimeSpan.FromHours(3));
        Touch();
        _timer.RaiseTick();

        Assert.Empty(_presenter.Messages);
        Assert.Equal(inputReadsAtTheLock, _input.ReadCount);
        Assert.Equal(0, _activity.ReadCount);
        Assert.Equal(1, _monitor.LockedReadCount);
        Assert.Equal(["Workstation locked"], _log.Lines);
    }

    /// <summary>
    /// The read comes after the monitor is started, so that an unlock between the two is
    /// heard, and a copy started unlocked never asks again.
    /// </summary>
    [Fact]
    public void R123_Start_asks_whether_the_workstation_is_locked_once_and_after_the_monitor_is_started()
    {
        using var coordinator = CreateIdleCoordinator();

        coordinator.Start();
        coordinator.Start();

        for (var tick = 0; tick < 3; tick++)
        {
            Pass(ReminderCoordinator.DefaultLockedStartRefresh);
            _timer.RaiseTick();
        }

        Assert.Equal(1, _monitor.LockedReadCount);
        Assert.False(_monitor.AskedBeforeStarted);
    }

    /// <summary>
    /// The question is a call into another process, so a start behind a lock asks it at the
    /// pace of the refresh, not on every tick.
    /// </summary>
    [Fact]
    public void R123_After_a_start_behind_a_lock_the_question_is_asked_again_once_per_refresh()
    {
        _monitor.LockState = SessionLockState.Locked;
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        Assert.Equal(1, _monitor.LockedReadCount);

        Pass(ReminderCoordinator.DefaultLockedStartRefresh - TimeSpan.FromSeconds(1));
        _timer.RaiseTick();
        Assert.Equal(1, _monitor.LockedReadCount);

        Pass(TimeSpan.FromSeconds(1));
        _timer.RaiseTick();
        Assert.Equal(2, _monitor.LockedReadCount);

        Pass(TimeSpan.FromSeconds(1));
        _timer.RaiseTick();
        Assert.Equal(2, _monitor.LockedReadCount);

        Pass(ReminderCoordinator.DefaultLockedStartRefresh);
        _timer.RaiseTick();
        Assert.Equal(3, _monitor.LockedReadCount);

        Assert.Empty(_presenter.Messages);
        Assert.Equal(0, _input.ReadCount);
        Assert.Equal(["Workstation locked at the start"], _log.Lines);
    }

    /// <summary>
    /// The unlock of a start behind a lock is not taken on trust: Windows reports none at a
    /// sign-in, and what it reports for a copy started there was not measured. A tick that finds the
    /// workstation unlocked resumes without a reminder, and from there the copy is like any
    /// other: it asks no more, and idle is measured from the resume.
    /// </summary>
    [Fact]
    public void R123_A_start_behind_a_lock_that_is_found_unlocked_resumes_without_a_reminder()
    {
        _monitor.LockState = SessionLockState.Locked;
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();

        Pass(TimeSpan.FromMinutes(2));
        _monitor.LockState = SessionLockState.Unlocked;
        _timer.RaiseTick();

        Assert.Empty(_presenter.Messages);
        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
        Assert.True(_timer.IsRunning);
        Assert.Equal(["Workstation locked at the start", "Workstation found unlocked"], _log.Lines);

        var asked = _monitor.LockedReadCount;
        Pass(TimeSpan.FromMinutes(25));
        Touch();
        _timer.RaiseTick();

        Assert.Equal(["You were away"], _presenter.Messages);
        Assert.Equal(asked, _monitor.LockedReadCount);
    }

    [Fact]
    public void R123_An_unlock_heard_after_the_workstation_was_found_unlocked_is_an_unlock_like_any_other()
    {
        _monitor.LockState = SessionLockState.Locked;
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        Pass(ReminderCoordinator.DefaultLockedStartRefresh);
        _monitor.LockState = SessionLockState.Unlocked;
        _timer.RaiseTick();

        Pass(TimeSpan.FromSeconds(1));
        _monitor.RaiseUnlocked();

        Assert.Equal(["Welcome back"], _presenter.Messages);
        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
        Assert.Equal(
            [
                "Workstation locked at the start",
                "Workstation found unlocked",
                "Workstation unlocked",
                "Unlock reminder shown: Welcome back",
            ],
            _log.Lines);
    }

    /// <summary>
    /// A state Windows cannot give is not a lock: the copy starts as it did before it asked.
    /// </summary>
    [Fact]
    public void R123_A_start_that_cannot_tell_whether_it_is_locked_starts_as_on_an_unlocked_desktop()
    {
        _monitor.LockState = SessionLockState.Unknown;
        using var coordinator = CreateIdleCoordinator();

        coordinator.Start();

        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
        Assert.True(_timer.IsRunning);
        Assert.Equal(1, _input.ReadCount);
        Assert.Empty(_log.Lines);
    }

    /// <summary>
    /// Only a plain "unlocked" ends the wait. Of the hundreds of questions of a long lock, one
    /// that Windows cannot answer must not start the countdown and the reading of input behind
    /// it, which is the fault the wait exists for.
    /// </summary>
    [Fact]
    public void R123_After_a_start_behind_a_lock_an_answer_that_cannot_tell_is_not_an_unlock()
    {
        _monitor.LockState = SessionLockState.Locked;
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();

        Pass(ReminderCoordinator.DefaultLockedStartRefresh);
        _monitor.LockState = SessionLockState.Unknown;
        _timer.RaiseTick();

        Assert.Null(coordinator.Remaining);
        Assert.Equal(0, _input.ReadCount);
        Assert.Equal(["Workstation locked at the start"], _log.Lines);

        Pass(ReminderCoordinator.DefaultLockedStartRefresh);
        _monitor.LockState = SessionLockState.Locked;
        _timer.RaiseTick();

        Assert.Null(coordinator.Remaining);
        Assert.Equal(3, _monitor.LockedReadCount);

        Pass(ReminderCoordinator.DefaultLockedStartRefresh);
        _monitor.LockState = SessionLockState.Unlocked;
        _timer.RaiseTick();

        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
        Assert.Empty(_presenter.Messages);
    }

    /// <summary>
    /// The stamp of the last question is compared as the coordinator's other stamps are: one
    /// ahead of the clock is stale. A clock set back during the wait must not hold the next
    /// question up until the clock has caught up with the stamp.
    /// </summary>
    [Fact]
    public void R123_After_a_start_behind_a_lock_the_question_is_asked_again_after_the_clock_moved_back()
    {
        _monitor.LockState = SessionLockState.Locked;
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();

        _clock.Advance(-TimeSpan.FromHours(1));
        _timer.RaiseTick();

        Assert.Equal(2, _monitor.LockedReadCount);

        _monitor.LockState = SessionLockState.Unlocked;
        Pass(ReminderCoordinator.DefaultLockedStartRefresh);
        _timer.RaiseTick();

        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
    }

    [Fact]
    public void R112_A_start_behind_a_lock_is_logged()
    {
        _monitor.LockState = SessionLockState.Locked;
        using var coordinator = CreateIdleCoordinator();

        coordinator.Start();
        _monitor.RaiseUnlocked();

        Assert.Equal(
            ["Workstation locked at the start", "Workstation unlocked", "Unlock reminder shown: Welcome back"],
            _log.Lines);
    }

    /// <summary>
    /// A lock heard while a start behind a lock still waits is that same lock: it landed while
    /// the copy was starting. It has its line, and a lock that is heard will have its unlock
    /// heard, so the asking ends and the timer with it.
    /// </summary>
    [Fact]
    public void R112_A_lock_heard_after_a_start_behind_a_lock_adds_no_second_line()
    {
        _monitor.LockState = SessionLockState.Locked;
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();

        _monitor.RaiseLocked();

        Assert.Equal(["Workstation locked at the start"], _log.Lines);
        Assert.False(_timer.IsRunning);

        var asked = _monitor.LockedReadCount;
        Pass(TimeSpan.FromMinutes(1));
        _timer.RaiseTick();
        Assert.Equal(asked, _monitor.LockedReadCount);

        _monitor.RaiseUnlocked();

        Assert.Equal(
            ["Workstation locked at the start", "Workstation unlocked", "Unlock reminder shown: Welcome back"],
            _log.Lines);
    }

    /// <summary>
    /// With both reminders off no timer runs (R-125), except for a start behind a lock: left
    /// suspended, a countdown switched on later would never start.
    /// </summary>
    [Fact]
    public void R125_A_start_behind_a_lock_runs_the_timer_until_the_workstation_is_found_unlocked()
    {
        _monitor.LockState = SessionLockState.Locked;
        using var coordinator = CreateIdleCoordinator(IdleSettings with { PeriodicEnabled = false, IdleEnabled = false });

        coordinator.Start();
        Assert.True(_timer.IsRunning);

        Pass(ReminderCoordinator.DefaultLockedStartRefresh);
        _monitor.LockState = SessionLockState.Unlocked;
        _timer.RaiseTick();
        Assert.False(_timer.IsRunning);

        coordinator.ApplySettings(IdleSettings);
        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
    }

    [Fact]
    public void R125_A_start_behind_a_lock_runs_the_timer_until_the_unlock_is_heard()
    {
        _monitor.LockState = SessionLockState.Locked;
        using var coordinator = CreateIdleCoordinator(IdleSettings with { PeriodicEnabled = false, IdleEnabled = false });

        coordinator.Start();
        Assert.True(_timer.IsRunning);

        _monitor.RaiseUnlocked();
        Assert.False(_timer.IsRunning);
    }

    [Fact]
    public void R124_A_return_from_idle_closes_an_open_periodic_reminder_and_shows_its_own()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        Pass(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();
        Assert.Equal(["Look away from the screen"], _presenter.Messages);

        Pass(TimeSpan.FromMinutes(10));
        Touch();
        _timer.RaiseTick();

        Assert.Equal(1, _presenter.CloseCount);
        Assert.Equal(0, _presenter.BringToFrontCount);
        Assert.Equal(["Look away from the screen", "You were away"], _presenter.Messages);
        Assert.True(_presenter.IsShowing);
        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
        Assert.Equal("Idle reminder shown in place of the open one: You were away", _log.Lines[^1]);
    }

    [Fact]
    public void R124_A_return_from_idle_closes_an_open_unlock_reminder_too()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        _monitor.RaiseUnlocked();

        Pass(TimeSpan.FromMinutes(25));
        Touch();
        _timer.RaiseTick();

        Assert.Equal(1, _presenter.CloseCount);
        Assert.Equal(["Welcome back", "You were away"], _presenter.Messages);
    }

    [Fact]
    public void R124_A_return_skipped_for_a_call_leaves_the_open_reminder_as_it_is()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        Pass(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        Pass(TimeSpan.FromMinutes(10));
        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };
        Touch();
        _timer.RaiseTick();

        Assert.Equal(0, _presenter.CloseCount);
        Assert.Equal(0, _presenter.BringToFrontCount);
        Assert.Equal(["Look away from the screen"], _presenter.Messages);
        Assert.True(_presenter.IsShowing);
    }

    [Fact]
    public void R124_An_unlock_skipped_for_a_call_leaves_the_open_reminder_as_it_is()
    {
        using var coordinator = CreateCoordinator();
        coordinator.Start();
        _presenter.SimulateShown();
        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };

        _monitor.RaiseUnlocked();

        Assert.Equal(0, _presenter.CloseCount);
        Assert.Equal(0, _presenter.BringToFrontCount);
        Assert.Equal(0, _presenter.ShowCount);
        Assert.True(_presenter.IsShowing);
    }

    [Fact]
    public void R124_With_the_idle_reminder_off_a_return_leaves_the_open_reminder_as_it_is()
    {
        using var coordinator = CreateIdleCoordinator(IdleSettings with { IdleEnabled = false });
        coordinator.Start();
        Pass(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        Pass(TimeSpan.FromMinutes(10));
        Touch();
        _timer.RaiseTick();

        Assert.Equal(0, _presenter.CloseCount);
        Assert.Equal(0, _presenter.BringToFrontCount);
        Assert.Equal(["Look away from the screen"], _presenter.Messages);
    }

    [Fact]
    public void R124_A_return_within_the_debounce_raises_the_open_reminder_with_its_text()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        Pass(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        Pass(TimeSpan.FromSeconds(1));
        Touch();
        _timer.RaiseTick();

        Assert.Equal(0, _presenter.CloseCount);
        Assert.Equal(1, _presenter.BringToFrontCount);
        Assert.Equal(["Look away from the screen"], _presenter.Messages);
        Assert.Equal("Idle reminder: window already open, brought to front", _log.Lines[^1]);
    }

    /// <summary>
    /// The first input of someone who is back can be the Esc or the click that closes the
    /// reminder left open. That reminder has met them: another one a second later would be the
    /// stacking the rules of a return exist to prevent.
    /// </summary>
    [Fact]
    public void R124_A_return_whose_input_closed_the_open_reminder_shows_nothing_more()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        Pass(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();
        Pass(TimeSpan.FromMinutes(10));
        _timer.RaiseTick();
        _log.Clear();
        var reads = _activity.ReadCount;

        Pass(TimeSpan.FromSeconds(1));
        Touch();
        _presenter.SimulateClosed();
        _timer.RaiseTick();

        Assert.Equal(["Look away from the screen"], _presenter.Messages);
        Assert.False(_presenter.IsShowing);
        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
        Assert.Equal(reads, _activity.ReadCount);
        Assert.Equal(
            ["Back from idle after 40 min", "Idle reminder skipped: the open one was just closed"],
            _log.Lines);
    }

    /// <summary>
    /// Only a reminder that went between the previous tick and this one was closed by the input
    /// this tick sees. One that was gone a tick earlier met nobody who is back now.
    /// </summary>
    [Fact]
    public void R124_A_reminder_gone_before_the_previous_tick_does_not_serve_the_return()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        Pass(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();
        _presenter.SimulateClosed();
        Pass(TimeSpan.FromSeconds(1));
        _timer.RaiseTick();

        Pass(TimeSpan.FromMinutes(10));
        Touch();
        _timer.RaiseTick();

        Assert.Equal(["Look away from the screen", "You were away"], _presenter.Messages);
    }

    /// <summary>
    /// A tick can see the Win+L that locks the workstation before the lock itself arrives.
    /// After a long read without input that key ends a stretch, and the reminder it brought is
    /// closed at the lock: nobody came back.
    /// </summary>
    [Fact]
    public void R123_A_lock_right_after_an_idle_reminder_closes_it()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        Pass(TimeSpan.FromMinutes(25));
        Touch();
        _timer.RaiseTick();
        Assert.True(_presenter.IsShowing);

        Pass(TimeSpan.FromMilliseconds(400));
        _monitor.RaiseLocked();

        Assert.Equal(1, _presenter.CloseCount);
        Assert.False(_presenter.IsShowing);
        Assert.Equal("Workstation locked", _log.Lines[^2]);
        Assert.Equal("Idle reminder closed: locked right after it was shown", _log.Lines[^1]);
    }

    /// <summary>
    /// The reminder closed at the lock was shown to nobody, so it does not stand in the way of
    /// the unlock reminder as one shown two seconds ago would (R-011).
    /// </summary>
    [Fact]
    public void R123_The_unlock_after_such_a_lock_is_not_held_to_the_debounce_of_the_closed_reminder()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        Pass(TimeSpan.FromMinutes(25));
        Touch();
        _timer.RaiseTick();
        Pass(TimeSpan.FromMilliseconds(400));
        _monitor.RaiseLocked();

        Pass(TimeSpan.FromSeconds(1));
        _monitor.RaiseUnlocked();

        Assert.Equal(["You were away", "Welcome back"], _presenter.Messages);
        Assert.Equal("Unlock reminder shown: Welcome back", _log.Lines[^1]);
    }

    [Fact]
    public void R123_With_the_unlock_reminder_off_the_unlock_after_such_a_lock_finds_no_reminder()
    {
        using var coordinator = CreateIdleCoordinator(IdleSettings with { UnlockEnabled = false });
        coordinator.Start();
        Pass(TimeSpan.FromMinutes(25));
        Touch();
        _timer.RaiseTick();
        Pass(TimeSpan.FromMilliseconds(400));
        _monitor.RaiseLocked();

        Pass(TimeSpan.FromMinutes(30));
        _monitor.RaiseUnlocked();

        Assert.False(_presenter.IsShowing);
        Assert.Equal(["You were away"], _presenter.Messages);
    }

    [Fact]
    public void R123_A_lock_after_the_debounce_leaves_the_idle_reminder_open()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        Pass(TimeSpan.FromMinutes(25));
        Touch();
        _timer.RaiseTick();

        Pass(TimeSpan.FromSeconds(2));
        _monitor.RaiseLocked();

        Assert.Equal(0, _presenter.CloseCount);
        Assert.True(_presenter.IsShowing);
        Assert.Equal("Workstation locked", _log.Lines[^1]);
    }

    [Fact]
    public void R123_A_lock_right_after_a_periodic_reminder_leaves_it_open()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        Pass(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        Pass(TimeSpan.FromMilliseconds(400));
        _monitor.RaiseLocked();

        Assert.Equal(0, _presenter.CloseCount);
        Assert.True(_presenter.IsShowing);
    }

    /// <summary>
    /// A call to Windows that fails says nothing about the user. Forty minutes into an absence
    /// it must not look like the first key of someone who is back, and it must not cut short
    /// the stretch that the real return then reports.
    /// </summary>
    [Fact]
    public void R120_A_stamp_that_cannot_be_read_is_not_a_return_from_idle()
    {
        using var coordinator = CreateIdleCoordinator(IdleSettings with { PeriodicEnabled = false });
        coordinator.Start();

        Pass(TimeSpan.FromMinutes(40));
        _input.Fails = true;
        _timer.RaiseTick();

        Assert.Empty(_presenter.Messages);
        Assert.Empty(_log.Lines);

        _input.Fails = false;
        Pass(TimeSpan.FromMinutes(1));
        Touch();
        _timer.RaiseTick();

        Assert.Equal(["You were away"], _presenter.Messages);
        Assert.Equal("Back from idle after 41 min", _log.Lines[0]);
    }

    [Fact]
    public void R125_With_the_periodic_reminder_off_the_timer_runs_for_the_idle_reminder()
    {
        using var coordinator = CreateIdleCoordinator(IdleSettings with { PeriodicEnabled = false });

        coordinator.Start();

        Assert.True(_timer.IsRunning);
        Assert.Null(coordinator.Remaining);

        Pass(TimeSpan.FromMinutes(25));
        Touch();
        _timer.RaiseTick();

        Assert.Equal(["You were away"], _presenter.Messages);
        Assert.Null(coordinator.Remaining);
    }

    [Fact]
    public void R125_A_lock_stops_the_timer_of_the_idle_reminder_and_an_unlock_starts_it_again()
    {
        using var coordinator = CreateIdleCoordinator(IdleSettings with { PeriodicEnabled = false });
        coordinator.Start();

        _monitor.RaiseLocked();
        Assert.False(_timer.IsRunning);

        _monitor.RaiseUnlocked();
        Assert.True(_timer.IsRunning);
    }

    [Fact]
    public void R125_With_the_periodic_and_the_idle_reminder_off_no_timer_runs()
    {
        var settings = IdleSettings with { PeriodicEnabled = false, IdleEnabled = false };
        using var coordinator = CreateIdleCoordinator(settings);

        coordinator.Start();
        _monitor.RaiseLocked();
        _monitor.RaiseUnlocked();

        Assert.False(_timer.IsRunning);
    }

    [Fact]
    public void R125_Switching_the_idle_reminder_off_stops_a_timer_that_nothing_else_needs()
    {
        using var coordinator = CreateIdleCoordinator(IdleSettings with { PeriodicEnabled = false });
        coordinator.Start();

        coordinator.ApplySettings(IdleSettings with { PeriodicEnabled = false, IdleEnabled = false });
        Assert.False(_timer.IsRunning);

        coordinator.ApplySettings(IdleSettings with { PeriodicEnabled = false });
        Assert.True(_timer.IsRunning);
    }

    [Fact]
    public void R125_Without_an_input_source_the_timer_runs_for_the_countdown_alone()
    {
        using var coordinator = CreateCoordinator(settings: IdleSettings with { PeriodicEnabled = false });

        coordinator.Start();

        Assert.False(_timer.IsRunning);
    }

    [Fact]
    public void R125_The_last_input_is_read_once_on_every_tick()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        var before = _input.ReadCount;

        for (var tick = 0; tick < 3; tick++)
        {
            Pass(TimeSpan.FromSeconds(1));
            _timer.RaiseTick();
        }

        Assert.Equal(before + 3, _input.ReadCount);
    }

    [Fact]
    public void R125_A_return_and_a_due_reminder_on_one_tick_show_the_return_alone()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();

        Pass(TimeSpan.FromMinutes(30));
        Touch();
        _timer.RaiseTick();

        Assert.Equal(["You were away"], _presenter.Messages);
        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);
    }

    /// <summary>
    /// With no countdown nothing is held back, so the tooltip has no reason to give (R-060),
    /// though the monitor is read for the idle reminder.
    /// </summary>
    [Fact]
    public void R125_With_the_periodic_reminder_off_a_call_is_read_but_not_given_as_a_reason()
    {
        using var coordinator = CreateIdleCoordinator(IdleSettings with { PeriodicEnabled = false });
        coordinator.Start();
        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };

        for (var reading = 0; reading < 3; reading++)
        {
            Pass(TimeSpan.FromSeconds(10));
            _timer.RaiseTick();
        }

        Assert.True(_activity.ReadCount > 0);
        Assert.Equal(ReminderSuppression.None, coordinator.Suppression);
    }

    [Fact]
    public void R112_A_return_from_idle_logs_the_stretch_and_the_reminder()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();

        Pass(new TimeSpan(0, 25, 59));
        Touch();
        _timer.RaiseTick();

        Assert.Equal(["Back from idle after 25 min", "Idle reminder shown: You were away"], _log.Lines);
    }

    // ----- R-130: the switch for all reminders -----

    private static readonly ReminderSettings AllOff = IdleSettings with { RemindersEnabled = false };

    /// <summary>
    /// The three reminders' own switches are on. Half an hour passes, the user comes back from
    /// idle, locks and unlocks: each of the three would have appeared.
    /// </summary>
    [Fact]
    public void R130_With_all_reminders_off_nothing_appears_and_no_timer_runs()
    {
        using var coordinator = CreateIdleCoordinator(AllOff);
        coordinator.Start();

        Assert.Null(coordinator.Remaining);
        Assert.False(_timer.IsRunning);

        Pass(TimeSpan.FromMinutes(45));
        Touch();
        _monitor.RaiseLocked();
        Pass(TimeSpan.FromMinutes(5));
        _monitor.RaiseUnlocked();

        Assert.Empty(_presenter.Messages);
        Assert.Null(coordinator.Remaining);
        Assert.False(_timer.IsRunning);
        Assert.Equal(0, _activity.ReadCount);
        Assert.Equal(
            [
                "Workstation locked",
                "Workstation unlocked",
                "Unlock reminder skipped: all reminders switched off",
            ],
            _log.Lines);
    }

    /// <summary>The stopped timer is not the only thing that keeps a tick from acting.</summary>
    [Fact]
    public void R130_A_tick_while_all_reminders_are_off_reads_and_shows_nothing()
    {
        using var coordinator = CreateIdleCoordinator(AllOff);
        coordinator.Start();
        var reads = _input.ReadCount;

        Pass(TimeSpan.FromMinutes(45));
        Touch();
        _timer.RaiseTick();

        Assert.Equal(reads, _input.ReadCount);
        Assert.Equal(0, _activity.ReadCount);
        Assert.Empty(_presenter.Messages);
        Assert.Empty(_log.Lines);
    }

    [Fact]
    public void R130_Switching_all_reminders_off_closes_the_open_one()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        Pass(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();
        Assert.True(_presenter.IsShowing);
        _log.Clear();

        coordinator.ApplySettings(AllOff);

        Assert.Equal(1, _presenter.CloseCount);
        Assert.False(_presenter.IsShowing);
        Assert.False(_timer.IsRunning);
        Assert.Equal(
            [
                "Settings applied: " + DecisionLog.Summary(AllOff),
                "Open reminder closed: all reminders switched off",
            ],
            _log.Lines);
    }

    [Fact]
    public void R130_Switching_all_reminders_off_with_none_open_closes_nothing()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();

        coordinator.ApplySettings(AllOff);

        Assert.Equal(0, _presenter.CloseCount);
        Assert.Equal(["Settings applied: " + DecisionLog.Summary(AllOff)], _log.Lines);
    }

    /// <summary>Only the switch for all closes a reminder; switching off the one that shows it does not.</summary>
    [Fact]
    public void R130_A_save_that_leaves_the_switch_on_leaves_an_open_reminder_open()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        Pass(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();

        coordinator.ApplySettings(IdleSettings with { PeriodicEnabled = false });

        Assert.Equal(0, _presenter.CloseCount);
        Assert.True(_presenter.IsShowing);
    }

    /// <summary>
    /// The example of the requirement: off after 10 minutes, an unlock in between, on again 50
    /// minutes later. The key pressed right after the switch is no return from those 50 minutes.
    /// </summary>
    [Fact]
    public void R130_Switching_them_on_again_shows_nothing_and_starts_a_whole_interval()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        Pass(TimeSpan.FromMinutes(10));
        coordinator.ApplySettings(AllOff);
        Pass(TimeSpan.FromMinutes(20));
        _monitor.RaiseLocked();
        _monitor.RaiseUnlocked();
        Pass(TimeSpan.FromMinutes(30));

        coordinator.ApplySettings(IdleSettings);

        Assert.True(_timer.IsRunning);
        Assert.Equal(TimeSpan.FromMinutes(30), coordinator.Remaining);

        Pass(TimeSpan.FromSeconds(1));
        Touch();
        _timer.RaiseTick();

        Assert.Empty(_presenter.Messages);

        Pass(new TimeSpan(0, 29, 59));
        _timer.RaiseTick();

        Assert.Equal(["Look away from the screen"], _presenter.Messages);
    }

    [Fact]
    public void R130_Switching_them_off_forgets_that_a_reminder_was_being_held_back()
    {
        using var coordinator = CreateIdleCoordinator();
        coordinator.Start();
        _activity.Snapshot = ActivitySnapshot.Idle with { MicrophoneInUse = true };
        Pass(TimeSpan.FromMinutes(30));
        _timer.RaiseTick();
        Assert.Equal(ReminderSuppression.MicrophoneInUse, coordinator.Suppression);

        coordinator.ApplySettings(AllOff);

        Assert.Equal(ReminderSuppression.None, coordinator.Suppression);
    }

    [Fact]
    public void R130_A_start_behind_a_lock_with_all_reminders_off_waits_and_then_stops_the_timer()
    {
        _monitor.LockState = SessionLockState.Locked;
        using var coordinator = CreateIdleCoordinator(AllOff);
        coordinator.Start();
        Assert.True(_timer.IsRunning);

        Pass(ReminderCoordinator.DefaultLockedStartRefresh);
        _monitor.LockState = SessionLockState.Unlocked;
        _timer.RaiseTick();

        Assert.False(_timer.IsRunning);
        Assert.Null(coordinator.Remaining);
        Assert.Empty(_presenter.Messages);
        Assert.Equal(["Workstation locked at the start", "Workstation found unlocked"], _log.Lines);
    }

    private sealed class FakeSessionMonitor : ISessionMonitor
    {
        public bool Started { get; private set; }

        public bool Disposed { get; private set; }

        private SessionLockState _lockState = SessionLockState.Unlocked;

        /// <summary>How often the coordinator asked whether the workstation is locked.</summary>
        public int LockedReadCount { get; private set; }

        /// <summary>Whether it ever asked before <see cref="Start"/> had been called.</summary>
        public bool AskedBeforeStarted { get; private set; }

        /// <summary>What the monitor answers when asked what the session is now.</summary>
        public SessionLockState LockState
        {
            get
            {
                LockedReadCount++;
                AskedBeforeStarted |= !Started;
                return _lockState;
            }

            set => _lockState = value;
        }

        public event EventHandler? Unlocked;

        public event EventHandler? Locked;

        public void Start() => Started = true;

        public void RaiseUnlocked() => Unlocked?.Invoke(this, EventArgs.Empty);

        public void RaiseLocked() => Locked?.Invoke(this, EventArgs.Empty);

        public void Dispose() => Disposed = true;
    }

    private sealed class FakePresenter : IReminderPresenter
    {
        public int ShowCount { get; private set; }

        public int BringToFrontCount { get; private set; }

        public bool IsShowing { get; private set; }

        /// <summary>Every message handed to Show, in order, so a test can say which reminder it was.</summary>
        public List<string> Messages { get; } = [];

        public void Show(string message)
        {
            ShowCount++;
            Messages.Add(message);
            IsShowing = true;
        }

        public void BringToFront() => BringToFrontCount++;

        public int CloseCount { get; private set; }

        public void Close()
        {
            CloseCount++;
            IsShowing = false;
        }

        public void SimulateShown() => IsShowing = true;

        public void SimulateClosed() => IsShowing = false;
    }

    /// <summary>Ticks only when the test says so, so half an hour costs nothing.</summary>
    private sealed class FakeTimer : IPeriodicTimer
    {
        public bool IsRunning { get; private set; }

        public bool Disposed { get; private set; }

        public event EventHandler? Tick;

        public void Start() => IsRunning = true;

        public void Stop() => IsRunning = false;

        public void RaiseTick() => Tick?.Invoke(this, EventArgs.Empty);

        public void Dispose()
        {
            IsRunning = false;
            Disposed = true;
        }
    }

    /// <summary>Sees whatever the test says, and counts how often it was asked.</summary>
    private sealed class FakeActivityMonitor : IActivityMonitor
    {
        public ActivitySnapshot Snapshot { get; set; } = ActivitySnapshot.Idle;

        public int ReadCount { get; private set; }

        public ActivitySnapshot Read()
        {
            ReadCount++;
            return Snapshot;
        }
    }

    /// <summary>
    /// The system tick count and the stamp of the last input, both moved by the test: time
    /// passes with <see cref="Pass"/>, and an input is made with <see cref="Touch"/>.
    /// </summary>
    private sealed class FakeLastInputSource : ILastInputSource
    {
        public long Now { get; set; } = 453_000_000;

        public long LastInput { get; set; } = 453_000_000;

        public int ReadCount { get; private set; }

        /// <summary>While true, a reading is that of a call to Windows that failed.</summary>
        public bool Fails { get; set; }

        public LastInputReading Read()
        {
            ReadCount++;
            return Fails ? LastInputReading.NoInput(Now) : new LastInputReading(Now, LastInput);
        }
    }

    private sealed class MutableClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; private set; } = now;

        public void Advance(TimeSpan delta) => UtcNow += delta;
    }
}
