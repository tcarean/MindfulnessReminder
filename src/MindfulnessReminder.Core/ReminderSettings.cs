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
/// What the Settings window edits: whether each of the three reminders runs at all, what each
/// of them says, how far apart the periodic ones are, after how long without input the user
/// counts as away, and the two conditions under which any reminder is held back.
///
/// The three reminders -- the one on unlock, the one on the return from idle and the periodic
/// one -- are independent. Each has its own switch and its own message, and no switch has any
/// say over another: the periodic schedule still restarts on every unlock and on every return
/// from idle with those reminders turned off, and they still appear with the periodic one
/// turned off. Above the three sits one switch for all of them,
/// <see cref="RemindersEnabled"/>, which silences everything and changes none of the rest: a
/// reminder runs when both that switch and its own are on, which is what
/// <see cref="PeriodicActive"/>, <see cref="UnlockActive"/> and <see cref="IdleActive"/> say.
///
/// The interval is kept as whole minutes because that is the unit the user types and the
/// unit the tray tooltip counts down in; anything finer would be a number nobody can enter.
/// The bounds are not decoration -- a zero would turn the scheduler into a window every
/// tick, and they are enforced on the way out of the registry as well as in the dialog,
/// because a hand-edited registry value must not be able to do that either.
///
/// The pause settings, the unlock and idle settings and the messages are init-only properties
/// rather than more positional parameters. That is not tidiness: every one of them has a
/// default that is the same on a fresh machine and in a hand-written test, so writing it
/// out at every call site would be repetition with nothing to say, and
/// "new ReminderSettings(true, 30)" goes on meaning exactly what it meant before they
/// existed.
/// </summary>
/// <param name="PeriodicEnabled">
/// The periodic reminder's own switch. Whether it runs is <see cref="PeriodicActive"/>.
/// </param>
/// <param name="IntervalMinutes">
/// The minutes between periodic reminders; <see cref="Normalize"/> clamps it to
/// <see cref="MinIntervalMinutes"/> to <see cref="MaxIntervalMinutes"/>.
/// </param>
public sealed record ReminderSettings(bool PeriodicEnabled, int IntervalMinutes)
{
    public const int MinIntervalMinutes = 1;

    /// <summary>Eight hours. Past a working day the feature has stopped meaning anything.</summary>
    public const int MaxIntervalMinutes = 480;

    public const int DefaultIntervalMinutes = 30;

    /// <summary>
    /// Five seconds. Below that the check costs more than the wait: a reminder held back
    /// through an hour-long call would read the registry hundreds of times for nothing.
    /// </summary>
    public const int MinRetrySeconds = 5;

    /// <summary>
    /// Five minutes. Past that a call that ended is a break not taken for longer than the
    /// shortest interval the app allows.
    /// </summary>
    public const int MaxRetrySeconds = 300;

    public const int DefaultRetrySeconds = 20;

    /// <summary>One minute, the shortest absence the user can ask to be met after.</summary>
    public const int MinIdleMinutes = 1;

    /// <summary>Eight hours, the bound of the interval: one range for both numbers of minutes.</summary>
    public const int MaxIdleMinutes = 480;

    /// <summary>Twenty minutes without input, which the owner chose as "away" (ADR 0092).</summary>
    public const int DefaultIdleMinutes = 20;

    /// <summary>What every reminder said before the text became a setting.</summary>
    public const string DefaultMessage = "Ground yourself";

    /// <summary>
    /// Fifty characters. At the reminder window's 30 px type they can wrap to three lines, one
    /// more than fits between the dot and the Close button. The window is a fixed size on
    /// purpose -- it is placed by hand on the primary monitor -- so such a message is scaled
    /// down to fit rather than growing the window.
    /// </summary>
    public const int MaxMessageLength = 50;

    /// <summary>
    /// What a machine with no saved settings gets: the switch for all reminders and the three
    /// reminders on, every 30 minutes, idle after 20, both pauses on, and the same message on
    /// each. Everything but the two positional values comes from the property initializers
    /// below rather than from here, so each default is written once.
    /// </summary>
    public static readonly ReminderSettings Default = new(true, DefaultIntervalMinutes);

