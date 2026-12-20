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
/// The lines of the decision log that do not come out of the coordinator: the stamp and the
/// folding (R-110), the start line (R-111), the settings and auto-start lines (R-113), the crash
/// line (R-114) and the exit line (R-115). The coordinator's lines (R-112) are in
/// ReminderCoordinatorTests, on its fakes; the file itself in LogSetupTests.
/// </summary>
public class DecisionLogTests
{
    private const string Banner = "Mindfulness Reminder 1.4.0";

    private const string DefaultSummary =
        "reminders on, periodic on every 30 min, unlock on, idle on after 20 min, pause for mic on, "
        + "pause for full screen on, retry 20 s, "
        + "messages \"Ground yourself\" / \"Ground yourself\" / \"Ground yourself\"";

    private const string ValueName = "MindfulnessReminder";
    private const string ExePath = @"C:\Apps\MindfulnessReminder\MindfulnessReminder.exe";

    private readonly FakeDecisionLog _log = new();
    private readonly FakeRegistryStore _registry = new();

    // ----- R-110: the stamp and the folding -----

    private const string LogFolder = @"C:\Apps\MindfulnessReminder\Logs";

    [Fact]
    public void R110_The_stamp_is_the_local_time_to_a_tenth_of_a_millisecond_and_its_offset()
    {
        var at = new DateTimeOffset(2026, 10, 26, 8, 17, 9, 123, TimeSpan.FromHours(2)).AddTicks(4_567);

        Assert.Equal("2026-10-26 08:17:09.1234 +02:00", DecisionLog.Stamp(at));
    }

    /// <summary>
    /// On 2026-10-25 the clock goes back from 04:00 to 03:00 in Romania: the half hour after
    /// 03:00 happens twice, and the offset is what tells the two apart (Q12 of the second review).
    /// </summary>
    [Fact]
    public void R110_The_hour_repeated_in_autumn_reads_as_two_offsets()
    {
        var summer = new DateTimeOffset(2026, 10, 25, 3, 30, 0, TimeSpan.FromHours(3));
        var winter = new DateTimeOffset(2026, 10, 25, 3, 30, 0, TimeSpan.FromHours(2));

        Assert.Equal("2026-10-25 03:30:00.0000 +03:00", DecisionLog.Stamp(summer));
        Assert.Equal("2026-10-25 03:30:00.0000 +02:00", DecisionLog.Stamp(winter));
    }

    [Fact]
    public void R110_An_offset_west_of_Greenwich_is_written_with_a_minus()
    {
        var at = new DateTimeOffset(2026, 1, 2, 23, 4, 5, TimeSpan.FromHours(-5.5));

        Assert.Equal("2026-01-02 23:04:05.0000 -05:30", DecisionLog.Stamp(at));
    }

    [Fact]
    public void R110_Line_breaks_in_the_text_become_separators_so_an_event_stays_on_one_line()
    {
        Assert.Equal("first | second | third |  | fifth", DecisionLog.Fold("first\nsecond\r\nthird\n\nfifth"));
    }

    /// <summary>
    /// A carriage return with no line feed after it is a line break to an editor and to
    /// <c>File.ReadAllLines</c>, so it is folded like the other two (CR-09).
    /// </summary>
    [Fact]
    public void R110_A_carriage_return_on_its_own_becomes_a_separator_too()
    {
        Assert.Equal("first | second | third | ", DecisionLog.Fold("first\rsecond\r\nthird\r"));
    }

    [Fact]
    public void R110_A_text_without_line_breaks_is_left_as_it_is()
    {
        Assert.Equal("Periodic reminder shown: Ground yourself", DecisionLog.Fold("Periodic reminder shown: Ground yourself"));
    }

    [Fact]
    public void R110_A_null_text_is_refused()
    {
        Assert.Throws<ArgumentNullException>(() => DecisionLog.Fold(null!));
    }

    // ----- R-111: the start line -----

