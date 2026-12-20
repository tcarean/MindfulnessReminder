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

namespace MindfulnessReminder.Core;

/// <summary>Which of the three reminders a log line is about (R-112).</summary>
public enum ReminderKind
{
    /// <summary>The reminder shown on an unlock (R-010).</summary>
    Unlock,

    /// <summary>The reminder shown on the return from idle (R-121).</summary>
    Idle,

    /// <summary>The reminder shown at the interval (R-021).</summary>
    Periodic,
}

/// <summary>
/// Every text the decision log can hold, the stamp of a line and its folding (R-110 to R-115;
/// ADR 0073, ADR 0097). Pure functions: the callers decide when, this type decides the words,
/// and the tests pin both. The writer, <see cref="NLogDecisionLog"/>, folds each text with
/// <see cref="Fold"/> and stamps it with <see cref="Stamp"/>; NLog lays the rest of the line out.
/// </summary>
public static class DecisionLog
{
    /// <summary>The line written when the workstation locks.</summary>
    public const string Locked = "Workstation locked";

    /// <summary>
    /// The line written, once, by a copy that was started while the workstation was locked: no
    /// <see cref="Locked"/> line precedes the unlock that follows (R-123).
    /// </summary>
    public const string StartedLocked = "Workstation locked at the start";

    /// <summary>
    /// The line written when a tick after a start behind a lock finds the workstation unlocked
    /// and no unlock was heard for it (R-123).
    /// </summary>
    public const string FoundUnlocked = "Workstation found unlocked";

    /// <summary>The line written when the workstation unlocks.</summary>
    public const string Unlocked = "Workstation unlocked";

    /// <summary>What a line break inside an event's text becomes, so one event is one line.</summary>
    private const string BreakSeparator = " | ";

    /// <summary>
    /// Renders the time a line starts with (R-110): the local time to a tenth of a millisecond
    /// and its offset from UTC, so that the hour repeated when the clock goes back in autumn
    /// reads as two offsets and not as lines out of order.
    /// </summary>
    /// <param name="time">When the event happened, with the offset in force then; the writer passes <c>DateTimeOffset.Now</c>.</param>
    /// <returns><c>yyyy-MM-dd HH:mm:ss.ffff zzz</c> in the invariant culture, for example <c>2026-10-26 08:17:09.1234 +02:00</c>.</returns>
    public static string Stamp(DateTimeOffset time)
        => time.ToString("yyyy-MM-dd HH:mm:ss.ffff zzz", CultureInfo.InvariantCulture);

    /// <summary>Puts an event's text on one line (R-110).</summary>
    /// <param name="text">
    /// The event's text; not null. Each line break (a carriage return and a line feed together,
    /// or either alone) becomes <c> | </c>.
    /// </param>
    /// <returns>The text without a line break.</returns>
    public static string Fold(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        // The pair first, so it is one break and not two; a carriage return left after that
        // stands alone, and an editor shows it as a line break like the others.
        return text
            .Replace("\r\n", BreakSeparator)
            .Replace("\n", BreakSeparator)
            .Replace("\r", BreakSeparator);
    }

