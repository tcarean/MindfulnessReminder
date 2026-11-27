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
/// Where the application's decisions are written, one text per event (R-110; ADR 0073,
/// ADR 0097). <see cref="DecisionLog"/> composes the texts; <see cref="NLogDecisionLog"/>, which
/// <see cref="DecisionLogFile.For"/> gives, keeps them in the file and
/// <see cref="NullDecisionLog"/> keeps none. A write never fails its caller: the callers include
/// catch blocks and the crash handler, so an implementation that cannot keep a line drops it and
/// does not throw.
/// </summary>
public interface IDecisionLog
{
    /// <summary>
    /// Records one event at the level <c>INFO</c>, or drops it when it cannot be kept. Does not
    /// throw for a text that is not null.
    /// </summary>
    /// <param name="text">
    /// What happened, as <see cref="DecisionLog"/> renders it; not null. Line breaks are allowed
    /// and are folded into one line by the writer.
    /// </param>
    void Write(string text);

    /// <summary>
    /// Records the failure that ends the process at the level <c>FATAL</c>, the text on its line
    /// and the exception below it (R-114), or drops it when it cannot be kept. Does not throw
    /// for a text and an exception that are not null.
    /// </summary>
    /// <param name="text">What the crash dialog says, <see cref="DecisionLog.Crashed"/>; not null, folded like <see cref="Write"/>'s.</param>
    /// <param name="exception">The exception, written whole, stack and inner exceptions included; not null.</param>
    void Fatal(string text, Exception exception);
}

/// <summary>The log of a copy that keeps none: every write is dropped. The default everywhere.</summary>
internal sealed class NullDecisionLog : IDecisionLog
{
    /// <summary>The one instance; the type has no state.</summary>
    public static readonly NullDecisionLog Instance = new();

    /// <summary>Keeps the type to its one instance.</summary>
    private NullDecisionLog()
    {
    }

    /// <inheritdoc/>
    public void Write(string text)
    {
    }

    /// <inheritdoc/>
    public void Fatal(string text, Exception exception)
    {
    }
}
