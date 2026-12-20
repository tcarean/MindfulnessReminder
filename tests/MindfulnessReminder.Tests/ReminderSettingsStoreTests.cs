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

using System.Globalization;
using MindfulnessReminder.Core;

namespace MindfulnessReminder.Tests;

/// <summary>
/// The settings and where they are kept. Most of these are about reading a registry someone
/// else may have written: a fresh machine, a half-written key, a value edited by hand. None
/// of those may stop the app starting, and none may produce an interval the scheduler cannot
/// live with.
/// </summary>
public class ReminderSettingsStoreTests
{
    private readonly FakeRegistryStore _registry = new();

    private RegistrySettingsStore Store() => new(_registry);

    [Fact]
    public void R051_The_defaults_are_on_and_thirty_minutes()
    {
        Assert.True(ReminderSettings.Default.PeriodicEnabled);
        Assert.Equal(30, ReminderSettings.Default.IntervalMinutes);
    }

    [Fact]
    public void R051_An_empty_registry_gives_the_defaults()
    {
        Assert.Equal(ReminderSettings.Default, Store().Load());
    }

    /// <summary>
    /// A key the account may not read (a policy, security software) is no more a reason to
    /// fail to start than a missing one: the defaults stand.
    /// </summary>
    [Theory]
    [InlineData(typeof(System.Security.SecurityException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(IOException))]
    public void R051_A_registry_that_refuses_to_be_read_gives_the_defaults(Type refusal)
    {
        var registry = new FakeRegistryStore { ReadRefusal = (Exception)Activator.CreateInstance(refusal)! };

        Assert.Equal(ReminderSettings.Default, new RegistrySettingsStore(registry).Load());
    }

    [Theory]
    [InlineData(true, 15)]
    [InlineData(false, 30)]
    [InlineData(true, ReminderSettings.MinIntervalMinutes)]
    [InlineData(true, ReminderSettings.MaxIntervalMinutes)]
    public void R052_Settings_round_trip(bool enabled, int minutes)
    {
        var settings = new ReminderSettings(enabled, minutes);

        Store().Save(settings);

        Assert.Equal(settings, Store().Load());
    }

    [Fact]
    public void R050_The_settings_live_under_the_key_the_autostart_marker_already_uses()
    {
        Store().Save(new ReminderSettings(true, 15));

        Assert.Equal(StartupRegistrar.SettingsKeyPath, RegistrySettingsStore.KeyPath);
        Assert.True(_registry.Contains(
            StartupRegistrar.SettingsKeyPath, RegistrySettingsStore.IntervalValueName));
    }

    [Fact]
    public void R050_Saving_the_settings_does_not_disturb_the_autostart_marker()
    {
        _registry.SetString(
            StartupRegistrar.SettingsKeyPath, StartupRegistrar.RegisteredMarkerValueName, "1");

        Store().Save(new ReminderSettings(false, 60));

        Assert.Equal(
            "1",
            _registry.GetString(
                StartupRegistrar.SettingsKeyPath, StartupRegistrar.RegisteredMarkerValueName));
    }

    [Fact]
    public void R051_A_corrupt_interval_falls_back_to_the_default_rather_than_failing()
    {
        _registry.SetString(
            RegistrySettingsStore.KeyPath, RegistrySettingsStore.IntervalValueName, "half an hour");

        Assert.Equal(ReminderSettings.DefaultIntervalMinutes, Store().Load().IntervalMinutes);
    }

    [Fact]
    public void R051_An_unrecognised_enabled_flag_falls_back_to_the_default()
    {
        _registry.SetString(
            RegistrySettingsStore.KeyPath, RegistrySettingsStore.EnabledValueName, "yes please");

        Assert.Equal(ReminderSettings.Default.PeriodicEnabled, Store().Load().PeriodicEnabled);
    }

    /// <summary>
    /// A hand-edited zero would otherwise mean a reminder on every tick of the timer.
    /// </summary>
    [Theory]
    [InlineData("0", ReminderSettings.MinIntervalMinutes)]
    [InlineData("-5", ReminderSettings.MinIntervalMinutes)]
    [InlineData("99999", ReminderSettings.MaxIntervalMinutes)]
    public void R051_An_out_of_range_interval_in_the_registry_is_clamped(string stored, int expected)
    {
        _registry.SetString(
            RegistrySettingsStore.KeyPath, RegistrySettingsStore.IntervalValueName, stored);

        Assert.Equal(expected, Store().Load().IntervalMinutes);
    }

    [Fact]
    public void R051_Saving_clamps_too_so_the_registry_never_holds_an_impossible_value()
    {
        Store().Save(new ReminderSettings(true, 0));

        Assert.Equal(
            ReminderSettings.MinIntervalMinutes.ToString(),
            _registry.GetString(
                RegistrySettingsStore.KeyPath, RegistrySettingsStore.IntervalValueName));
    }

    [Fact]
    public void R052_The_enabled_flag_survives_a_disabled_save()
    {
        Store().Save(new ReminderSettings(false, 30));

        Assert.False(Store().Load().PeriodicEnabled);
    }

    [Theory]
    [InlineData(ReminderSettings.MinIntervalMinutes - 1, false)]
    [InlineData(ReminderSettings.MinIntervalMinutes, true)]
    [InlineData(ReminderSettings.MaxIntervalMinutes, true)]
    [InlineData(ReminderSettings.MaxIntervalMinutes + 1, false)]
    public void R043_The_dialog_range_check_matches_the_clamp(int minutes, bool inRange)
    {
        Assert.Equal(inRange, ReminderSettings.IsIntervalInRange(minutes));

        // The clamp itself is asked too: a check and a clamp that only share two constants
        // today would otherwise be free to part.
        var clamped = new ReminderSettings(true, minutes).Normalize().IntervalMinutes;
        Assert.Equal(inRange, clamped == minutes);
    }

    /// <summary>
    /// The retry gap's check has the interval's four rows. Looser than the clamp, the dialog
    /// would save a gap of 1 that <c>Normalize</c> then turns into 5 without telling the user
    /// (CR-16 of the review of 2026-11-13). In range is also what the clamp leaves alone.
    /// </summary>
    [Theory]
    [InlineData(ReminderSettings.MinRetrySeconds - 1, false)]
    [InlineData(ReminderSettings.MinRetrySeconds, true)]
    [InlineData(ReminderSettings.MaxRetrySeconds, true)]
    [InlineData(ReminderSettings.MaxRetrySeconds + 1, false)]
    public void R043_The_dialog_retry_range_check_matches_the_clamp(int seconds, bool inRange)
    {
        Assert.Equal(inRange, ReminderSettings.IsRetryInRange(seconds));

        var clamped = (ReminderSettings.Default with { RetrySeconds = seconds }).Normalize().RetrySeconds;
        Assert.Equal(inRange, clamped == seconds);
    }

    // ------------------------------------------------------------------- the two pauses

    [Fact]
    public void R052_Both_pauses_and_the_retry_gap_survive_a_round_trip()
    {
        var store = new RegistrySettingsStore(_registry);

        var saved = new ReminderSettings(true, 45)
        {
            PauseWhileMicrophoneInUse = false,
            PauseWhileFullScreen = true,
            RetrySeconds = 90,
        };

        store.Save(saved);

        Assert.Equal(saved, store.Load());
    }

    /// <summary>An upgrade from a version that never wrote them: both on, 20 seconds.</summary>
    [Fact]
    public void R051_A_registry_without_the_pause_values_lands_on_the_defaults()
    {
        var store = new RegistrySettingsStore(_registry);
        store.Save(new ReminderSettings(true, 30));

        _registry.DeleteValue(RegistrySettingsStore.KeyPath, RegistrySettingsStore.PauseMicrophoneValueName);
        _registry.DeleteValue(RegistrySettingsStore.KeyPath, RegistrySettingsStore.PauseFullScreenValueName);
        _registry.DeleteValue(RegistrySettingsStore.KeyPath, RegistrySettingsStore.RetryValueName);

        var loaded = store.Load();

        Assert.True(loaded.PauseWhileMicrophoneInUse);
        Assert.True(loaded.PauseWhileFullScreen);
        Assert.Equal(ReminderSettings.DefaultRetrySeconds, loaded.RetrySeconds);
    }

    [Theory]
    [InlineData("yes")]
    [InlineData("")]
    [InlineData("2")]
    public void R051_A_hand_edited_pause_flag_falls_back_to_the_default(string written)
    {
        _registry.SetString(
            RegistrySettingsStore.KeyPath,
            RegistrySettingsStore.PauseMicrophoneValueName,
            written);

        Assert.True(new RegistrySettingsStore(_registry).Load().PauseWhileMicrophoneInUse);
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("")]
    public void R051_A_corrupt_retry_gap_falls_back_to_the_default(string written)
    {
        _registry.SetString(
            RegistrySettingsStore.KeyPath,
            RegistrySettingsStore.RetryValueName,
            written);

        Assert.Equal(
            ReminderSettings.DefaultRetrySeconds,
            new RegistrySettingsStore(_registry).Load().RetrySeconds);
    }

    /// <summary>
    /// Clamped, not rejected -- the same rule the interval follows. A hand-edited 0 would
    /// otherwise read the registry on every tick of the timer.
    /// </summary>
    [Theory]
    [InlineData("0", ReminderSettings.MinRetrySeconds)]
    [InlineData("1", ReminderSettings.MinRetrySeconds)]
    [InlineData("-40", ReminderSettings.MinRetrySeconds)]
    [InlineData("99999", ReminderSettings.MaxRetrySeconds)]
    public void R051_An_out_of_range_retry_gap_is_clamped(string written, int expected)
    {
        _registry.SetString(
            RegistrySettingsStore.KeyPath,
            RegistrySettingsStore.RetryValueName,
            written);

        Assert.Equal(expected, new RegistrySettingsStore(_registry).Load().RetrySeconds);
    }

    [Fact]
    public void R051_Saving_clamps_the_retry_gap_before_it_reaches_the_registry()
    {
        var store = new RegistrySettingsStore(_registry);

        store.Save(new ReminderSettings(true, 30) { RetrySeconds = 9999 });

        Assert.Equal(
            ReminderSettings.MaxRetrySeconds.ToString(CultureInfo.InvariantCulture),
            _registry.GetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.RetryValueName));
    }

