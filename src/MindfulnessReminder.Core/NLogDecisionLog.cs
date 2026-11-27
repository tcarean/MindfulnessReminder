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

using NLog;

namespace MindfulnessReminder.Core;

/// <summary>
/// The decision log of one NLog logger (R-110, R-114; ADR 0097): each text folded to one line
/// (<see cref="DecisionLog.Fold"/>), stamped (<see cref="DecisionLog.Stamp"/>) and handed to
/// NLog as a message with no parameters, so that it is never read as a template. Every failure
/// is swallowed: a log must never take the tray down.
/// </summary>
internal sealed class NLogDecisionLog : IDecisionLog
{
    /// <summary>The log this one belongs to, asked whether it is closed before each line.</summary>
    private readonly DecisionLogFile _file;

    /// <summary>The logger whose name the lines carry.</summary>
    private readonly Logger _logger;

    /// <summary>A log writing through <paramref name="logger"/> while <paramref name="file"/> is open.</summary>
    /// <param name="file">The open log the logger's factory belongs to; not null.</param>
    /// <param name="logger">The logger; not null.</param>
    internal NLogDecisionLog(DecisionLogFile file, Logger logger)
    {
        _file = file;
        _logger = logger;
    }

    /// <inheritdoc/>
    public void Write(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Log(LogLevel.Info, text, null);
    }

    /// <inheritdoc/>
    public void Fatal(string text, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(exception);
        Log(LogLevel.Fatal, text, exception);
    }

    /// <summary>Writes one event, or drops it when the log is closed or the write fails.</summary>
    /// <param name="level">The level: <c>Info</c>, or <c>Fatal</c> for the crash.</param>
    /// <param name="text">The text, not yet folded.</param>
    /// <param name="exception">The exception written below the line, or <c>null</c>.</param>
    private void Log(LogLevel level, string text, Exception? exception)
    {
        if (_file.IsClosed)
        {
            return;
        }

        try
        {
            // Stamped with the local clock, read directly: the time is for the owner's eyes, in
            // the owner's time, and no rule depends on it (ADR 0073). A DateTimeOffset carries
            // the offset of that instant, which a local DateTime leaves to be guessed in the hour
            // repeated in autumn (ADR 0097).
            var logEvent = new LogEventInfo(level, _logger.Name, DecisionLog.Fold(text)) { Exception = exception };
            logEvent.Properties[LogSetup.StampProperty] = DecisionLog.Stamp(DateTimeOffset.Now);
            _logger.Log(logEvent);
        }
        catch (Exception)
        {
            // A locked file, a full disk, a layout that failed: the line is lost, the
            // application goes on.
        }
    }
}