    /// <summary>
    /// The switch for all reminders (R-130). While it is off none of the three appears and
    /// nothing is counted or measured, whatever their own switches say; those, the numbers and
    /// the messages are kept, and apply again when it is back on.
    /// </summary>
    public bool RemindersEnabled { get; init; } = true;

    /// <summary>Whether the periodic reminder runs: its own switch and the one for all are on.</summary>
    public bool PeriodicActive => RemindersEnabled && PeriodicEnabled;

    /// <summary>Whether an unlock shows its reminder: its own switch and the one for all are on.</summary>
    public bool UnlockActive => RemindersEnabled && UnlockEnabled;

    /// <summary>
    /// Whether a return from idle shows its reminder: its own switch and the one for all are on.
    /// </summary>
    public bool IdleActive => RemindersEnabled && IdleEnabled;

    /// <summary>
    /// The unlock reminder's own switch; whether an unlock shows a reminder is
    /// <see cref="UnlockActive"/>. Independent of <see cref="PeriodicEnabled"/>, and it has no
    /// bearing on the periodic schedule, which restarts on every unlock either way.
    /// </summary>
    public bool UnlockEnabled { get; init; } = true;

    /// <summary>What the reminder shown on unlock says. Never empty after <see cref="Normalize"/>.</summary>
    public string UnlockMessage { get; init; } = DefaultMessage;

    /// <summary>What the periodic reminder says. Never empty after <see cref="Normalize"/>.</summary>
    public string PeriodicMessage { get; init; } = DefaultMessage;

    /// <summary>
    /// The own switch of the idle reminder, for when the user comes back after
    /// <see cref="IdleMinutes"/> without input (R-121); whether a return shows it is
    /// <see cref="IdleActive"/>. Independent of the other two switches; with it off a return
    /// still restarts the periodic countdown (R-122).
    /// </summary>
    public bool IdleEnabled { get; init; } = true;

    /// <summary>
    /// The minutes without keyboard or mouse input, the workstation unlocked, after which the
    /// next input is a return from idle; <see cref="Normalize"/> clamps it to
    /// <see cref="MinIdleMinutes"/> to <see cref="MaxIdleMinutes"/>.
    /// </summary>
    public int IdleMinutes { get; init; } = DefaultIdleMinutes;

    /// <summary>
    /// What the reminder shown on the return from idle says. Never empty after
    /// <see cref="Normalize"/>.
    /// </summary>
    public string IdleMessage { get; init; } = DefaultMessage;

    /// <summary>
    /// Hold a reminder back while the microphone or the camera is live -- a call, a meeting,
    /// a recording. Independent of <see cref="PeriodicEnabled"/>: it governs the unlock
    /// reminder too.
    /// </summary>
    public bool PauseWhileMicrophoneInUse { get; init; } = true;

    /// <summary>Hold a reminder back while a full-screen app or presentation mode has the desktop.</summary>
    public bool PauseWhileFullScreen { get; init; } = true;

    /// <summary>How long a held-back reminder waits before the conditions are looked at again.</summary>
    public int RetrySeconds { get; init; } = DefaultRetrySeconds;

    public TimeSpan Interval => TimeSpan.FromMinutes(IntervalMinutes);

    public TimeSpan RetryInterval => TimeSpan.FromSeconds(RetrySeconds);

    /// <summary>The stretch without input from which the next input is a return from idle.</summary>
    public TimeSpan IdleThreshold => TimeSpan.FromMinutes(IdleMinutes);

    /// <summary>True when either pause is switched on and the activity monitor is worth asking.</summary>
    public bool PausesForAnything => PauseWhileMicrophoneInUse || PauseWhileFullScreen;