    // ------------------------------------------------- the unlock switch and the two messages

    [Fact]
    public void R040_The_defaults_have_the_unlock_reminder_on_and_the_same_message_on_both()
    {
        Assert.True(ReminderSettings.Default.UnlockEnabled);
        Assert.Equal(ReminderSettings.DefaultMessage, ReminderSettings.Default.UnlockMessage);
        Assert.Equal(ReminderSettings.DefaultMessage, ReminderSettings.Default.PeriodicMessage);
    }

    [Fact]
    public void R052_The_unlock_switch_and_both_messages_survive_a_round_trip()
    {
        var saved = new ReminderSettings(true, 30)
        {
            UnlockEnabled = false,
            UnlockMessage = "Welcome back",
            PeriodicMessage = "Look away from the screen",
        };

        Store().Save(saved);

        Assert.Equal(saved, Store().Load());
    }

    /// <summary>An upgrade from a build that never wrote them: on, and the old text on both.</summary>
    [Fact]
    public void R051_A_registry_without_the_unlock_values_lands_on_the_defaults()
    {
        Store().Save(new ReminderSettings(true, 30)
        {
            UnlockEnabled = false,
            UnlockMessage = "a",
            PeriodicMessage = "b",
        });

        _registry.DeleteValue(RegistrySettingsStore.KeyPath, RegistrySettingsStore.UnlockEnabledValueName);
        _registry.DeleteValue(RegistrySettingsStore.KeyPath, RegistrySettingsStore.UnlockMessageValueName);
        _registry.DeleteValue(RegistrySettingsStore.KeyPath, RegistrySettingsStore.PeriodicMessageValueName);

        var loaded = Store().Load();

        Assert.True(loaded.UnlockEnabled);
        Assert.Equal(ReminderSettings.DefaultMessage, loaded.UnlockMessage);
        Assert.Equal(ReminderSettings.DefaultMessage, loaded.PeriodicMessage);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\r\n")]
    public void R051_A_blank_message_in_the_registry_reads_as_the_default(string written)
    {
        _registry.SetString(
            RegistrySettingsStore.KeyPath, RegistrySettingsStore.PeriodicMessageValueName, written);

        Assert.Equal(ReminderSettings.DefaultMessage, Store().Load().PeriodicMessage);
    }

    /// <summary>Cut, not rejected: a hand-edited message cannot push the text into the Close button.</summary>
    [Fact]
    public void R051_An_over_long_message_in_the_registry_is_cut_at_the_limit()
    {
        _registry.SetString(
            RegistrySettingsStore.KeyPath,
            RegistrySettingsStore.UnlockMessageValueName,
            new string('x', ReminderSettings.MaxMessageLength + 20));

        Assert.Equal(
            new string('x', ReminderSettings.MaxMessageLength),
            Store().Load().UnlockMessage);
    }

    [Fact]
    public void R041_Saving_normalizes_the_messages_before_they_reach_the_registry()
    {
        Store().Save(new ReminderSettings(true, 30)
        {
            UnlockMessage = "  Breathe\r\nout  ",
            PeriodicMessage = " ",
        });

        Assert.Equal(
            "Breathe  out",
            _registry.GetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.UnlockMessageValueName));
        Assert.Equal(
            ReminderSettings.DefaultMessage,
            _registry.GetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.PeriodicMessageValueName));
    }

    [Theory]
    [InlineData("Ground yourself", "Ground yourself")]
    [InlineData("  Breathe  ", "Breathe")]
    [InlineData("one\ttwo", "one two")]
    [InlineData(null, "Ground yourself")]
    public void R041_Message_normalization_keeps_what_it_can(string? written, string expected)
    {
        Assert.Equal(expected, ReminderSettings.NormalizeMessage(written));
    }

    /// <summary>A message cut at the limit does not end in the space it was cut after.</summary>
    [Fact]
    public void R041_A_message_cut_at_the_limit_is_trimmed_after_the_cut()
    {
        var written = new string('x', ReminderSettings.MaxMessageLength - 1) + " yyyy";

        Assert.Equal(
            new string('x', ReminderSettings.MaxMessageLength - 1),
            ReminderSettings.NormalizeMessage(written));
    }

    /// <summary>
    /// The limit counts UTF-16 units, and a character outside the basic plane takes two: a
    /// cut that falls between them must not leave the first half behind (CR-07).
    /// </summary>
    [Fact]
    public void R041_A_message_cut_at_the_limit_does_not_end_in_half_a_character()
    {
        var letters = new string('x', ReminderSettings.MaxMessageLength - 1);

        Assert.Equal(letters, ReminderSettings.NormalizeMessage(letters + "\U0001F600 and more"));
    }

    /// <summary>
    /// Half a character at the end is dropped whatever the length: the version that cut
    /// through a pair could also save the result, 50 units ending in the first half, and a
    /// value stored so is not over the limit and never reaches the cut.
    /// </summary>
    [Theory]
    [InlineData(49, "")]
    [InlineData(7, "")]
    [InlineData(7, " ")]
    public void R041_A_message_that_ends_in_half_a_character_loses_it_whatever_its_length(
        int letters,
        string before)
    {
        // The half is added here and not in the rows: an attribute stores its strings as
        // UTF-8, which has no form for it, so a row would hand the test U+FFFD instead.
        var written = new string('x', letters) + before + "\uD83D";

        Assert.Equal(new string('x', letters), ReminderSettings.NormalizeMessage(written));
    }

    /// <summary>
    /// "Never" holds for more than one: with the last half gone, what was before it is the
    /// end, and it can be a half too. Without this a second pass would change the text again.
    /// </summary>
    [Theory]
    [InlineData(7, false, false)]
    [InlineData(7, true, false)]
    [InlineData(48, false, true)]
    public void R041_A_message_that_ends_in_several_halves_loses_them_all(
        int letters,
        bool spaceBetween,
        bool wholeCharacterAfter)
    {
        const string Half = "\uD83D";
        var written = new string('x', letters) + Half
                      + (spaceBetween ? " " : string.Empty)
                      + (wholeCharacterAfter ? "\U0001F600 and more" : Half);

        var normalized = ReminderSettings.NormalizeMessage(written);

        Assert.Equal(new string('x', letters), normalized);
        Assert.Equal(normalized, ReminderSettings.NormalizeMessage(normalized));
    }

    [Fact]
    public void R041_A_message_that_is_nothing_but_half_a_character_reads_as_the_default()
    {
        Assert.Equal(ReminderSettings.DefaultMessage, ReminderSettings.NormalizeMessage(" \uD83D "));
    }

    /// <summary>A pair that ends exactly at the limit is whole, and stays.</summary>
    [Fact]
    public void R041_A_character_of_two_units_that_ends_at_the_limit_is_kept()
    {
        var written = new string('x', ReminderSettings.MaxMessageLength - 2) + "\U0001F600";

        Assert.Equal(written, ReminderSettings.NormalizeMessage(written + " and more"));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("x", true)]
    [InlineData("  x  ", true)]
    public void R043_The_dialog_message_check_refuses_blank_and_accepts_text(string? message, bool acceptable)
    {
        Assert.Equal(acceptable, ReminderSettings.IsMessageAcceptable(message));
    }

    [Fact]
    public void R043_The_dialog_message_check_matches_the_length_limit()
    {
        Assert.True(ReminderSettings.IsMessageAcceptable(new string('x', ReminderSettings.MaxMessageLength)));
        Assert.False(ReminderSettings.IsMessageAcceptable(new string('x', ReminderSettings.MaxMessageLength + 1)));
    }

    // ----- The idle reminder's three settings (R-120, R-121) -----

    [Fact]
    public void R120_The_idle_reminder_ships_on_after_twenty_minutes_with_the_same_message()
    {
        Assert.True(ReminderSettings.Default.IdleEnabled);
        Assert.Equal(20, ReminderSettings.DefaultIdleMinutes);
        Assert.Equal(ReminderSettings.DefaultIdleMinutes, ReminderSettings.Default.IdleMinutes);
        Assert.Equal(TimeSpan.FromMinutes(20), ReminderSettings.Default.IdleThreshold);
        Assert.Equal(ReminderSettings.DefaultMessage, ReminderSettings.Default.IdleMessage);
    }

    [Theory]
    [InlineData(0, ReminderSettings.MinIdleMinutes)]
    [InlineData(-5, ReminderSettings.MinIdleMinutes)]
    [InlineData(1, 1)]
    [InlineData(20, 20)]
    [InlineData(480, 480)]
    [InlineData(1000, ReminderSettings.MaxIdleMinutes)]
    public void R120_Idle_minutes_out_of_range_are_clamped_to_the_nearer_bound(int written, int kept)
    {
        var settings = new ReminderSettings(true, 30) { IdleMinutes = written }.Normalize();

        Assert.Equal(kept, settings.IdleMinutes);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(480, true)]
    [InlineData(481, false)]
    public void R043_The_dialog_idle_minutes_check_matches_the_clamp(int minutes, bool inRange)
    {
        Assert.Equal(inRange, ReminderSettings.IsIdleMinutesInRange(minutes));
    }

    [Fact]
    public void R041_The_idle_message_is_normalized_like_the_other_two()
    {
        var settings = new ReminderSettings(true, 30) { IdleMessage = "  Welcome\tback\r\n" }.Normalize();

        Assert.Equal("Welcome back", settings.IdleMessage);
        Assert.Equal(
            ReminderSettings.DefaultMessage,
            new ReminderSettings(true, 30) { IdleMessage = "   " }.Normalize().IdleMessage);
    }

    [Fact]
    public void R052_The_idle_switch_minutes_and_message_survive_a_round_trip()
    {
        var saved = new ReminderSettings(true, 30)
        {
            IdleEnabled = false,
            IdleMinutes = 45,
            IdleMessage = "Welcome back",
        };

        Store().Save(saved);

        Assert.Equal(saved, Store().Load());
    }

    [Fact]
    public void R050_The_idle_values_are_written_as_strings_under_their_own_names()
    {
        Store().Save(new ReminderSettings(true, 30)
        {
            IdleEnabled = false,
            IdleMinutes = 45,
            IdleMessage = "Welcome back",
        });

        Assert.Equal("IdleReminderEnabled", RegistrySettingsStore.IdleEnabledValueName);
        Assert.Equal("IdleMinutes", RegistrySettingsStore.IdleMinutesValueName);
        Assert.Equal("IdleMessage", RegistrySettingsStore.IdleMessageValueName);
        Assert.Equal(
            "0",
            _registry.GetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.IdleEnabledValueName));
        Assert.Equal(
            "45",
            _registry.GetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.IdleMinutesValueName));
        Assert.Equal(
            "Welcome back",
            _registry.GetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.IdleMessageValueName));
    }

    /// <summary>An upgrade from a build that never wrote them: on, after 20 minutes, the old text.</summary>
    [Fact]
    public void R051_A_registry_without_the_idle_values_lands_on_the_defaults()
    {
        Store().Save(new ReminderSettings(true, 30)
        {
            IdleEnabled = false,
            IdleMinutes = 45,
            IdleMessage = "a",
        });

        _registry.DeleteValue(RegistrySettingsStore.KeyPath, RegistrySettingsStore.IdleEnabledValueName);
        _registry.DeleteValue(RegistrySettingsStore.KeyPath, RegistrySettingsStore.IdleMinutesValueName);
        _registry.DeleteValue(RegistrySettingsStore.KeyPath, RegistrySettingsStore.IdleMessageValueName);

        var loaded = Store().Load();

        Assert.True(loaded.IdleEnabled);
        Assert.Equal(ReminderSettings.DefaultIdleMinutes, loaded.IdleMinutes);
        Assert.Equal(ReminderSettings.DefaultMessage, loaded.IdleMessage);
    }

    [Theory]
    [InlineData("abc", ReminderSettings.DefaultIdleMinutes)]
    [InlineData("", ReminderSettings.DefaultIdleMinutes)]
    [InlineData("99999999999", ReminderSettings.DefaultIdleMinutes)]
    [InlineData("0", ReminderSettings.MinIdleMinutes)]
    [InlineData("99999", ReminderSettings.MaxIdleMinutes)]
    public void R051_Hand_edited_idle_minutes_fall_back_or_are_clamped(string written, int read)
    {
        _registry.SetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.IdleMinutesValueName, written);

        Assert.Equal(read, Store().Load().IdleMinutes);
    }

    [Fact]
    public void R051_A_hand_edited_idle_switch_falls_back_to_on()
    {
        _registry.SetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.IdleEnabledValueName, "yes");

        Assert.True(Store().Load().IdleEnabled);
    }

    [Fact]
    public void R052_The_switch_for_all_reminders_survives_a_round_trip_beside_the_three_others()
    {
        var saved = new ReminderSettings(true, 30) { RemindersEnabled = false, IdleEnabled = false };

        Store().Save(saved);

        Assert.Equal(saved, Store().Load());
    }

    [Fact]
    public void R050_The_switch_for_all_reminders_is_written_as_a_string_under_its_own_name()
    {
        Assert.Equal("RemindersEnabled", RegistrySettingsStore.RemindersEnabledValueName);

        Store().Save(ReminderSettings.Default with { RemindersEnabled = false });
        Assert.Equal(
            "0",
            _registry.GetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.RemindersEnabledValueName));

        Store().Save(ReminderSettings.Default);
        Assert.Equal(
            "1",
            _registry.GetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.RemindersEnabledValueName));
    }

    /// <summary>An upgrade from a build that never wrote it must not silence anyone.</summary>
    [Fact]
    public void R051_A_registry_without_the_switch_for_all_reminders_reads_it_as_on()
    {
        Store().Save(ReminderSettings.Default with { RemindersEnabled = false });
        _registry.DeleteValue(RegistrySettingsStore.KeyPath, RegistrySettingsStore.RemindersEnabledValueName);

        Assert.True(Store().Load().RemindersEnabled);
    }

    [Fact]
    public void R051_A_hand_edited_switch_for_all_reminders_falls_back_to_on()
    {
        _registry.SetString(
            RegistrySettingsStore.KeyPath,
            RegistrySettingsStore.RemindersEnabledValueName,
            "no");

        Assert.True(Store().Load().RemindersEnabled);
    }

    /// <summary>A reminder is active when both its own switch and the one for all are on.</summary>
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void R130_A_reminder_is_active_when_its_own_switch_and_the_one_for_all_are_on(
        bool all,
        bool own,
        bool active)
    {
        var settings = new ReminderSettings(own, 30)
        {
            RemindersEnabled = all,
            UnlockEnabled = own,
            IdleEnabled = own,
        };

        Assert.Equal(active, settings.PeriodicActive);
        Assert.Equal(active, settings.UnlockActive);
        Assert.Equal(active, settings.IdleActive);
    }

    [Fact]
    public void R050_The_unlock_switch_is_written_as_the_same_one_and_zero_strings_as_the_others()
    {
        Store().Save(new ReminderSettings(true, 30) { UnlockEnabled = false });

        Assert.Equal(
            "0",
            _registry.GetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.UnlockEnabledValueName));
    }

    /// <summary>Strings, not DWORDs, so IRegistryStore stays the four methods it had.</summary>
    [Fact]
    public void R050_The_pause_flags_are_written_as_the_same_one_and_zero_strings_as_the_others()
    {
        var store = new RegistrySettingsStore(_registry);

        store.Save(new ReminderSettings(true, 30)
        {
            PauseWhileMicrophoneInUse = true,
            PauseWhileFullScreen = false,
        });

        Assert.Equal(
            "1",
            _registry.GetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.PauseMicrophoneValueName));
        Assert.Equal(
            "0",
            _registry.GetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.PauseFullScreenValueName));
    }
}