    /// <summary>The first line of a start (R-111).</summary>
    /// <param name="banner">The name and version, <see cref="VersionInfo.Banner"/>.</param>
    /// <param name="runtime">The runtime's description, as <c>RuntimeInformation.FrameworkDescription</c> gives it.</param>
    /// <param name="args">The command-line arguments, without the program's name; not null.</param>
    /// <param name="hresult">What <c>RegisterApplicationRestart</c> returned; 0 is success.</param>
    /// <param name="folder">The folder the log is written in, <see cref="DecisionLogFile.Folder"/>; not null.</param>
    /// <param name="fellBack">Whether that folder is the fallback, the one beside the executable not being writable (<see cref="DecisionLogFile.FellBack"/>).</param>
    /// <returns>
    /// <c>Started &lt;banner&gt; on &lt;runtime&gt;, arguments: &lt;args or (none)&gt;; restart
    /// registration: ok</c>, or <c>refused (0x&lt;hresult&gt;)</c>, then <c>; log folder:
    /// &lt;folder&gt;</c>, and <c> (fallback: the log beside the executable cannot be
    /// written)</c> when it is the fallback: the folder there, or a file of the log in it, refused.
    /// </returns>
    public static string Started(string banner, string runtime, IReadOnlyList<string> args, int hresult, string folder, bool fellBack)
    {
        ArgumentNullException.ThrowIfNull(banner);
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(folder);

        var arguments = args.Count == 0 ? "(none)" : string.Join(' ', args);
        var registration = hresult == 0
            ? "ok"
            : "refused (0x" + hresult.ToString("X8", CultureInfo.InvariantCulture) + ")";
        var fallback = fellBack ? " (fallback: the log beside the executable cannot be written)" : string.Empty;

        return "Started " + banner + " on " + runtime + ", arguments: " + arguments
               + "; restart registration: " + registration + "; log folder: " + folder + fallback;
    }

    /// <summary>The last line of a copy that exits cleanly (R-115).</summary>
    /// <param name="uptime">How long the copy ran, from the start of <c>OnStartup</c>; whole minutes are kept, rounded down.</param>
    /// <returns><c>Exited after &lt;N&gt; min</c>.</returns>
    public static string Exited(TimeSpan uptime) => "Exited after " + Number((long)uptime.TotalMinutes) + " min";

    /// <summary>Every setting in one line, as the settings lines use it (R-113).</summary>
    /// <param name="settings">The settings to describe; not null.</param>
    /// <returns>
    /// <c>reminders on, periodic on every 30 min, unlock on, idle on after 20 min, pause for mic
    /// on, pause for full screen on, retry 20 s, messages "Ground yourself" / "Ground yourself" /
    /// "Ground yourself"</c>, with the values in force; the first is the switch for all
    /// reminders, and the three after it are the reminders' own, whatever the first says. The
    /// messages are the unlock, the idle and the periodic one, in that order.
    /// </returns>
    public static string Summary(ReminderSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return "reminders " + OnOff(settings.RemindersEnabled)
               + ", periodic " + OnOff(settings.PeriodicEnabled)
               + " every " + Number(settings.IntervalMinutes) + " min, unlock " + OnOff(settings.UnlockEnabled)
               + ", idle " + OnOff(settings.IdleEnabled) + " after " + Number(settings.IdleMinutes) + " min"
               + ", pause for mic " + OnOff(settings.PauseWhileMicrophoneInUse)
               + ", pause for full screen " + OnOff(settings.PauseWhileFullScreen)
               + ", retry " + Number(settings.RetrySeconds) + " s, messages \""
               + settings.UnlockMessage + "\" / \"" + settings.IdleMessage + "\" / \""
               + settings.PeriodicMessage + "\"";
    }

    /// <summary>The words for a reason a reminder was held back or skipped.</summary>
    /// <param name="reason">The reason; <see cref="ReminderSuppression.None"/> is not one.</param>
    /// <returns><c>microphone or camera in use</c> or <c>full screen</c>.</returns>
    public static string Reason(ReminderSuppression reason) => reason switch
    {
        ReminderSuppression.MicrophoneInUse => "microphone or camera in use",
        ReminderSuppression.FullScreen => "full screen",
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Not a reason to hold a reminder back."),
    };

    /// <summary>A reminder that appeared (R-112).</summary>
    /// <param name="kind">Which reminder.</param>
    /// <param name="message">What it said; not null.</param>
    /// <returns><c>Unlock reminder shown: &lt;message&gt;</c>, or the idle or the periodic one.</returns>
    public static string ReminderShown(ReminderKind kind, string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return Name(kind) + " shown: " + message;
    }

    /// <summary>
    /// The reminder of a return that closed a reminder left open and took its place (R-124).
    /// </summary>
    /// <param name="kind">Which reminder was shown: the unlock or the idle one.</param>
    /// <param name="message">What it said; not null.</param>
    /// <returns><c>&lt;kind&gt; reminder shown in place of the open one: &lt;message&gt;</c>.</returns>
    public static string ShownInPlace(ReminderKind kind, string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return Name(kind) + " shown in place of the open one: " + message;
    }