    [Fact]
    public void R111_The_start_line_names_the_build_the_runtime_the_arguments_the_registration_and_the_log_folder()
    {
        var line = DecisionLog.Started(Banner, ".NET 8.0.33", new[] { "--restarted" }, 0, LogFolder, fellBack: false);

        Assert.Equal(
            "Started Mindfulness Reminder 1.4.0 on .NET 8.0.33, arguments: --restarted; restart registration: ok; "
            + @"log folder: C:\Apps\MindfulnessReminder\Logs",
            line);
    }

    [Fact]
    public void R111_No_arguments_read_as_none_and_a_failed_hresult_is_shown_in_hex()
    {
        var line = DecisionLog.Started(Banner, ".NET 8.0.33", Array.Empty<string>(), unchecked((int)0x80070005), LogFolder, fellBack: false);

        Assert.Equal(
            "Started Mindfulness Reminder 1.4.0 on .NET 8.0.33, arguments: (none); restart registration: refused (0x80070005); "
            + @"log folder: C:\Apps\MindfulnessReminder\Logs",
            line);
    }

    [Fact]
    public void R111_Several_arguments_are_joined_by_one_space()
    {
        var line = DecisionLog.Started(Banner, ".NET 8.0.33", new[] { "--restarted", "extra" }, 0, LogFolder, fellBack: false);

        Assert.Contains("arguments: --restarted extra;", line);
    }

    [Fact]
    public void R111_A_log_folder_that_is_the_fallback_says_so()
    {
        const string fallback = @"C:\Users\Someone\AppData\Local\MindfulnessReminder\Logs";

        var line = DecisionLog.Started(Banner, ".NET 8.0.33", Array.Empty<string>(), 0, fallback, fellBack: true);

        Assert.EndsWith(
            "; restart registration: ok; log folder: " + fallback
            + " (fallback: the log beside the executable cannot be written)",
            line);
    }

    [Fact]
    public void R111_A_null_folder_is_refused()
    {
        Assert.Throws<ArgumentNullException>(() => DecisionLog.Started(Banner, ".NET 8.0.33", Array.Empty<string>(), 0, null!, fellBack: false));
    }

    // ----- R-115: the exit line -----

    [Fact]
    public void R115_The_exit_line_gives_the_time_since_the_start_in_whole_minutes_rounded_down()
    {
        Assert.Equal("Exited after 312 min", DecisionLog.Exited(TimeSpan.FromMinutes(312.99)));
        Assert.Equal("Exited after 0 min", DecisionLog.Exited(TimeSpan.FromSeconds(59)));
        Assert.Equal("Exited after 1 min", DecisionLog.Exited(TimeSpan.FromSeconds(60)));
        Assert.Equal("Exited after 2880 min", DecisionLog.Exited(TimeSpan.FromDays(2)));
    }

    // ----- R-113: the settings lines -----

    [Fact]
    public void R113_The_summary_reads_every_setting_in_one_line()
    {
        Assert.Equal(DefaultSummary, DecisionLog.Summary(ReminderSettings.Default));

        var changed = new ReminderSettings(false, 45)
        {
            RemindersEnabled = false,
            UnlockEnabled = false,
            UnlockMessage = "Breathe",
            PeriodicMessage = "Stretch",
            IdleEnabled = false,
            IdleMinutes = 10,
            IdleMessage = "Welcome back",
            PauseWhileMicrophoneInUse = false,
            PauseWhileFullScreen = true,
            RetrySeconds = 60,
        };

        Assert.Equal(
            "reminders off, periodic off every 45 min, unlock off, idle off after 10 min, pause for mic off, "
            + "pause for full screen on, retry 60 s, "
            + "messages \"Breathe\" / \"Welcome back\" / \"Stretch\"",
            DecisionLog.Summary(changed));
    }

