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

using System.Runtime.InteropServices;
using MindfulnessReminder.Core;

namespace MindfulnessReminder.App;

/// <summary>
/// The Windows question behind the idle reminder: when the keyboard or the mouse of this
/// session was last used, as <c>GetLastInputInfo</c> stamps it, beside the system tick count
/// the stamp is taken from.
///
/// Nothing here decides anything. The two numbers go to
/// <see cref="LastInputReading.FromTickCounts"/>, which puts the 32-bit stamp on the 64-bit
/// count, and what a distance between two inputs means is
/// <see cref="IdleReturnDetector"/>'s business.
/// </summary>
internal sealed class WindowsLastInputSource : ILastInputSource
{
    /// <inheritdoc/>
    public LastInputReading Read()
    {
        var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };

        // The stamp first and the count after it, never the other way round: an input that
        // lands between the two calls is then stamped before the count, where it belongs. On
        // Windows Environment.TickCount64 is GetTickCount64, whose 32 low bits are the clock
        // of the stamp (measured on 2026-11-26, ADR 0092).
        var stamped = GetLastInputInfo(ref info);
        var now = Environment.TickCount64;

        // A call that fails says nothing about the user, and nothing is what must come of it:
        // a reading of no input is never a new one, so it is no return from idle and it does
        // not end the stretch either.
        return stamped
            ? LastInputReading.FromTickCounts(now, info.dwTime)
            : LastInputReading.NoInput(now);
    }

    /// <summary>The LASTINPUTINFO structure of user32.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct LASTINPUTINFO
    {
        /// <summary>The size of the structure in bytes, which the caller fills in.</summary>
        public uint cbSize;

        /// <summary>The tick count at the last input: the 32 low bits of GetTickCount64.</summary>
        public uint dwTime;
    }

    /// <summary>
    /// user32's GetLastInputInfo: the time of the last keyboard or mouse input of the session.
    /// </summary>
    /// <param name="info">
    /// The structure to fill, its <c>cbSize</c> set; <c>dwTime</c> is undefined when the call
    /// fails.
    /// </param>
    /// <returns><c>true</c> when <paramref name="info"/> was written.</returns>
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetLastInputInfo(ref LASTINPUTINFO info);
}