    /// <summary>A return from idle, whatever becomes of its reminder (R-122).</summary>
    /// <param name="idle">How long the user was away; whole minutes are kept, rounded down.</param>
    /// <returns><c>Back from idle after &lt;N&gt; min</c>.</returns>
    public static string BackFromIdle(TimeSpan idle)
        => "Back from idle after " + Number((long)idle.TotalMinutes) + " min";

    /// <summary>A return whose reminder is switched off (R-013, R-121).</summary>
    /// <param name="kind">Which reminder: the unlock or the idle one.</param>
    /// <returns><c>&lt;kind&gt; reminder skipped: switched off</c>.</returns>
    public static string SkippedOff(ReminderKind kind) => Name(kind) + " skipped: switched off";

    /// <summary>
    /// An unlock while all reminders are switched off, whatever the unlock reminder's own switch
    /// says (R-130).
    /// </summary>
    /// <returns><c>Unlock reminder skipped: all reminders switched off</c>.</returns>
    public static string SkippedAllOff()
        => Name(ReminderKind.Unlock) + " skipped: all reminders switched off";

    /// <summary>
    /// The reminder, whichever it was, that was open or queued when all reminders were switched
    /// off (R-130).
    /// </summary>
    /// <returns><c>Open reminder closed: all reminders switched off</c>.</returns>
    public static string ClosedAllOff() => "Open reminder closed: all reminders switched off";

    /// <summary>A return within the debounce of the last reminder (R-011, R-121).</summary>
    /// <param name="kind">Which reminder: the unlock or the idle one.</param>
    /// <param name="since">How long ago the last reminder was shown; whole seconds are kept.</param>
    /// <returns><c>&lt;kind&gt; reminder skipped: one shown &lt;N&gt; s ago</c>.</returns>
    public static string SkippedRecent(ReminderKind kind, TimeSpan since)
        => Name(kind) + " skipped: one shown " + Number((long)since.TotalSeconds) + " s ago";

    /// <summary>The reminder of a return skipped for a pause (R-014, R-121).</summary>
    /// <param name="kind">Which reminder: the unlock or the idle one.</param>
    /// <param name="reason">Why; not <see cref="ReminderSuppression.None"/>.</param>
    /// <returns><c>&lt;kind&gt; reminder skipped: &lt;reason&gt;</c>.</returns>
    public static string Skipped(ReminderKind kind, ReminderSuppression reason)
        => Name(kind) + " skipped: " + Reason(reason);

    /// <summary>
    /// A return whose own input closed the reminder that was open: that reminder met the user,
    /// so the return's is not shown after it (R-124).
    /// </summary>
    /// <param name="kind">Which reminder was not shown: the idle one.</param>
    /// <returns><c>&lt;kind&gt; reminder skipped: the open one was just closed</c>.</returns>
    public static string SkippedJustClosed(ReminderKind kind)
        => Name(kind) + " skipped: the open one was just closed";

    /// <summary>
    /// An idle reminder closed by the lock that followed it at once: the input that brought it
    /// was the one that locked the workstation, not a return (R-123).
    /// </summary>
    /// <returns><c>Idle reminder closed: locked right after it was shown</c>.</returns>
    public static string ClosedAtLock()
        => Name(ReminderKind.Idle) + " closed: locked right after it was shown";

    /// <summary>A reminder that found its window open and raised it instead (R-112).</summary>
    /// <param name="kind">Which reminder.</param>
    /// <returns><c>&lt;kind&gt; reminder: window already open, brought to front</c>.</returns>
    public static string BroughtToFront(ReminderKind kind) => Name(kind) + ": window already open, brought to front";

