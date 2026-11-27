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
using NLog;
using NLog.Config;
using NLog.Layouts;
using NLog.Targets;

namespace MindfulnessReminder.Core;

/// <summary>
/// The one place that knows how the decision log is configured (R-110; ADR 0097): the folder
/// and its fallback, the file's name, the rolling, the line's layout and the loggers' names.
/// App calls <see cref="Open(string, string)"/> once, after the single-instance mutex, and disposes what it
/// returns last; nothing else configures NLog. <c>docs/design/logging.md</c> holds how the
/// parts fit and what was measured.
/// </summary>
public static class LogSetup
{
    /// <summary>The folder of the log, beside the executable and in the fallback.</summary>
    public const string FolderName = "Logs";

    /// <summary>The folder under <c>%LOCALAPPDATA%</c> that holds the fallback <see cref="FolderName"/>.</summary>
    public const string FallbackFolder = "MindfulnessReminder";

    /// <summary>What every file's name starts with; the rolled ones add <c>_01</c>, <c>_02</c>, and so on.</summary>
    public const string FileStem = "MindfulnessReminder";

    /// <summary>The file a new log starts in.</summary>
    public const string FileName = FileStem + ".log";

    /// <summary>The size past which the log goes on in the next file, in bytes: 1 MiB.</summary>
    public const long FileSizeLimit = 1024 * 1024;

    /// <summary>
    /// The most files kept, the one being written included; NLog 6.2.2's <c>MaxArchiveFiles</c>
    /// counts that one too, as FlatCheck measured, so it takes this value.
    /// </summary>
    public const int FilesKept = 5;

    /// <summary>The logger of the start, exit and crash lines (R-111, R-114, R-115).</summary>
    public const string ProcessLogger = "Process";

    /// <summary>The logger of the coordinator's lines (R-112).</summary>
    public const string CoordinatorLogger = "Coordinator";

    /// <summary>The logger of the settings store's lines and of a Save's (R-113, R-046).</summary>
    public const string SettingsLogger = "Settings";

    /// <summary>The logger of the auto-start registrar's lines (R-113).</summary>
    public const string AutoStartLogger = "AutoStart";

    /// <summary>The event property that carries <see cref="DecisionLog.Stamp"/>.</summary>
    internal const string StampProperty = "stamp";

    /// <summary>
    /// One line per event: the stamp, the level in capitals padded to five, the process and
    /// thread ids, the logger, the text; an exception follows on the next lines as
    /// <see cref="Exception.ToString"/> renders it (R-110, R-114). <c>flattenException=false</c>:
    /// NLog's default writes the one inner exception of an <see cref="AggregateException"/> in
    /// its place, or a flattened copy with no stack, and the wrapper's own lines are lost.
    /// </summary>
    public const string LineLayout =
        "${event-properties:item=" + StampProperty + "} ${level:uppercase=true:padding=-5} [${processid}:${threadid}] ${logger} ${message}"
        + "${onexception:inner=${newline}${exception:format=ToString:flattenException=false}}";

    /// <summary>
    /// Opens the log: decides the folder (<see cref="ResolveFolder"/>) and configures a
    /// <see cref="LogFactory"/> of its own on it, before any logger exists, so that an
    /// <c>NLog.config</c> beside the executable is never read. Never throws for a path: what
    /// cannot be written is dropped, line by line.
    /// </summary>
    /// <param name="baseDirectory">The executable's folder, <c>AppContext.BaseDirectory</c>; not null. One that is not a full path is never written into.</param>
    /// <param name="fallbackRoot">The local application data folder; not null. Empty when Windows cannot name it, and then there is no fallback.</param>
    /// <returns>The log, which App disposes last; one that writes nothing when there is nowhere to write.</returns>
    public static DecisionLogFile Open(string baseDirectory, string fallbackRoot) => Open(baseDirectory, fallbackRoot, FileSizeLimit);

    /// <summary>
    /// <see cref="Open(string, string)"/> with a size limit of its own, for the tests of the
    /// rolling, which would otherwise write megabytes.
    /// </summary>
    /// <param name="baseDirectory">The executable's folder; not null.</param>
    /// <param name="fallbackRoot">The local application data folder, or empty; not null.</param>
    /// <param name="fileSizeLimit">The size past which the log goes on in the next file, in bytes; above 0.</param>
    /// <returns>The log.</returns>
    internal static DecisionLogFile Open(string baseDirectory, string fallbackRoot, long fileSizeLimit)
    {
        ArgumentNullException.ThrowIfNull(baseDirectory);
        ArgumentNullException.ThrowIfNull(fallbackRoot);

        var folder = ResolveFolder(baseDirectory, fallbackRoot, out var fellBack);
        if (folder.Length == 0)
        {
            return new DecisionLogFile(null, folder, fellBack);
        }

        try
        {
            var factory = new LogFactory { ThrowExceptions = false, ThrowConfigExceptions = false };
            factory.Configuration = Build(factory, folder, fileSizeLimit);
            return new DecisionLogFile(factory, folder, fellBack);
        }
        catch (Exception)
        {
            // A configuration NLog refuses is a log that writes nothing, never a start that fails.
            return new DecisionLogFile(null, folder, fellBack);
        }
    }

