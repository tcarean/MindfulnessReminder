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
/// The open decision log of one process (R-110; ADR 0097): the folder <see cref="LogSetup.Open(string, string)"/>
/// chose, and the NLog factory configured on it, from which <see cref="For"/> gives one
/// <see cref="IDecisionLog"/> per logger. Disposing it flushes and closes the file; a log
/// handed out before writes nothing after that.
/// </summary>
public sealed class DecisionLogFile : IDisposable
{
    /// <summary>The factory of this log alone; <c>null</c> when there is nowhere to write.</summary>
    private readonly LogFactory? _factory;

    /// <summary>1 once <see cref="Dispose"/> has run.</summary>
    private int _closed;

    /// <summary>A log on <paramref name="factory"/>, which it disposes.</summary>
    /// <param name="factory">The configured factory, or <c>null</c> for a log that writes nothing.</param>
    /// <param name="folder">The folder the lines go to, or empty when there is none.</param>
    /// <param name="fellBack">Whether that folder is the fallback.</param>
    internal DecisionLogFile(LogFactory? factory, string folder, bool fellBack)
    {
        _factory = factory;
        Folder = folder;
        FellBack = fellBack;
    }

    /// <summary>The folder the lines go to; empty when there is nowhere to write (R-110).</summary>
    public string Folder { get; }

    /// <summary>Whether the folder beside the executable could not be written and the fallback was taken.</summary>
    public bool FellBack { get; }

    /// <summary>Whether <see cref="Dispose"/> has run.</summary>
    internal bool IsClosed => Volatile.Read(ref _closed) == 1;

    /// <summary>The log of one logger, whose name each of its lines carries (R-110).</summary>
    /// <param name="loggerName">One of <see cref="LogSetup.ProcessLogger"/>, <see cref="LogSetup.CoordinatorLogger"/>, <see cref="LogSetup.SettingsLogger"/> or <see cref="LogSetup.AutoStartLogger"/>; not null.</param>
    /// <returns>The log; one that drops every line when there is nowhere to write or this log is closed.</returns>
    public IDecisionLog For(string loggerName)
    {
        ArgumentNullException.ThrowIfNull(loggerName);

        if (_factory is null || IsClosed)
        {
            return NullDecisionLog.Instance;
        }

        try
        {
            return new NLogDecisionLog(this, _factory.GetLogger(loggerName));
        }
        catch (Exception)
        {
            return NullDecisionLog.Instance;
        }
    }

    /// <summary>Flushes and closes the file, once; later calls do nothing. Never throws.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _closed, 1) == 1)
        {
            return;
        }

        try
        {
            _factory?.Dispose();
        }
        catch (Exception)
        {
            // The last line may be lost; the exit goes on.
        }
    }
}
