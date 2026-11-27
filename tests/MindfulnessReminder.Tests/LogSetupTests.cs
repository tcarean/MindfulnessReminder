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
using System.Text;
using System.Text.RegularExpressions;
using MindfulnessReminder.Core;

namespace MindfulnessReminder.Tests;

/// <summary>
/// The file half of R-110 and R-114, through the real NLog configuration, on folders of their
/// own under the temp directory: where the log goes and when it falls back, the line, the
/// rolling, the encoding, and the failures it swallows. Each test closes its log before it
/// reads the files, as a process does when it ends.
/// </summary>
public sealed class LogSetupTests : IDisposable
{
    /// <summary>The length of a stamp, <c>2026-10-26 08:17:09.1234 +02:00</c>.</summary>
    private const int StampLength = 31;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "MindfulnessReminder.Tests", Guid.NewGuid().ToString("N"));

    /// <summary>The folder of the executable, as App gives it.</summary>
    private string Beside => Path.Combine(_root, "app");

    /// <summary>The folder Windows names as the local application data, as App gives it.</summary>
    private string FallbackRoot => Path.Combine(_root, "localappdata");

    private string BesideLogs => Path.Combine(Beside, "Logs");

    private string FallbackLogs => Path.Combine(FallbackRoot, "MindfulnessReminder", "Logs");

    public void Dispose()
    {
        if (!Directory.Exists(_root))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_root, recursive: true);
    }

    private static string LinePattern(string level, string logger, string text)
        => @"^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d\.\d{4} [+-]\d\d:\d\d " + Regex.Escape(level)
           + @" \[" + Environment.ProcessId.ToString(CultureInfo.InvariantCulture) + @":\d+\] "
           + Regex.Escape(logger) + " " + Regex.Escape(text) + "$";

    private void WriteOne(string logger, string text)
    {
        Directory.CreateDirectory(Beside);
        using var file = LogSetup.Open(Beside, FallbackRoot);
        file.For(logger).Write(text);
    }

    private string[] BesideLines() => File.ReadAllLines(Path.Combine(BesideLogs, LogSetup.FileName));

    [Fact]
    public void R110_The_log_goes_into_Logs_beside_the_executable_one_line_per_event_in_the_layout()
    {
        Directory.CreateDirectory(Beside);

        using (var file = LogSetup.Open(Beside, FallbackRoot))
        {
            Assert.Equal(BesideLogs, file.Folder);
            Assert.False(file.FellBack);
            file.For(LogSetup.CoordinatorLogger).Write("Workstation locked");
        }

        var lines = BesideLines();
        Assert.Single(lines);
        Assert.Matches(LinePattern("INFO ", "Coordinator", "Workstation locked"), lines[0]);
        Assert.False(Directory.Exists(FallbackRoot));
    }

    [Fact]
    public void R110_The_names_of_the_folder_the_file_and_the_four_loggers()
    {
        Assert.Equal("Logs", LogSetup.FolderName);
        Assert.Equal("MindfulnessReminder.log", LogSetup.FileName);
        Assert.Equal("Process", LogSetup.ProcessLogger);
        Assert.Equal("Coordinator", LogSetup.CoordinatorLogger);
        Assert.Equal("Settings", LogSetup.SettingsLogger);
        Assert.Equal("AutoStart", LogSetup.AutoStartLogger);
    }

    [Fact]
    public void R110_Each_logger_names_its_own_lines()
    {
        Directory.CreateDirectory(Beside);

        using (var file = LogSetup.Open(Beside, FallbackRoot))
        {
            file.For(LogSetup.ProcessLogger).Write("one");
            file.For(LogSetup.CoordinatorLogger).Write("two");
            file.For(LogSetup.SettingsLogger).Write("three");
            file.For(LogSetup.AutoStartLogger).Write("four");
        }

        var lines = BesideLines();
        Assert.Equal(4, lines.Length);
        Assert.Matches(LinePattern("INFO ", "Process", "one"), lines[0]);
        Assert.Matches(LinePattern("INFO ", "Coordinator", "two"), lines[1]);
        Assert.Matches(LinePattern("INFO ", "Settings", "three"), lines[2]);
        Assert.Matches(LinePattern("INFO ", "AutoStart", "four"), lines[3]);
    }

    /// <summary>
    /// The stamp is the time of the write with the offset in force then: the line's first 31
    /// characters read back as a time between the moments before and after the write, to the
    /// tenth of a millisecond the stamp keeps.
    /// </summary>
    [Fact]
    public void R110_The_stamp_is_the_local_time_of_the_write_with_its_offset()
    {
        var before = DateTimeOffset.Now;
        WriteOne(LogSetup.ProcessLogger, "stamped");
        var after = DateTimeOffset.Now;

        var stamp = DateTimeOffset.ParseExact(
            BesideLines()[0][..StampLength],
            "yyyy-MM-dd HH:mm:ss.ffff zzz",
            CultureInfo.InvariantCulture);

        Assert.InRange(stamp, before.AddMilliseconds(-1), after.AddMilliseconds(1));
        Assert.Equal(TimeZoneInfo.Local.GetUtcOffset(stamp.UtcDateTime), stamp.Offset);
    }

    /// <summary>
    /// A text is logged as it is, never read as a message template: a stored message can hold
    /// braces, and NLog would otherwise drop them or put a parameter in their place.
    /// </summary>
    [Fact]
    public void R110_A_text_with_braces_is_written_as_given()
    {
        const string text = "Settings saved: messages \"{0}\" / \"{name}\" / \"{{x}} {@y}\"";

        WriteOne(LogSetup.SettingsLogger, text);

        Assert.Matches(LinePattern("INFO ", "Settings", text), BesideLines()[0]);
    }

    [Fact]
    public void R110_Line_breaks_in_the_text_become_separators_so_an_event_stays_on_one_line()
    {
        WriteOne(LogSetup.ProcessLogger, "first\nsecond\r\nthird\rfourth");

        var lines = BesideLines();
        Assert.Single(lines);
        Assert.EndsWith(" Process first | second | third | fourth", lines[0]);
    }

    /// <summary>
    /// Half a surrogate pair has no UTF-8 form. An exception's message can carry one, and the
    /// line that reports it is the one most worth having, so it is written with the
    /// replacement character in that place instead of being lost (ADR 0088).
    /// </summary>
    [Fact]
    public void R110_A_text_that_cannot_be_encoded_is_written_with_a_replacement_character()
    {
        WriteOne(LogSetup.ProcessLogger, "a\uD83Db");

        var lines = BesideLines();
        Assert.Single(lines);
        Assert.EndsWith(" Process a\uFFFDb", lines[0]);
    }

    [Fact]
    public void R110_The_file_has_no_byte_order_mark_and_lines_end_in_the_platform_newline()
    {
        Directory.CreateDirectory(Beside);
        using (var file = LogSetup.Open(Beside, FallbackRoot))
        {
            var log = file.For(LogSetup.ProcessLogger);
            log.Write("first");
            log.Write("second");
        }

        var bytes = File.ReadAllBytes(Path.Combine(BesideLogs, LogSetup.FileName));
        var text = Encoding.UTF8.GetString(bytes);

        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "a byte order mark was written");
        Assert.Equal(2, text.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.EndsWith(" first" + Environment.NewLine, text.Split(Environment.NewLine)[0] + Environment.NewLine);
        Assert.EndsWith(" second" + Environment.NewLine, text);
    }

    [Fact]
    public void R110_A_later_start_goes_on_in_the_same_file()
    {
        WriteOne(LogSetup.ProcessLogger, "first copy");
        WriteOne(LogSetup.ProcessLogger, "second copy");

        var lines = BesideLines();
        Assert.Equal(2, lines.Length);
        Assert.EndsWith(" first copy", lines[0]);
        Assert.EndsWith(" second copy", lines[1]);
    }

    [Fact]
    public void R110_The_size_limit_is_1_MiB_and_five_files_are_kept()
    {
        Assert.Equal(1_048_576, LogSetup.FileSizeLimit);
        Assert.Equal(5, LogSetup.FilesKept);
    }

    /// <summary>
    /// The rolling with a limit of 4 KB, which runs in a moment: thirteen files' worth of lines,
    /// five files left, each one line past the limit at most, and every line of those five in
    /// order, the newest file holding the last. <see cref="LogSetup.FilesKept"/> is the real
    /// count, the one NLog's <c>MaxArchiveFiles</c> takes.
    /// </summary>
    [Fact]
    public void R110_Past_the_size_limit_the_log_rolls_forward_and_keeps_five_files()
    {
        const long limit = 4096;
        Directory.CreateDirectory(Beside);

        using (var file = LogSetup.Open(Beside, FallbackRoot, limit))
        {
            var log = file.For(LogSetup.ProcessLogger);
            for (var i = 0; i < 200; i++)
            {
                log.Write(new string('x', 200) + " " + i.ToString(CultureInfo.InvariantCulture));
            }
        }

        var files = KeptFiles();
        Assert.Equal(LogSetup.FilesKept, files.Count);

        var longestLine = files.SelectMany(File.ReadAllLines).Max(l => Encoding.UTF8.GetByteCount(l + Environment.NewLine));
        Assert.All(files, f => Assert.InRange(new FileInfo(f).Length, 1, limit + longestLine));

        var numbers = files.SelectMany(File.ReadAllLines).Select(l => int.Parse(l[(l.LastIndexOf(' ') + 1)..], CultureInfo.InvariantCulture)).ToList();
        Assert.Equal(Enumerable.Range(numbers[0], numbers.Count), numbers);
        Assert.Equal(199, numbers[^1]);
        Assert.Equal(files, LogSetup.LogFiles(BesideLogs));
    }

    /// <summary>
    /// A start goes on in the file the last one left, and starts no file of its own: a log that
    /// opened a new file at every start would keep the history of five starts only.
    /// </summary>
    [Fact]
    public void R110_A_later_start_goes_on_in_the_newest_rolled_file()
    {
        const long limit = 4096;
        Directory.CreateDirectory(Beside);
        using (var file = LogSetup.Open(Beside, FallbackRoot, limit))
        {
            var log = file.For(LogSetup.ProcessLogger);
            for (var i = 0; i < 40; i++)
            {
                log.Write(new string('x', 200));
            }
        }

        var newest = LogSetup.LogFiles(BesideLogs)[^1];
        Assert.NotEqual(Path.Combine(BesideLogs, LogSetup.FileName), newest);
        var filesBefore = KeptFiles();
        var lengthBefore = new FileInfo(newest).Length;

        using (var file = LogSetup.Open(Beside, FallbackRoot, limit))
        {
            file.For(LogSetup.ProcessLogger).Write("after the restart");
        }

        Assert.Equal(filesBefore, KeptFiles());
        Assert.True(new FileInfo(newest).Length > lengthBefore, "the newest file did not grow");
        Assert.EndsWith(" after the restart", File.ReadAllLines(newest)[^1]);
    }

    /// <summary>
    /// <see cref="LogSetup.LogFiles"/>, the files the probe opens: the plain one first, then the
    /// rolled ones by their number, not by their name; nothing else in the folder.
    /// </summary>
    [Fact]
    public void R110_The_files_of_the_log_are_the_plain_one_then_the_rolled_ones_by_number()
    {
        Directory.CreateDirectory(BesideLogs);
        Assert.Empty(LogSetup.LogFiles(BesideLogs));

        File.WriteAllText(Path.Combine(BesideLogs, "MindfulnessReminder.log"), "x");
        Assert.Equal([Path.Combine(BesideLogs, "MindfulnessReminder.log")], LogSetup.LogFiles(BesideLogs));

        File.WriteAllText(Path.Combine(BesideLogs, "MindfulnessReminder_10.log"), "x");
        File.WriteAllText(Path.Combine(BesideLogs, "MindfulnessReminder_02.log"), "x");
        File.WriteAllText(Path.Combine(BesideLogs, "MindfulnessReminder_9.log"), "x");
        File.WriteAllText(Path.Combine(BesideLogs, "MindfulnessReminder_x.log"), "x");
        // A longer extension is not listed: no 8.3 short name can start with the pattern's prefix.
        File.WriteAllText(Path.Combine(BesideLogs, "MindfulnessReminder_03.logx"), "x");
        File.WriteAllText(Path.Combine(BesideLogs, "Other_99.log"), "x");

        Assert.Equal(
            [
                Path.Combine(BesideLogs, "MindfulnessReminder.log"),
                Path.Combine(BesideLogs, "MindfulnessReminder_02.log"),
                Path.Combine(BesideLogs, "MindfulnessReminder_9.log"),
                Path.Combine(BesideLogs, "MindfulnessReminder_10.log"),
            ],
            LogSetup.LogFiles(BesideLogs));
    }

    /// <summary>A folder beside the executable that cannot be created: the executable's folder is a file.</summary>
    [Fact]
    public void R110_When_Logs_cannot_be_created_beside_the_executable_the_log_falls_back_to_local_app_data()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Beside, "not a folder");

        using (var file = LogSetup.Open(Beside, FallbackRoot))
        {
            Assert.True(file.FellBack);
            Assert.Equal(FallbackLogs, file.Folder);
            file.For(LogSetup.ProcessLogger).Write("fell back");
        }

        var lines = File.ReadAllLines(Path.Combine(FallbackLogs, LogSetup.FileName));
        Assert.Single(lines);
        Assert.EndsWith(" Process fell back", lines[0]);
        Assert.Equal("not a folder", File.ReadAllText(Beside));
    }

    /// <summary>
    /// The folder passes its probe and the newest rolled file does not open for appending. The
    /// plain file is writable and short of the limit, so NLog would go on in it; the probe does not
    /// repeat NLog's choice and asks every file of the log to open, so a file NLog may go on in
    /// never drops the lines of a session in silence.
    /// </summary>
    [Fact]
    public void R110_A_read_only_newest_rolled_file_sends_the_log_to_the_fallback()
    {
        Directory.CreateDirectory(BesideLogs);
        File.WriteAllText(Path.Combine(BesideLogs, "MindfulnessReminder.log"), "plain");
        var newest = Path.Combine(BesideLogs, "MindfulnessReminder_03.log");
        File.WriteAllText(newest, "read-only");
        File.SetAttributes(newest, FileAttributes.ReadOnly);

        using (var file = LogSetup.Open(Beside, FallbackRoot))
        {
            Assert.True(file.FellBack);
            Assert.Equal(FallbackLogs, file.Folder);
            file.For(LogSetup.ProcessLogger).Write("fell back");
        }

        Assert.Equal("read-only", File.ReadAllText(newest));
        Assert.EndsWith(" Process fell back", File.ReadAllLines(Path.Combine(FallbackLogs, LogSetup.FileName))[0]);
    }

    /// <summary>
    /// The plain file is read-only and below the limit, a newer rolled file is writable: NLog
    /// goes on in the plain file, which refuses, and every line of the session would be lost
    /// without a word if the probe looked at the rolled file alone (the review of the branch,
    /// 2026-11-27).
    /// </summary>
    [Fact]
    public void R110_A_read_only_plain_file_beside_newer_rolled_files_sends_the_log_to_the_fallback()
    {
        Directory.CreateDirectory(BesideLogs);
        var plain = Path.Combine(BesideLogs, "MindfulnessReminder.log");
        File.WriteAllText(plain, "read-only plain");
        File.SetAttributes(plain, FileAttributes.ReadOnly);
        File.WriteAllText(Path.Combine(BesideLogs, "MindfulnessReminder_03.log"), "writable");

        using (var file = LogSetup.Open(Beside, FallbackRoot))
        {
            Assert.True(file.FellBack);
            Assert.Equal(FallbackLogs, file.Folder);
            file.For(LogSetup.ProcessLogger).Write("fell back");
        }

        Assert.Equal("read-only plain", File.ReadAllText(plain));
        Assert.Equal("writable", File.ReadAllText(Path.Combine(BesideLogs, "MindfulnessReminder_03.log")));
        Assert.EndsWith(" Process fell back", File.ReadAllLines(Path.Combine(FallbackLogs, LogSetup.FileName))[0]);
    }

    /// <summary>
    /// A plain file one byte short of the limit, the first rolled file full and read-only, the
    /// second full, the third writable: NLog opens the plain file, rolls it before the first
    /// line, and opens the rolled files in turn until one is not full, so the read-only one would
    /// take every line of the session. The probe opens every file of the log rather than repeat
    /// NLog's rule (the third review of the branch, 2026-11-27, measured the lines lost).
    /// </summary>
    [Fact]
    public void R110_A_read_only_rolled_file_between_the_plain_and_the_newest_one_sends_the_log_to_the_fallback()
    {
        const long limit = 4096;
        Directory.CreateDirectory(BesideLogs);
        File.WriteAllBytes(Path.Combine(BesideLogs, "MindfulnessReminder.log"), new byte[limit - 1]);
        var first = Path.Combine(BesideLogs, "MindfulnessReminder_01.log");
        File.WriteAllBytes(first, new byte[limit]);
        File.SetAttributes(first, FileAttributes.ReadOnly);
        File.WriteAllBytes(Path.Combine(BesideLogs, "MindfulnessReminder_02.log"), new byte[limit]);
        File.WriteAllText(Path.Combine(BesideLogs, "MindfulnessReminder_03.log"), "writable");

        using (var file = LogSetup.Open(Beside, FallbackRoot, limit))
        {
            Assert.True(file.FellBack);
            file.For(LogSetup.ProcessLogger).Write("fell back");
        }

        Assert.EndsWith(" Process fell back", File.ReadAllLines(Path.Combine(FallbackLogs, LogSetup.FileName))[0]);
    }

    /// <summary>
    /// Another program writes the plain file and shares it for writing: NLog opens it sharing
    /// reads and deletes only, so it would be refused and drop every line. The probe asks with NLog's own
    /// share mode and is refused the same way (the fourth review of the branch, 2026-11-27).
    /// </summary>
    [Fact]
    public void R110_A_file_another_program_writes_sends_the_log_to_the_fallback()
    {
        Directory.CreateDirectory(BesideLogs);
        var plain = Path.Combine(BesideLogs, "MindfulnessReminder.log");
        File.WriteAllText(plain, "held");

        using (new FileStream(plain, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
        {
            using var file = LogSetup.Open(Beside, FallbackRoot);
            Assert.True(file.FellBack);
            file.For(LogSetup.ProcessLogger).Write("fell back");
        }

        Assert.Equal("held", File.ReadAllText(plain));
        Assert.EndsWith(" Process fell back", File.ReadAllLines(Path.Combine(FallbackLogs, LogSetup.FileName))[0]);
    }

    /// <summary>
    /// The owner reads the log while a copy starts, with a tool that keeps it open and shares
    /// writes (`tail -f`): NLog writes beside it, so the probe must pass too. A probe that stopped
    /// sharing reads would send every such start to the fallback, and fails this test; one that
    /// stopped sharing deletes would not fail it, since the reader holds no delete access (the
    /// fifth and sixth reviews of the branch, 2026-11-27).
    /// </summary>
    [Fact]
    public void R110_A_reader_that_shares_writes_leaves_the_log_beside_the_executable()
    {
        Directory.CreateDirectory(BesideLogs);
        var plain = Path.Combine(BesideLogs, "MindfulnessReminder.log");
        File.WriteAllText(plain, "earlier" + Environment.NewLine);

        using (new FileStream(plain, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            using var file = LogSetup.Open(Beside, FallbackRoot);
            Assert.False(file.FellBack);
            Assert.Equal(BesideLogs, file.Folder);
            file.For(LogSetup.ProcessLogger).Write("written while read");
        }

        Assert.EndsWith(" Process written while read", File.ReadAllLines(plain)[^1]);
        Assert.False(Directory.Exists(FallbackRoot));
    }

    /// <summary>
    /// A copy in a second Windows session, started from the same folder while the first copy
    /// holds the file open, is refused by the probe and writes into its own folder: one file never
    /// has two writers, which is why the plain file target is enough (ADR 0097; the review of the
    /// fixes, 2026-11-27).
    /// </summary>
    [Fact]
    public void R110_A_second_copy_while_the_first_holds_the_file_falls_back_and_the_first_keeps_every_line()
    {
        Directory.CreateDirectory(Beside);
        var otherSession = Path.Combine(_root, "other-session-localappdata");

        using (var first = LogSetup.Open(Beside, FallbackRoot))
        {
            var firstLog = first.For(LogSetup.ProcessLogger);
            firstLog.Write("first copy, line 1");

            using (var second = LogSetup.Open(Beside, otherSession))
            {
                Assert.True(second.FellBack);
                Assert.Equal(Path.Combine(otherSession, "MindfulnessReminder", "Logs"), second.Folder);
                second.For(LogSetup.ProcessLogger).Write("second copy");
            }

            firstLog.Write("first copy, line 2");
        }

        var lines = BesideLines();
        Assert.Equal(2, lines.Length);
        Assert.EndsWith(" first copy, line 1", lines[0]);
        Assert.EndsWith(" first copy, line 2", lines[1]);
        Assert.EndsWith(" second copy", File.ReadAllLines(Path.Combine(otherSession, "MindfulnessReminder", "Logs", LogSetup.FileName)).Single());
    }

    [Fact]
    public void R110_The_probe_leaves_no_file_behind()
    {
        Directory.CreateDirectory(Beside);

        using (LogSetup.Open(Beside, FallbackRoot))
        {
        }

        Assert.Empty(Directory.EnumerateFiles(BesideLogs));
    }

    [Fact]
    public void R110_When_neither_folder_can_be_written_the_lines_are_lost_and_nothing_throws()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Beside, "not a folder");
        File.WriteAllText(FallbackRoot, "not a folder either");

        using (var file = LogSetup.Open(Beside, FallbackRoot))
        {
            Assert.True(file.FellBack);
            file.For(LogSetup.ProcessLogger).Write("lost");
            file.For(LogSetup.ProcessLogger).Fatal("lost too", new InvalidOperationException("boom"));
        }

        Assert.Equal("not a folder", File.ReadAllText(Beside));
        Assert.Equal("not a folder either", File.ReadAllText(FallbackRoot));
    }

    [Fact]
    public void R110_When_local_app_data_cannot_be_named_and_the_folder_beside_cannot_be_written_nothing_is_written()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Beside, "not a folder");
        var working = Directory.GetCurrentDirectory();

        using (var file = LogSetup.Open(Beside, string.Empty))
        {
            Assert.True(file.FellBack);
            Assert.Equal(string.Empty, file.Folder);
            file.For(LogSetup.ProcessLogger).Write("nowhere");
        }

        Assert.False(Directory.Exists(Path.Combine(working, "Logs")));
        Assert.False(Directory.Exists(Path.Combine(working, "MindfulnessReminder")));
        Assert.False(Directory.Exists(Path.Combine(Path.GetTempPath(), "MindfulnessReminder", "Logs")));
    }

    /// <summary>
    /// A folder that is not a full path would be read against the working folder; neither the
    /// executable's folder nor the fallback is ever taken from one.
    /// </summary>
    [Fact]
    public void R110_A_folder_that_is_not_a_full_path_is_never_written_into()
    {
        Directory.CreateDirectory(FallbackRoot);

        using (var file = LogSetup.Open("relative-app", FallbackRoot))
        {
            Assert.True(file.FellBack);
            Assert.Equal(FallbackLogs, file.Folder);
        }

        using (var file = LogSetup.Open(string.Empty, "relative-root"))
        {
            Assert.True(file.FellBack);
            Assert.Equal(string.Empty, file.Folder);
            file.For(LogSetup.ProcessLogger).Write("nowhere");
        }

        var working = Directory.GetCurrentDirectory();
        Assert.False(Directory.Exists(Path.Combine(working, "relative-app")));
        Assert.False(Directory.Exists(Path.Combine(working, "relative-root")));
        Assert.False(Directory.Exists(Path.Combine(working, "Logs")));
    }

    [Fact]
    public void R110_A_write_after_the_log_is_closed_is_dropped_and_throws_nothing()
    {
        Directory.CreateDirectory(Beside);
        var file = LogSetup.Open(Beside, FallbackRoot);
        var log = file.For(LogSetup.ProcessLogger);
        log.Write("before");
        file.Dispose();

        log.Write("after");
        file.For(LogSetup.ProcessLogger).Write("after, through a new logger");
        file.Dispose();

        var lines = BesideLines();
        Assert.Single(lines);
        Assert.EndsWith(" before", lines[0]);
    }

    [Fact]
    public void R110_A_null_folder_logger_or_text_is_refused()
    {
        Directory.CreateDirectory(Beside);
        Assert.Throws<ArgumentNullException>(() => LogSetup.Open(null!, FallbackRoot));
        Assert.Throws<ArgumentNullException>(() => LogSetup.Open(Beside, null!));

        using var file = LogSetup.Open(Beside, FallbackRoot);
        Assert.Throws<ArgumentNullException>(() => file.For(null!));
        Assert.Throws<ArgumentNullException>(() => file.For(LogSetup.ProcessLogger).Write(null!));
        Assert.Throws<ArgumentNullException>(() => file.For(LogSetup.ProcessLogger).Fatal(null!, new InvalidOperationException()));
        Assert.Throws<ArgumentNullException>(() => file.For(LogSetup.ProcessLogger).Fatal("text", null!));
    }

    /// <summary>
    /// The crash: the folded text at <c>FATAL</c>, then the exception as its own
    /// <c>ToString</c> renders it, stack and inner exception included, on the lines below.
    /// </summary>
    [Fact]
    public void R114_A_fatal_line_carries_the_exception_below_it()
    {
        var exception = Thrown();
        Directory.CreateDirectory(Beside);

        using (var file = LogSetup.Open(Beside, FallbackRoot))
        {
            file.For(LogSetup.ProcessLogger).Fatal("Crashed: boom\n\nMindfulness Reminder 1.4.0", exception);
        }

        var text = File.ReadAllText(Path.Combine(BesideLogs, LogSetup.FileName));
        var firstBreak = text.IndexOf(Environment.NewLine, StringComparison.Ordinal);

        Assert.Matches(LinePattern("FATAL", "Process", "Crashed: boom |  | Mindfulness Reminder 1.4.0"), text[..firstBreak]);
        Assert.Equal(exception.ToString() + Environment.NewLine, text[(firstBreak + Environment.NewLine.Length)..]);
        Assert.Contains("   at ", exception.ToString());
        Assert.Contains("inner cause", exception.ToString());
    }

    /// <summary>
    /// An exception that a task threw and a wait wrapped is written as its own
    /// <c>ToString</c> renders it, the wrapper's type and stack included: NLog's exception
    /// renderer would otherwise write the one inner exception alone, or a flattened copy with
    /// no stack (the review of the branch, 2026-11-27).
    /// </summary>
    /// <param name="inners">How many tasks fail inside the wait.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void R114_An_aggregate_exception_is_written_whole_with_its_own_stack(int inners)
    {
        var exception = ThrownAggregate(inners);
        Directory.CreateDirectory(Beside);

        using (var file = LogSetup.Open(Beside, FallbackRoot))
        {
            file.For(LogSetup.ProcessLogger).Fatal("Crashed: a wait failed", exception);
        }

        var text = File.ReadAllText(Path.Combine(BesideLogs, LogSetup.FileName));
        var firstBreak = text.IndexOf(Environment.NewLine, StringComparison.Ordinal);

        Assert.Equal(exception.ToString() + Environment.NewLine, text[(firstBreak + Environment.NewLine.Length)..]);
        Assert.StartsWith("System.AggregateException", text[(firstBreak + Environment.NewLine.Length)..]);
    }

    /// <summary>An <see cref="AggregateException"/> from a wait on tasks that failed.</summary>
    private static AggregateException ThrownAggregate(int inners)
    {
        var tasks = Enumerable.Range(0, inners)
            .Select(i => Task.Run(new Action(() => throw new InvalidOperationException("inside task " + i.ToString(CultureInfo.InvariantCulture)))))
            .ToArray();

        try
        {
            Task.WaitAll(tasks);
        }
        catch (AggregateException e)
        {
            return e;
        }

        throw new InvalidOperationException("the tasks did not fail");
    }

    /// <summary>The five files left in the folder, the oldest first: the plain one, then by number.</summary>
    private List<string> KeptFiles()
        => Directory.GetFiles(BesideLogs, "MindfulnessReminder*.log")
            .OrderBy(f =>
            {
                var stem = Path.GetFileNameWithoutExtension(f);
                var underscore = stem.LastIndexOf('_');
                return underscore < 0 ? 0 : int.Parse(stem[(underscore + 1)..], CultureInfo.InvariantCulture);
            })
            .ToList();

    /// <summary>An exception with a stack and an inner exception, as a crash would carry.</summary>
    private static Exception Thrown()
    {
        try
        {
            try
            {
                throw new FormatException("inner cause");
            }
            catch (FormatException inner)
            {
                throw new InvalidOperationException("boom", inner);
            }
        }
        catch (InvalidOperationException e)
        {
            return e;
        }
    }
}