    /// <summary>
    /// Clamps the three numbers into range and the three messages into shape. Everything that
    /// builds settings goes through this.
    /// </summary>
    /// <returns>
    /// These settings with the numbers clamped and the messages normalized; this same instance
    /// when nothing needed changing.
    /// </returns>
    public ReminderSettings Normalize()
    {
        var normalized = IntervalMinutes switch
        {
            < MinIntervalMinutes => this with { IntervalMinutes = MinIntervalMinutes },
            > MaxIntervalMinutes => this with { IntervalMinutes = MaxIntervalMinutes },
            _ => this,
        };

        normalized = normalized.RetrySeconds switch
        {
            < MinRetrySeconds => normalized with { RetrySeconds = MinRetrySeconds },
            > MaxRetrySeconds => normalized with { RetrySeconds = MaxRetrySeconds },
            _ => normalized,
        };

        normalized = normalized.IdleMinutes switch
        {
            < MinIdleMinutes => normalized with { IdleMinutes = MinIdleMinutes },
            > MaxIdleMinutes => normalized with { IdleMinutes = MaxIdleMinutes },
            _ => normalized,
        };

        var unlockMessage = NormalizeMessage(normalized.UnlockMessage);
        var periodicMessage = NormalizeMessage(normalized.PeriodicMessage);
        var idleMessage = NormalizeMessage(normalized.IdleMessage);

        // A "with" allocates, so it is skipped when there is nothing to change: Normalize
        // runs on every load and every save, and most of them find the messages as written.
        return ReferenceEquals(unlockMessage, normalized.UnlockMessage)
               && ReferenceEquals(periodicMessage, normalized.PeriodicMessage)
               && ReferenceEquals(idleMessage, normalized.IdleMessage)
            ? normalized
            : normalized with
            {
                UnlockMessage = unlockMessage,
                PeriodicMessage = periodicMessage,
                IdleMessage = idleMessage,
            };
    }

    /// <summary>
    /// The message rule, in the same spirit as the clamps above: whatever was written is
    /// read as generously as possible rather than refused. Line breaks and tabs become
    /// spaces, because the box has one line of input and the window wraps for itself;
    /// surrounding space is dropped; nothing at all -- a wiped registry value, or a box the
    /// user cleared with that reminder switched off -- means the default; and anything past
    /// the limit is cut at it, so a hand-edited registry cannot hand the window a longer text
    /// than the dialog lets anyone type. The limit counts UTF-16 units, and a message
    /// never ends in the first half of a character that takes two of them, whether the cut
    /// left it there or it was written so: the half is dropped.
    /// </summary>
    /// <param name="message">The text as written; <c>null</c> reads as the default.</param>
    /// <returns>
    /// The text the rule makes of it. The SAME instance when nothing needed doing, which is
    /// what lets <see cref="Normalize"/> avoid copying the record for nothing.
    /// </returns>
    public static string NormalizeMessage(string? message)
        => TryNormalizeMessage(message, out var text) ? text : DefaultMessage;

    /// <summary>
    /// Whether a message has nothing to say, so that <see cref="NormalizeMessage"/> reads it as
    /// the default text: it is missing, or nothing is left of it once it is trimmed, cut at
    /// the limit and rid of first halves of characters at its end. That is white space alone,
    /// white space and such halves, or an over-long text whose first
    /// <see cref="MaxMessageLength"/> units after the trimming are nothing else. A message
    /// that says the default text itself is not empty. The settings store asks, to name in the log a stored message that fell back
    /// (R-113).
    /// </summary>
    /// <param name="message">The text as written; <c>null</c> is empty.</param>
    /// <returns><c>true</c> when the default text stands in for <paramref name="message"/>.</returns>
    public static bool IsMessageEmpty(string? message) => !TryNormalizeMessage(message, out _);

