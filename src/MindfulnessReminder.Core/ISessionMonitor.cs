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
/// What the interactive session is at one moment, as far as Windows will say (R-123).
/// </summary>
public enum SessionLockState
{
    /// <summary>
    /// Windows did not say: the call failed or could not be made, or it answered with a state
    /// it does not know. Never taken for a lock at a start, and never for an unlock afterwards.
    /// </summary>
    Unknown,

    /// <summary>The workstation is locked.</summary>
    Locked,

    /// <summary>The workstation is unlocked.</summary>
    Unlocked,
}

/// <summary>
/// Raises events when the interactive session is locked and unlocked, and says what it is
/// now. The production implementation sits on SystemEvents.SessionSwitch; keeping it behind
/// this interface means the whole reminder policy is testable, and a
/// WTSRegisterSessionNotification implementation could be swapped in without touching anything
/// else.
/// </summary>
public interface ISessionMonitor : IDisposable
{
    /// <summary>
    /// What the session is at the moment of the call. The two events say what changes; a copy
    /// started behind a lock hears no event for that lock, so the coordinator asks at its
    /// start, and after a start behind a lock it asks again, every
    /// <see cref="ReminderCoordinator.DefaultLockedStartRefresh"/>, until an unlock or a lock
    /// is heard (R-123). <see cref="SessionLockState.Unknown"/> when the state cannot be read.
    /// </summary>
    SessionLockState LockState { get; }

    /// <summary>Raised on the UI thread after the workstation is unlocked.</summary>
    event EventHandler? Unlocked;

    /// <summary>
    /// Raised on the UI thread after the workstation is locked. The periodic reminder needs
    /// it: without a lock event its deadline would pass behind the lock screen and the
    /// window would be created where nobody can see it. Nothing shows a reminder on lock.
    /// </summary>
    event EventHandler? Locked;

    /// <summary>
    /// Starts raising <see cref="Unlocked"/> and <see cref="Locked"/>. Calling it again does
    /// nothing.
    /// </summary>
    void Start();
}