    /// <summary>A periodic reminder held back for the first time, or for a new reason (R-033).</summary>
    /// <param name="reason">Why; not <see cref="ReminderSuppression.None"/>.</param>
    /// <param name="retry">How often it is looked at again.</param>
    /// <returns><c>Periodic reminder held back: &lt;reason&gt;, looking again every &lt;N&gt; s</c>.</returns>
    public static string HeldBack(ReminderSuppression reason, TimeSpan retry)
        => "Periodic reminder held back: " + Reason(reason) + ", looking again every "
           + Number((long)retry.TotalSeconds) + " s";

    /// <summary>
    /// A periodic reminder that, after being held back, found its window open and raised it
    /// (R-112): the hold ends here, with its total.
    /// </summary>
    /// <param name="held">How long it was held back; rounded up to whole minutes, 1 at least.</param>
    /// <returns><c>Periodic reminder: window already open, brought to front after &lt;N&gt; min held back</c>.</returns>
    public static string BroughtToFrontAfterHold(TimeSpan held)
        => BroughtToFront(ReminderKind.Periodic) + " after " + Number(HeldMinutes(held)) + " min held back";

    /// <summary>A periodic reminder that appeared after being held back (R-033).</summary>
    /// <param name="held">How long it was held back; rounded up to whole minutes, 1 at least.</param>
    /// <param name="message">What it said; not null.</param>
    /// <returns><c>Periodic reminder shown after &lt;N&gt; min held back: &lt;message&gt;</c>.</returns>
    public static string ShownAfterHold(TimeSpan held, string message)
    {
        ArgumentNullException.ThrowIfNull(message);

        return "Periodic reminder shown after " + Number(HeldMinutes(held)) + " min held back: " + message;
    }

    /// <summary>
    /// The tick that found the clock moved back and started the countdown over (R-025, R-112).
    /// </summary>
    /// <returns><c>Clock moved back: countdown restarted</c>.</returns>
    public static string ClockMovedBack() => "Clock moved back: countdown restarted";

    /// <summary>A hold's length as the log states it: whole minutes, rounded up, 1 at least.</summary>
    /// <param name="held">How long the reminder was held back.</param>
    /// <returns>The minutes.</returns>
    private static long HeldMinutes(TimeSpan held) => Math.Max(1, (long)Math.Ceiling(held.TotalMinutes));

    /// <summary>
    /// Settings saved and applied at once, from the Settings window (R-026) or by the tray
    /// menu's "Reminders enabled" (R-131).
    /// </summary>
    /// <param name="settings">The settings now in force; not null.</param>
    /// <returns><c>Settings applied: &lt;summary&gt;</c>.</returns>
    public static string SettingsApplied(ReminderSettings settings) => "Settings applied: " + Summary(settings);

    /// <summary>Settings read from the registry at start (R-113).</summary>
    /// <param name="settings">What was read, after the clamp; not null.</param>
    /// <param name="fallbacks">
    /// The names of the values that were missing or did not read, and of the messages stored
    /// with nothing to say; not null.
    /// </param>
    /// <param name="clamps">One text per number out of range, <c>&lt;name&gt; &lt;read&gt; -&gt; &lt;kept&gt;</c>; not null.</param>
    /// <param name="cuts">
    /// One text per message over the length limit, <c>&lt;name&gt; &lt;length read&gt; -&gt;
    /// &lt;length kept&gt;</c>; not null.
    /// </param>
    /// <param name="refused">Whether the registry refused to be read, every default used.</param>
    /// <returns>
    /// <c>Settings loaded: &lt;summary&gt;</c>, then <c>; defaults used for ...</c>, <c>; clamped
    /// ...</c> and <c>; cut ...</c>, in that order, or <c>; the registry refused to be read,
    /// every default used</c>, as they apply.
    /// </returns>
    public static string SettingsLoaded(
        ReminderSettings settings,
        IReadOnlyList<string> fallbacks,
        IReadOnlyList<string> clamps,
        IReadOnlyList<string> cuts,
        bool refused)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(fallbacks);
        ArgumentNullException.ThrowIfNull(clamps);
        ArgumentNullException.ThrowIfNull(cuts);