    /// <summary>
    /// The rule of <see cref="NormalizeMessage"/>, which also tells a message with nothing to
    /// say from one that says the default text.
    /// </summary>
    /// <param name="message">The text as written; <c>null</c> has nothing to say.</param>
    /// <param name="normalized">
    /// What the rule makes of the text, the SAME instance when nothing needed doing; the empty
    /// string when the method returns <c>false</c>.
    /// </param>
    /// <returns>
    /// <c>false</c> when nothing is left of <paramref name="message"/> and the default text
    /// stands in for it.
    /// </returns>
    private static bool TryNormalizeMessage(string? message, out string normalized)
    {
        normalized = string.Empty;

        if (message is null)
        {
            return false;
        }

        var text = message;

        if (text.AsSpan().IndexOfAny('\r', '\n', '\t') >= 0)
        {
            text = text.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
        }

        var trimmed = text.AsSpan().Trim();

        if (trimmed.IsEmpty)
        {
            return false;
        }

        if (trimmed.Length > MaxMessageLength)
        {
            trimmed = trimmed[..MaxMessageLength].TrimEnd();
        }

        // The limit counts UTF-16 units, and a character outside the basic plane (an emoji)
        // takes two. A high surrogate at the end is the first of two with the second missing,
        // half a character, which no window can draw and no file can store, so it goes too.
        // Asked whatever the length, not only after the cut above: the version that cut
        // through a pair could also save the result, and that value is not over the limit.
        // A loop, not one look: with the half gone, what stood before it is the end, and a
        // hand-written value can have a half there too.
        while (char.IsHighSurrogate(trimmed[^1]))
        {
            trimmed = trimmed[..^1].TrimEnd();

            if (trimmed.IsEmpty)
            {
                return false;
            }
        }

        normalized = trimmed.Length == message.Length && ReferenceEquals(text, message)
            ? message
            : trimmed.ToString();
        return true;
    }

    /// <summary>Checks an interval typed in the dialog against the bounds.</summary>
    /// <param name="minutes">The interval, in minutes.</param>
    /// <returns>
    /// <c>true</c> when <paramref name="minutes"/> is something the dialog may accept: from
    /// <see cref="MinIntervalMinutes"/> to <see cref="MaxIntervalMinutes"/>.
    /// </returns>
    public static bool IsIntervalInRange(int minutes)
        => minutes is >= MinIntervalMinutes and <= MaxIntervalMinutes;

    /// <summary>Checks idle minutes typed in the dialog against the bounds.</summary>
    /// <param name="minutes">The stretch without input, in minutes.</param>
    /// <returns>
    /// <c>true</c> when <paramref name="minutes"/> is something the dialog may accept: from
    /// <see cref="MinIdleMinutes"/> to <see cref="MaxIdleMinutes"/>.
    /// </returns>
    public static bool IsIdleMinutesInRange(int minutes)
        => minutes is >= MinIdleMinutes and <= MaxIdleMinutes;

    /// <summary>Checks a retry gap typed in the dialog against the bounds.</summary>
    /// <param name="seconds">The retry gap, in seconds.</param>
    /// <returns>
    /// <c>true</c> when <paramref name="seconds"/> is something the dialog may accept: from
    /// <see cref="MinRetrySeconds"/> to <see cref="MaxRetrySeconds"/>.
    /// </returns>
    public static bool IsRetryInRange(int seconds)
        => seconds is >= MinRetrySeconds and <= MaxRetrySeconds;

    /// <summary>
    /// Checks a message typed in the dialog. For a reminder that is switched on, the dialog
    /// refuses an unacceptable message rather than falling back, because there is a user
    /// standing there to tell; for one that is off it saves the default instead. The fallback
    /// in <see cref="NormalizeMessage"/> is for the registry, where there is nobody to tell.
    /// </summary>
    /// <param name="message">The text as typed; <c>null</c> is refused.</param>
    /// <returns>
    /// <c>true</c> when <paramref name="message"/> is something the dialog may accept:
    /// something other than whitespace, and at most <see cref="MaxMessageLength"/> characters
    /// once trimmed.
    /// </returns>
    public static bool IsMessageAcceptable(string? message)
    {
        if (message is null)
        {
            return false;
        }

        var trimmed = message.AsSpan().Trim();
        return !trimmed.IsEmpty && trimmed.Length <= MaxMessageLength;
    }
}