    [Fact]
    public void R113_Loading_an_empty_registry_names_every_value_that_fell_back()
    {
        new RegistrySettingsStore(_registry, _log).Load();

        Assert.Equal(
            [
                "Settings loaded: " + DefaultSummary + "; defaults used for RemindersEnabled, PeriodicRemindersEnabled, "
                + "PeriodicIntervalMinutes, UnlockReminderEnabled, UnlockMessage, PeriodicMessage, "
                + "IdleReminderEnabled, IdleMinutes, IdleMessage, "
                + "PauseWhileMicrophoneInUse, PauseWhileFullScreen, PauseRetrySeconds",
            ],
            _log.Lines);
    }

    [Fact]
    public void R113_Loading_a_full_registry_names_nothing_and_a_clamped_number_is_reported()
    {
        var store = new RegistrySettingsStore(_registry, _log);
        store.Save(ReminderSettings.Default);
        _log.Clear();
        _registry.SetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.IntervalValueName, "0");

        store.Load();

        Assert.Equal(
            ["Settings loaded: " + DefaultSummary.Replace("every 30 min", "every 1 min") + "; clamped PeriodicIntervalMinutes 0 -> 1"],
            _log.Lines);
    }

    /// <summary>
    /// The suffixes together (CR-18): the value that fell back comes first although it is read
    /// after the interval, and each number out of range gets a suffix of its own, in the order
    /// the two are read.
    /// </summary>
    [Fact]
    public void R113_A_missing_value_and_two_clamped_numbers_share_one_line()
    {
        var store = new RegistrySettingsStore(_registry, _log);
        store.Save(ReminderSettings.Default);
        _log.Clear();
        _registry.DeleteValue(RegistrySettingsStore.KeyPath, RegistrySettingsStore.PauseFullScreenValueName);
        _registry.SetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.IntervalValueName, "0");
        _registry.SetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.RetryValueName, "9999");

        store.Load();

        // One string against one string: a failure then points at the suffix that differs,
        // where a comparison of lists would show only the start of the line.
        Assert.Equal(
            "Settings loaded: "
            + DefaultSummary.Replace("every 30 min", "every 1 min").Replace("retry 20 s", "retry 300 s")
            + "; defaults used for PauseWhileFullScreen"
            + "; clamped PeriodicIntervalMinutes 0 -> 1; clamped PauseRetrySeconds 9999 -> 300",
            Assert.Single(_log.Lines));
    }

    /// <summary>
    /// A number that does not fit a 32-bit integer does not parse, so it is a default used and
    /// not a number clamped: 99999 reads as the upper bound, this one as 30 (Q4 of the review
    /// of 2026-11-13).
    /// </summary>
    [Fact]
    public void R051_A_number_too_large_for_an_integer_reads_as_the_default()
    {
        var store = new RegistrySettingsStore(_registry, _log);
        store.Save(ReminderSettings.Default);
        _log.Clear();
        _registry.SetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.IntervalValueName, "99999999999");

        var loaded = store.Load();

        Assert.Equal(ReminderSettings.DefaultIntervalMinutes, loaded.IntervalMinutes);
        Assert.Equal(
            "Settings loaded: " + DefaultSummary + "; defaults used for PeriodicIntervalMinutes",
            Assert.Single(_log.Lines));
    }

    /// <summary>
    /// A stored message with nothing to say fell back to its default as much as a missing one
    /// did, and is named with it, in the order the values are read (Q5 of the review of
    /// 2026-11-13). Half a character alone is nothing to say either (R-041).
    /// </summary>
    [Fact]
    public void R113_A_blank_stored_message_is_named_among_the_defaults()
    {
        var store = new RegistrySettingsStore(_registry, _log);
        store.Save(ReminderSettings.Default);
        _log.Clear();
        _registry.SetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.UnlockMessageValueName, " \t ");
        _registry.SetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.PeriodicMessageValueName, "\uD83D");
        _registry.DeleteValue(RegistrySettingsStore.KeyPath, RegistrySettingsStore.PauseFullScreenValueName);

        store.Load();

        Assert.Equal(
            "Settings loaded: " + DefaultSummary
            + "; defaults used for UnlockMessage, PeriodicMessage, PauseWhileFullScreen",
            Assert.Single(_log.Lines));
    }

    /// <summary>
    /// A cut is reported like a clamp, after the clamps: the length read, counted after the
    /// trimming, and the length kept, which is below the limit when the cut fell inside a
    /// character of two units.
    /// </summary>
    [Fact]
    public void R113_An_over_long_stored_message_is_reported_as_cut()
    {
        var store = new RegistrySettingsStore(_registry, _log);
        store.Save(ReminderSettings.Default);
        _log.Clear();
        _registry.SetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.IntervalValueName, "0");
        _registry.SetString(
            RegistrySettingsStore.KeyPath,
            RegistrySettingsStore.UnlockMessageValueName,
            "  " + new string('x', 70) + " ");
        _registry.SetString(
            RegistrySettingsStore.KeyPath,
            RegistrySettingsStore.PeriodicMessageValueName,
            new string('y', 49) + "\U0001F600" + new string('z', 9));

        store.Load();

        Assert.Equal(
            "Settings loaded: reminders on, periodic on every 1 min, unlock on, idle on after 20 min, pause for mic on, "
            + "pause for full screen on, retry 20 s, messages \"" + new string('x', 50)
            + "\" / \"Ground yourself\" / \"" + new string('y', 49) + "\""
            + "; clamped PeriodicIntervalMinutes 0 -> 1"
            + "; cut UnlockMessage 70 -> 50; cut PeriodicMessage 60 -> 49",
            Assert.Single(_log.Lines));
    }

    /// <summary>
    /// An over-long message of which the cut leaves nothing (white space and half a character
    /// up to the limit, the text after it) fell back to the default: it is named there, once,
    /// and not as a cut whose kept length would be the default text's (found by the branch
    /// review of 2026-11-26).
    /// </summary>
    [Fact]
    public void R113_An_over_long_message_of_which_nothing_is_kept_is_named_among_the_defaults_only()
    {
        var store = new RegistrySettingsStore(_registry, _log);
        store.Save(ReminderSettings.Default);
        _log.Clear();
        _registry.SetString(
            RegistrySettingsStore.KeyPath,
            RegistrySettingsStore.UnlockMessageValueName,
            "\uD83D" + new string(' ', 50) + "x");

        store.Load();

        Assert.Equal(
            "Settings loaded: " + DefaultSummary + "; defaults used for UnlockMessage",
            Assert.Single(_log.Lines));
    }

    /// <summary>
    /// Trimming and folding a tab are not worth a word in the log, and a message stored as the
    /// default text, however spaced, did not fall back to it.
    /// </summary>
    [Fact]
    public void R113_A_message_that_is_only_trimmed_adds_nothing()
    {
        var store = new RegistrySettingsStore(_registry, _log);
        store.Save(ReminderSettings.Default);
        _log.Clear();
        _registry.SetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.UnlockMessageValueName, "  Breathe  ");
        _registry.SetString(RegistrySettingsStore.KeyPath, RegistrySettingsStore.PeriodicMessageValueName, " Ground\tyourself\r\n");

        store.Load();

        Assert.Equal(
            "Settings loaded: " + DefaultSummary.Replace("messages \"Ground yourself\" /", "messages \"Breathe\" /"),
            Assert.Single(_log.Lines));
    }

    [Fact]
    public void R113_Loading_a_complete_registry_writes_the_summary_alone()
    {
        var store = new RegistrySettingsStore(_registry, _log);
        store.Save(ReminderSettings.Default);
        _log.Clear();

        store.Load();

        Assert.Equal(["Settings loaded: " + DefaultSummary], _log.Lines);
    }

    [Fact]
    public void R113_A_registry_that_refuses_to_be_read_says_so()
    {
        _registry.ReadRefusal = new UnauthorizedAccessException();

        new RegistrySettingsStore(_registry, _log).Load();

        Assert.Equal(
            ["Settings loaded: " + DefaultSummary + "; the registry refused to be read, every default used"],
            _log.Lines);
    }

    [Fact]
    public void R113_Saving_writes_the_summary()
    {
        new RegistrySettingsStore(_registry, _log).Save(ReminderSettings.Default);

        Assert.Equal(["Settings saved: " + DefaultSummary], _log.Lines);
    }

    // ----- R-113: the auto-start lines -----

    [Fact]
    public void R113_The_first_run_logs_the_registration_with_the_quoted_path()
    {
        var autoStart = new RegistryAutoStartManager(_registry, ValueName, ExePath);

        new StartupRegistrar(_registry, autoStart, _log).EnsureRegisteredOnFirstRun();

        Assert.Equal(["Auto-start registered: \"" + ExePath + "\""], _log.Lines);
    }

    [Fact]
    public void R113_A_later_run_that_repairs_the_path_logs_the_repair()
    {
        _registry.SetString(StartupRegistrar.SettingsKeyPath, StartupRegistrar.RegisteredMarkerValueName, "1");
        _registry.SetString(RegistryAutoStartManager.RunKeyPath, ValueName, "\"D:\\Old\\App.exe\"");
        var autoStart = new RegistryAutoStartManager(_registry, ValueName, ExePath);

        new StartupRegistrar(_registry, autoStart, _log).EnsureRegisteredOnFirstRun();

        Assert.Equal(["Auto-start entry repaired to \"" + ExePath + "\""], _log.Lines);
    }

    [Fact]
    public void R113_A_later_run_with_nothing_to_do_logs_nothing()
    {
        _registry.SetString(StartupRegistrar.SettingsKeyPath, StartupRegistrar.RegisteredMarkerValueName, "1");
        var autoStart = new RegistryAutoStartManager(_registry, ValueName, ExePath);
        _registry.SetString(RegistryAutoStartManager.RunKeyPath, ValueName, autoStart.Command);

        new StartupRegistrar(_registry, autoStart, _log).EnsureRegisteredOnFirstRun();

        Assert.Empty(_log.Lines);
    }

    [Fact]
    public void R113_A_refused_registration_logs_the_refusal_by_its_type()
    {
        _registry.WriteRefusal = new UnauthorizedAccessException();
        var autoStart = new RegistryAutoStartManager(_registry, ValueName, ExePath);

        new StartupRegistrar(_registry, autoStart, _log).EnsureRegisteredOnFirstRun();

        Assert.Equal(["Auto-start: the registry refused (UnauthorizedAccessException), no registration made"], _log.Lines);
    }

    /// <summary>
    /// A first run that finds an entry repairs its path, and only then is refused the marker.
    /// The repair stays (R-003), so its line stays too, ahead of the refusal's (CR-17).
    /// </summary>
    [Fact]
    public void R113_A_path_repaired_before_a_refusal_keeps_its_line_ahead_of_the_refusal()
    {
        _registry.SetString(RegistryAutoStartManager.RunKeyPath, ValueName, "\"D:\\Old\\App.exe\"");
        _registry.WriteRefusal = new UnauthorizedAccessException();
        _registry.RefusedKeyPath = StartupRegistrar.SettingsKeyPath;
        var autoStart = new RegistryAutoStartManager(_registry, ValueName, ExePath);

        new StartupRegistrar(_registry, autoStart, _log).EnsureRegisteredOnFirstRun();

        Assert.Equal(
            [
                "Auto-start entry repaired to \"" + ExePath + "\"",
                "Auto-start: the registry refused (UnauthorizedAccessException), no registration made",
            ],
            _log.Lines);
    }

    // ----- R-114: the crash line -----

    [Fact]
    public void R114_The_crash_line_carries_the_dialog_text_on_one_line()
    {
        const string name = "UIAutomationTypes, Version=8.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35";
        var exception = new FileNotFoundException(
            "Could not load file or assembly '" + name + "'. The system cannot find the file specified.",
            name);
        var line = DecisionLog.Fold(DecisionLog.Crashed(CrashReport.Format(exception, Banner)));

        Assert.Equal(
            "Crashed: System.IO.FileNotFoundException: Could not load file or assembly '"
            + name + "'. The system cannot find the file specified. | File: " + name
            + " |  | " + Banner,
            line);
    }
}