        var text = new StringBuilder("Settings loaded: ").Append(Summary(settings));

        if (refused)
        {
            return text.Append("; the registry refused to be read, every default used").ToString();
        }

        if (fallbacks.Count > 0)
        {
            text.Append("; defaults used for ").Append(string.Join(", ", fallbacks));
        }

        foreach (var clamp in clamps)
        {
            text.Append("; clamped ").Append(clamp);
        }

        foreach (var cut in cuts)
        {
            text.Append("; cut ").Append(cut);
        }

        return text.ToString();
    }

    /// <summary>Settings written to the registry (R-113).</summary>
    /// <param name="settings">What was written, after the clamp; not null.</param>
    /// <returns><c>Settings saved: &lt;summary&gt;</c>.</returns>
    public static string SettingsSaved(ReminderSettings settings) => "Settings saved: " + Summary(settings);

    /// <summary>
    /// The registry refused the write of a Save in the Settings window (R-046) or of a click on
    /// the tray menu's "Reminders enabled" (R-131).
    /// </summary>
    /// <param name="refusal">The exception the registry threw; not null.</param>
    /// <returns><c>Settings not saved: the registry refused (&lt;type name&gt;)</c>.</returns>
    public static string SettingsSaveRefused(Exception refusal)
    {
        ArgumentNullException.ThrowIfNull(refusal);
        return "Settings not saved: the registry refused (" + refusal.GetType().Name + ")";
    }

    /// <summary>The first run registered the application for Windows startup (R-003).</summary>
    /// <param name="command">The quoted path written to the Run key; not null.</param>
    /// <returns><c>Auto-start registered: &lt;command&gt;</c>.</returns>
    public static string AutoStartRegistered(string command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return "Auto-start registered: " + command;
    }

    /// <summary>A later run rewrote the Run key's path to the running executable (R-006).</summary>
    /// <param name="command">The quoted path now in the Run key; not null.</param>
    /// <returns><c>Auto-start entry repaired to &lt;command&gt;</c>.</returns>
    public static string AutoStartRepaired(string command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return "Auto-start entry repaired to " + command;
    }

    /// <summary>The registry refused a read or a write while registering or repairing (R-003, R-006).</summary>
    /// <param name="refusal">The exception the registry threw; not null.</param>
    /// <returns><c>Auto-start: the registry refused (&lt;type name&gt;), no registration made</c>.</returns>
    public static string AutoStartRefused(Exception refusal)
    {
        ArgumentNullException.ThrowIfNull(refusal);

        // "No registration made", not "nothing changed": a path repaired before the refusal
        // stays repaired (R-003), and its own line precedes this one.
        return "Auto-start: the registry refused (" + refusal.GetType().Name + "), no registration made";
    }

    /// <summary>The crash dialog's text, as the log records it before the dialog opens (R-114).</summary>
    /// <param name="text">What <see cref="CrashReport.Format"/> rendered; not null.</param>
    /// <returns><c>Crashed: &lt;text&gt;</c>, the line breaks left for <see cref="Fold"/> to fold.</returns>
    public static string Crashed(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return "Crashed: " + text;
    }

    /// <summary>The words a line starts with for each reminder.</summary>
    /// <param name="kind">Which reminder.</param>
    /// <returns><c>Unlock reminder</c>, <c>Idle reminder</c> or <c>Periodic reminder</c>.</returns>
    private static string Name(ReminderKind kind) => kind switch
    {
        ReminderKind.Unlock => "Unlock reminder",
        ReminderKind.Idle => "Idle reminder",
        _ => "Periodic reminder",
    };

    /// <summary>A switch, as the summary writes it.</summary>
    /// <param name="value">The switch.</param>
    /// <returns><c>on</c> or <c>off</c>.</returns>
    private static string OnOff(bool value) => value ? "on" : "off";

    /// <summary>A number in the invariant culture, so a line reads the same on every machine.</summary>
    /// <param name="value">The number.</param>
    /// <returns>Its decimal digits.</returns>
    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
