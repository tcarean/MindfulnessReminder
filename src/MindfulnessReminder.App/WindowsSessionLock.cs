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
/// The Windows question behind a start: whether this session is locked right now. The session
/// events say what changes, and a copy that Windows starts behind a lock gets no event for the
/// lock it was started in, so it has to ask (R-123, ADR 0094).
///
/// Nothing here decides anything: <see cref="SystemEventsSessionMonitor"/> passes the answer
/// on, and what a start behind a lock means is the coordinator's business.
/// </summary>
internal static class WindowsSessionLock
{
    /// <summary>WTS_CURRENT_SESSION: the session the calling process runs in.</summary>
    private const uint CurrentSession = 0xFFFFFFFF;

    /// <summary>WTSSessionInfoEx of WTS_INFO_CLASS: the answer is a WTSINFOEXW.</summary>
    private const int SessionInfoEx = 25;

    /// <summary>The one value of WTSINFOEXW.Level: the data is a WTSINFOEX_LEVEL1_W.</summary>
    private const int LevelOne = 1;

    /// <summary>WTS_SESSIONSTATE_LOCK, the value of SessionFlags while the session is locked.</summary>
    private const int SessionStateLock = 0;

    /// <summary>WTS_SESSIONSTATE_UNLOCK, the value of SessionFlags while it is unlocked.</summary>
    private const int SessionStateUnlock = 1;

    /// <summary>Where WTSINFOEXW.Level is in the answer.</summary>
    private const int LevelOffset = 0;

    /// <summary>
    /// Where WTSINFOEX_LEVEL1_W.SessionFlags is in the answer: the level, four bytes of padding
    /// before the union, which holds 64-bit times and so starts on a multiple of eight, then
    /// the session's number and its connection state.
    /// </summary>
    private const int SessionFlagsOffset = 16;

    /// <summary>
    /// Asks Windows what the session this process runs in is: locked or unlocked.
    /// </summary>
    /// <returns>
    /// <see cref="SessionLockState.Locked"/> or <see cref="SessionLockState.Unlocked"/> as
    /// Windows reports it; <see cref="SessionLockState.Unknown"/> when it reports a state it
    /// does not know (WTS_SESSIONSTATE_UNKNOWN) or any other value, when the call fails (Remote
    /// Desktop Services not running), when the function is not there to be called, and when
    /// the answer is not of the level asked for or too short to hold the flags.
    /// </returns>
    public static SessionLockState Read()
    {
        IntPtr answer;
        uint length;

        try
        {
            if (!WTSQuerySessionInformationW(IntPtr.Zero, CurrentSession, SessionInfoEx, out answer, out length))
            {
                return SessionLockState.Unknown;
            }
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            // A Windows without the library or the function says nothing about the session,
            // and nothing must come of it: thrown from here, it would end every start in the
            // crash dialog, since the coordinator asks as it starts.
            return SessionLockState.Unknown;
        }

        try
        {
            // An answer too short to hold the flags says nothing; nothing is read past its end.
            if (length < SessionFlagsOffset + sizeof(int) || Marshal.ReadInt32(answer, LevelOffset) != LevelOne)
            {
                return SessionLockState.Unknown;
            }

            // Two values are an answer. Everything else is "cannot tell", so that a lock is
            // never read out of an answer that holds none, and neither is an unlock.
            return Marshal.ReadInt32(answer, SessionFlagsOffset) switch
            {
                SessionStateLock => SessionLockState.Locked,
                SessionStateUnlock => SessionLockState.Unlocked,
                _ => SessionLockState.Unknown,
            };
        }
        finally
        {
            WTSFreeMemory(answer);
        }
    }

    /// <summary>
    /// wtsapi32's WTSQuerySessionInformationW: one piece of information about a session.
    /// </summary>
    /// <param name="server">The server to ask; zero (WTS_CURRENT_SERVER_HANDLE) is this machine.</param>
    /// <param name="sessionId">The session; <see cref="CurrentSession"/> is the caller's own.</param>
    /// <param name="infoClass">Which information, a value of WTS_INFO_CLASS.</param>
    /// <param name="buffer">
    /// The answer, allocated by Windows and freed with <see cref="WTSFreeMemory"/>; undefined
    /// when the call fails.
    /// </param>
    /// <param name="bytesReturned">The length of the answer in bytes.</param>
    /// <returns><c>true</c> when <paramref name="buffer"/> was written.</returns>
    [DllImport("wtsapi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WTSQuerySessionInformationW(
        IntPtr server,
        uint sessionId,
        int infoClass,
        out IntPtr buffer,
        out uint bytesReturned);

    /// <summary>wtsapi32's WTSFreeMemory: frees an answer of the function above.</summary>
    /// <param name="memory">The buffer to free.</param>
    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(IntPtr memory);
}