    /// <summary>
    /// The folder the log goes to: <see cref="FolderName"/> beside the executable when it can be
    /// written (<see cref="CanWrite"/>), otherwise <see cref="FolderName"/> under
    /// <see cref="FallbackFolder"/> in <paramref name="fallbackRoot"/>, after the same probe.
    /// The fallback is returned even when its probe fails, and NLog then drops the lines.
    /// </summary>
    /// <param name="baseDirectory">The executable's folder; a folder that is not a full path is not written.</param>
    /// <param name="fallbackRoot">The local application data folder; empty or not a full path means no fallback.</param>
    /// <param name="fellBack">Whether the folder beside the executable could not be written.</param>
    /// <returns>The folder's full path, or an empty string when there is nowhere to write.</returns>
    internal static string ResolveFolder(string baseDirectory, string fallbackRoot, out bool fellBack)
    {
        if (Path.IsPathFullyQualified(baseDirectory))
        {
            var beside = Path.Combine(baseDirectory, FolderName);
            if (CanWrite(beside))
            {
                fellBack = false;
                return beside;
            }
        }

        fellBack = true;

        // Never the working folder nor the temporary one: a relative or empty root names
        // neither the owner's profile nor the executable's folder.
        if (!Path.IsPathFullyQualified(fallbackRoot))
        {
            return string.Empty;
        }

        var fallback = Path.Combine(fallbackRoot, FallbackFolder, FolderName);
        CanWrite(fallback);
        return fallback;
    }

    /// <summary>
    /// Every file of the log in <paramref name="folder"/>: <see cref="FileName"/> when it exists,
    /// then each <c>MindfulnessReminder_&lt;NN&gt;.log</c> by its number, so the last is the newest
    /// of the rolling. Which of them NLog opens at a start depends on their sizes and on NLog's
    /// version, so <see cref="CanWrite"/> opens them all and this note does not say which.
    /// </summary>
    /// <param name="folder">The log folder; must exist.</param>
    /// <returns>The files' full paths, the plain one first, then the rolled ones by number; empty when the log has no file yet.</returns>
    internal static IReadOnlyList<string> LogFiles(string folder)
    {
        var rolled = new List<(int Number, string Path)>();

        // A longer extension (".logx") is not listed: the pattern's prefix is longer than any
        // 8.3 short name, so not even a matcher of short names could take one (the fifth review
        // of the branch, 2026-11-27, measured both .NET 8 and cmd's dir).
        foreach (var file in Directory.EnumerateFiles(folder, FileStem + "_*.log"))
        {
            var suffix = Path.GetFileNameWithoutExtension(file)[(FileStem.Length + 1)..];
            if (int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                rolled.Add((number, file));
            }
        }

        var files = new List<string>();
        var plain = Path.Combine(folder, FileName);
        if (File.Exists(plain))
        {
            files.Add(plain);
        }

        files.AddRange(rolled.OrderBy(f => f.Number).Select(f => f.Path));
        return files;
    }

    /// <summary>
    /// The configuration of the log: one file target, kept open and flushed on every line, every
    /// logger from <c>Info</c> up; no console target and no other.
    /// </summary>
    /// <param name="factory">The factory the configuration belongs to.</param>
    /// <param name="folder">The folder of the files; created on the first line when missing.</param>
    /// <param name="fileSizeLimit">The size past which the log goes on in the next file, in bytes.</param>
    /// <returns>The configuration, not yet applied.</returns>
    private static LoggingConfiguration Build(LogFactory factory, string folder, long fileSizeLimit)
    {
        var config = new LoggingConfiguration(factory) { DefaultCultureInfo = CultureInfo.InvariantCulture };

        // The plain target: --preview and --detect write nothing, the mutex allows one tray copy
        // per session, and a copy in another session finds this file held open (the target
        // shares it for reading and deleting only), fails CanWrite and falls back, so the atomic target
        // FlatCheck needs for its two windows has no second writer to guard against (ADR 0097).
        var file = new FileTarget("file")
        {
            // A literal: a path is never parsed as a layout, whatever it holds.
            FileName = Layout.FromLiteral(Path.Combine(folder, FileName)),
            Layout = Layout.FromString(LineLayout),
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            WriteBom = false,
            ArchiveAboveSize = fileSizeLimit,
            MaxArchiveFiles = FilesKept,
            KeepFileOpen = true,
            AutoFlush = true,
            CreateDirs = true,
        };

        config.AddRule(LogLevel.Info, LogLevel.Fatal, file, "*");
        return config;
    }

    /// <summary>
    /// Creates <paramref name="folder"/>, a probe file in it, deleted when closed, and opens for
    /// appending every file of the log there (<see cref="LogFiles"/>), with the share mode NLog's
    /// file target opens it with. A read-only or locked one would pass the folder's probe and,
    /// when NLog opens it, lose every line in silence; which one NLog opens depends on the sizes
    /// and on its version, so the probe asks them all, at the price of a fallback for a file NLog
    /// would not have opened: a read-only old file sends every start to the fallback until it is
    /// made writable or deleted. A file another copy of the application holds open, as one in a
    /// second Windows session does, refuses too, and so does one another program writes, so the
    /// start falls back to its own folder instead of losing its lines (ADR 0097).
    /// </summary>
    /// <param name="folder">The folder to check.</param>
    /// <returns><c>true</c> when the folder, the probe and every file of the log can all be written.</returns>
    private static bool CanWrite(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);

            var probe = Path.Combine(folder, FormattableString.Invariant(
                $"{FileStem}.probe-{Environment.ProcessId}-{Guid.NewGuid():N}.tmp"));
            using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose))
            {
            }

            foreach (var file in LogFiles(folder))
            {
                // NLog's own share mode (FileTarget.CreateFileStream, EnableFileDelete on): a
                // reader that shares writes passes it, as NLog would; a second writer does not.
                using (new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.Read | FileShare.Delete))
                {
                }
            }

            return true;
        }
        catch (Exception)
        {
            // A path below a file, no rights, a read-only or locked file, a full disk: any of
            // them sends the log to the fallback, and none of them may stop the start.
            return false;
        }
    }
}
