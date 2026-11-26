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
/// When the user last touched the keyboard or the mouse. It is a seam for the same reason
/// <see cref="IActivityMonitor"/> is: asking is a Windows call, and what the answer means is
/// <see cref="IdleReturnDetector"/>'s to say, on numbers a test can write down.
/// </summary>
public interface ILastInputSource
{
    /// <summary>
    /// Reads the system tick count and the stamp of the last input. Cheap enough for every
    /// tick: one call, no registry.
    /// </summary>
    /// <returns>
    /// The reading; <see cref="LastInputReading.InputNow"/> when the stamp cannot be read.
    /// </returns>
    LastInputReading Read();
}
