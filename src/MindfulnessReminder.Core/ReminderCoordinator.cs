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
/// The single place that decides when a reminder appears. Three things can ask for one -- an
/// unlock, a return from idle, and the periodic schedule -- and all go through here, so the
/// rules about not stacking windows are written once. Each has its own switch and its own
/// message in <see cref="ReminderSettings"/>, and they are independent: turning the unlock or
/// the idle reminder off does not stop the schedule restarting on a return, and turning the
/// periodic one off does not stop the other two. One more switch,
/// <see cref="ReminderSettings.RemindersEnabled"/>, is over all three: while it is off nothing
/// is counted or shown, and no tick reads the last input or the activity monitor (R-130).
///
/// An unlock and a return from idle are both a RETURN: the user is back. A return restarts the
/// schedule, and its reminder takes the place of one left open rather than joining it, so that
/// nobody comes back to two windows or is met by the periodic reminder a minute later (ADR
/// 0093). What idle is, is <see cref="IdleReturnDetector"/>'s to say, from the last input the
/// tick reads through <see cref="ILastInputSource"/>.
///
/// The unlock side is less trivial than it sounds. Windows can raise SessionUnlock twice for
/// a single unlock, so bursts are collapsed by a short debounce window. And if a reminder
/// from earlier is still on screen, a second window would be noise -- the existing one is
/// raised instead.
///
/// The periodic side is driven by ONE timer (see <see cref="IPeriodicTimer"/>), ticking at a
/// short fixed cadence rather than being armed for the interval, with
/// <see cref="IntervalSchedule"/> holding the deadline. That arrangement is what lets the
/// tooltip count down off the same tick, and what makes the reset-on-unlock requirement one
/// line instead of a timer torn down and rebuilt.
///
/// Both sources are also gated on what the user is in the middle of, through
/// <see cref="IActivityMonitor"/> and <see cref="SuppressionPolicy"/>. The two react
/// differently, and deliberately: a periodic reminder is POSTPONED, because there is a
/// deadline to push and a countdown to keep honest, while an unlock reminder is simply
/// SKIPPED -- the unlock also restarted the schedule, so a reminder is coming anyway, and a
/// one-shot retry beside the periodic one would be a second deadline to keep in step with
/// the first. The reminder of a return from idle is skipped for the same reason.
/// </summary>
public sealed class ReminderCoordinator : IDisposable
{
    public static readonly TimeSpan DefaultDebounce = TimeSpan.FromSeconds(2);

    /// <summary>
    /// How often the one timer ticks. One second is not the reminder interval -- it is the
    /// resolution of the countdown in the tray tooltip, which is what has to look alive.
    /// </summary>
    public static readonly TimeSpan DefaultTickInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// How often the activity monitor is re-read purely to keep the tooltip honest, when no
    /// reminder is due.
    ///
    /// It is not the tick interval, and that is the whole point. A read walks a few hundred
    /// registry keys -- about five milliseconds -- which is nothing every ten seconds and
    /// wasteful every one. Ten seconds is also faster than anyone can hover the tray icon
    /// after joining a call, which is the moment this exists for.
    /// </summary>
    public static readonly TimeSpan DefaultActivityRefresh = TimeSpan.FromSeconds(10);

    /// <summary>
    /// How often a copy that was started behind a lock asks whether the workstation is still
    /// locked, until an unlock or a lock is heard (R-123).
    ///
    /// Not the tick interval either. The question is a call into another process, 2 to 30
    /// milliseconds when measured on 2026-11-27, which is nothing every ten seconds and
    /// wasteful every one; and a copy that resumes ten seconds after an unlock nobody
    /// reported has lost nothing (ADR 0094).
    /// </summary>
    public static readonly TimeSpan DefaultLockedStartRefresh = TimeSpan.FromSeconds(10);

    private readonly ISessionMonitor _monitor;
    private readonly IReminderPresenter _presenter;
    private readonly IPeriodicTimer _timer;
    private readonly IActivityMonitor _activity;
    private readonly IntervalSchedule _schedule;
    private readonly IClock _clock;
    private readonly TimeSpan _debounce;
    private readonly TimeSpan _activityRefresh;
    private readonly IDecisionLog _log;

    /// <summary>Where the last input is read; <c>null</c> when idle is not measured at all.</summary>
    private readonly ILastInputSource? _input;

    private readonly IdleReturnDetector _idle = new();

    /// <summary>
    /// The system tick count of the last reading of <see cref="_input"/>, for a reading of the
    /// activity monitor that finds the user there to stamp the moment with; <c>null</c> before
    /// the first reading.
    /// </summary>
    private long? _inputNow;

    private DateTimeOffset? _lastShownAt;
    private DateTimeOffset? _lastActivityReadAt;

    /// <summary>
    /// When the idle reminder was last shown; <c>null</c> when none was since the last lock. A
    /// lock that follows within the debounce closes that reminder: the input that brought it
    /// was the one that locked the workstation (R-123).
    /// </summary>
    private DateTimeOffset? _idleShownAt;

    /// <summary>
    /// Whether a reminder was open or queued when the last tick ended. One that is gone at the
    /// next tick was closed in the second between the two, and when that tick also sees a
    /// return from idle, by the user who is back (R-124).
    /// </summary>
    private bool _showingAtLastTick;

    /// <summary>
    /// When the periodic reminder now due was first held back, and for what; <c>null</c> while
    /// nothing is held. Only for the log: one line when the hold starts or its reason changes,
    /// one with the total when the reminder finally appears (R-112).
    /// </summary>
    private DateTimeOffset? _heldSince;
    private ReminderSuppression _heldReason;

    /// <summary>
    /// Whether the copy was started behind a lock and has heard neither an unlock nor a lock
    /// since. While it is true the unlock is not taken on trust: the timer runs, and a tick
    /// asks the monitor again every <see cref="DefaultLockedStartRefresh"/> (R-123).
    /// </summary>
    private bool _startedLocked;

    /// <summary>
    /// When the monitor was last asked whether the workstation is locked; <c>null</c> once
    /// nothing asks any more.
    /// </summary>
    private DateTimeOffset? _lockAskedAt;

    private bool _started;
    private bool _disposed;

    /// <summary>
    /// A coordinator that hears no lock, unlock or tick until <see cref="Start"/>; an
    /// <see cref="ApplySettings"/> before it already restarts the countdown and starts the
    /// timer. It owns <paramref name="monitor"/> and <paramref name="timer"/>:
    /// <see cref="Dispose"/> disposes both.
    /// </summary>
    /// <param name="monitor">Raises the lock and the unlock.</param>
    /// <param name="presenter">Shows the reminder window.</param>
    /// <param name="timer">
    /// Ticks the schedule; the app's ticks every <see cref="DefaultTickInterval"/>.
    /// </param>
    /// <param name="settings">The settings to start with; normalized before they are kept.</param>
    /// <param name="activity">
    /// What the user is in the middle of; <c>null</c> sees nothing, ever.
    /// </param>
    /// <param name="clock">The time; <c>null</c> is the system clock.</param>
    /// <param name="debounce">
    /// How soon after a reminder was shown an unlock shows none, which collapses the two
    /// unlock events Windows can raise for one unlock; <c>null</c> is
    /// <see cref="DefaultDebounce"/>.
    /// </param>
    /// <param name="activityRefresh">
    /// How often the activity monitor is read on ticks when no reminder is due; <c>null</c> is
    /// <see cref="DefaultActivityRefresh"/>.
    /// </param>
    /// <param name="log">
    /// Where each decision is written, one line each (R-112); <c>null</c> keeps none.
    /// </param>
    /// <param name="input">
    /// When the keyboard or the mouse was last used, read on every tick (R-125); <c>null</c>
    /// never sees a return from idle, and the timer then runs for the countdown alone.
    /// </param>
    public ReminderCoordinator(
        ISessionMonitor monitor,
        IReminderPresenter presenter,
        IPeriodicTimer timer,
        ReminderSettings settings,
        IActivityMonitor? activity = null,
        IClock? clock = null,
        TimeSpan? debounce = null,
        TimeSpan? activityRefresh = null,
        IDecisionLog? log = null,
        ILastInputSource? input = null)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        ArgumentNullException.ThrowIfNull(presenter);
        ArgumentNullException.ThrowIfNull(timer);
        ArgumentNullException.ThrowIfNull(settings);

        _monitor = monitor;
        _presenter = presenter;
        _timer = timer;
        _activity = activity ?? IdleActivityMonitor.Instance;
        _clock = clock ?? SystemClock.Instance;
        _debounce = debounce ?? DefaultDebounce;
        _activityRefresh = activityRefresh ?? DefaultActivityRefresh;
        _log = log ?? NullDecisionLog.Instance;
        _input = input;
        _schedule = new IntervalSchedule(settings);
    }

    /// <summary>
    /// Raised whenever the time to the next reminder may have changed -- on every tick but
    /// those of a start behind a lock that find it still locked, and on anything that restarts
    /// or stops the countdown. The App turns it into the tray
    /// tooltip; it carries no text, because the coordinator has no opinion on wording.
    /// </summary>
    public event EventHandler? CountdownChanged;

    /// <summary>The settings currently in force. The dialog is seeded from this.</summary>
    public ReminderSettings Settings => _schedule.Settings;

    /// <summary>
    /// Time until the next periodic reminder, or null when there is no countdown -- the
    /// periodic reminder is off, or the workstation is locked.
    /// </summary>
    public TimeSpan? Remaining => _schedule.Remaining(_clock.UtcNow);

    /// <summary>
    /// Why reminders are paused right now, or None. It is what the last reading of the
    /// activity monitor said, which is NOT the same as "a reminder was held back a moment
    /// ago": it is kept current between reminders too, every
    /// <see cref="DefaultActivityRefresh"/>, so that hovering the tray icon during a call
    /// says so instead of counting down to a reminder that is not going to arrive.
    ///
    /// That refresh is the difference between a feature the user can see working and one
    /// they have to wait half an hour to catch in the act.
    /// </summary>
    public ReminderSuppression Suppression { get; private set; }

    /// <summary>
    /// Subscribes to and starts the session monitor, subscribes to the timer, and starts the
    /// countdown and the measuring of idle, which raises <see cref="CountdownChanged"/>. When
    /// the monitor says the workstation is locked, neither starts: the start is as a lock that
    /// has just arrived, the unlock starts both, and until it is heard the timer ticks to ask
    /// whether the workstation is still locked (R-123). Calling it again does nothing;
    /// calling it after <see cref="Dispose"/> throws <see cref="ObjectDisposedException"/>.
    /// </summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_started)
        {
            return;
        }

        _monitor.Unlocked += OnUnlocked;
        _monitor.Locked += OnLocked;
        _monitor.Start();

        _timer.Tick += OnTick;

        // Windows starts the Run entries of a session it signed in and locked by itself, as
        // after a restart for an update, and no lock event comes for a lock that was there
        // first. Without this the countdown would run, and reminders open, behind it. Asked
        // after the monitor is started, so that an unlock between the two is still heard. An
        // answer that cannot tell is not a lock: the copy starts as it always did.
        if (_monitor.LockState == SessionLockState.Locked)
        {
            _schedule.Suspend();
            _startedLocked = true;
            _lockAskedAt = _clock.UtcNow;
            _log.Write(DecisionLog.StartedLocked);
        }

        // The countdown starts with the app, which on a machine that launches this from the
        // Run key is as soon after boot as the requirement can mean. Behind a lock nothing is
        // counted and nothing is read: Restart sets no deadline while suspended, and the
        // measuring of idle starts at the unlock.
        _schedule.Restart(_clock.UtcNow);

        if (!_schedule.IsSuspended)
        {
            ResetIdle();
        }

        SyncTimer();

        _started = true;
        CountdownChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Takes settings edited in the dialog, or the ones in force with the switch for all
    /// reminders flipped from the tray menu (R-131). The countdown restarts from zero rather than
    /// keeping the time already elapsed: changing 30 minutes to 10 while 25 remain would
    /// otherwise either fire at once or leave the tooltip showing a number the new setting
    /// cannot explain. The measuring of idle starts anew as well: whoever saved is there. With
    /// the switch for all reminders off nothing is counted or measured, and a reminder that is
    /// open or queued is closed (R-130). Throws <see cref="ObjectDisposedException"/> after
    /// <see cref="Dispose"/>.
    /// </summary>
    /// <param name="settings">The settings to apply; normalized before they are kept.</param>
    public void ApplySettings(ReminderSettings settings)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(settings);

        _schedule.Apply(settings, _clock.UtcNow);

        // A reminder held back under the old settings is let go of along with them: the new
        // interval starts from zero, so the postponement it was waiting on no longer exists.
        // The read stamp goes with it, so that switching a pause ON is reflected in the
        // tooltip on the next tick rather than up to a refresh interval later.
        Suppression = ReminderSuppression.None;
        _lastActivityReadAt = null;
        ClearHold();

        // The stretch is not carried over a save. With the periodic and the idle reminder both
        // off nothing was read, perhaps for hours, and switching one back on must not make the
        // next key press a return from that silence.
        ResetIdle();

        SyncTimer();
        CountdownChanged?.Invoke(this, EventArgs.Empty);
        _log.Write(DecisionLog.SettingsApplied(Settings));

        // Whoever switches everything off wants quiet now: a reminder on screen goes, and one
        // still waiting out its show delay would otherwise open half a second after the click.
        // Only this switch does it. A reminder's own switch says what will appear, not what
        // becomes of the window that is there (R-130, ADR 0103).
        if (!Settings.RemindersEnabled && _presenter.IsShowing)
        {
            _presenter.Close();

            // Closed here, not by the input of someone coming back (R-124).
            _showingAtLastTick = false;
            _log.Write(DecisionLog.ClosedAllOff());
        }
    }

    /// <summary>
    /// Hands the monitor's <see cref="ISessionMonitor.Unlocked"/> to <see cref="HandleUnlock"/>.
    /// </summary>
    /// <param name="sender">The session monitor; not read.</param>
    /// <param name="e">Empty; not read.</param>
    private void OnUnlocked(object? sender, EventArgs e) => HandleUnlock();

    /// <summary>
    /// Hands the monitor's <see cref="ISessionMonitor.Locked"/> to <see cref="HandleLock"/>.
    /// </summary>
    /// <param name="sender">The session monitor; not read.</param>
    /// <param name="e">Empty; not read.</param>
    private void OnLocked(object? sender, EventArgs e) => HandleLock();

    /// <summary>
    /// Hands the timer's <see cref="IPeriodicTimer.Tick"/> to <see cref="HandleTick"/>.
    /// </summary>
    /// <param name="sender">The timer; not read.</param>
    /// <param name="e">Empty; not read.</param>
    private void OnTick(object? sender, EventArgs e) => HandleTick();

    /// <summary>
    /// What an unlock does. The countdown restarts in full first, and the measuring of idle
    /// starts anew, an unlock never being a return from idle (R-123). Then, with the unlock
    /// reminder switched on, the unlock reminder is shown as <see cref="ShowReturnReminder"/>
    /// shows the reminder of any return.
    /// </summary>
    internal void HandleUnlock()
    {
        ResumeFromLock(DecisionLog.Unlocked);

        // The unlock reminder's own switch, and it sits HERE: after the schedule has been
        // restarted, because that belongs to the periodic reminder, and before anything to
        // do with windows, because everything from this line down IS the unlock reminder.
        // That includes a window left open from before the lock, and it includes the
        // activity read -- a reminder that is not going to appear has no reason to walk the
        // registry to find out whether it would have been held back. The switch for all
        // reminders stops it at the same place, under a line of its own: the unlock reminder's
        // switch may well be on, and the log has to say which of the two it was (R-130).
        if (!Settings.UnlockActive)
        {
            _log.Write(Settings.RemindersEnabled
                ? DecisionLog.SkippedOff(ReminderKind.Unlock)
                : DecisionLog.SkippedAllOff());
            return;
        }

        ShowReturnReminder(ReminderKind.Unlock, Settings.UnlockMessage);
    }

    /// <summary>
    /// What a return from idle does: the first input after the idle minutes of the settings,
    /// seen by a tick (R-121, R-122). The countdown restarts in full, as on an unlock, whether
    /// the idle reminder is on or off. Then, with it switched on, the idle reminder is shown as
    /// <see cref="ShowReturnReminder"/> shows the reminder of any return.
    /// </summary>
    /// <param name="idle">How long the user was away, for the log.</param>
    /// <param name="openOneJustClosed">
    /// Whether a reminder that was open at the previous tick is gone at this one: closed by
    /// the input that is the return, it has served it, and no other is shown (R-124).
    /// </param>
    internal void HandleIdleReturn(TimeSpan idle, bool openOneJustClosed)
    {
        // The same order as an unlock, for the same reason: the restart belongs to the
        // periodic reminder and happens whatever becomes of the window. Nothing restarts
        // while the periodic reminder is off; Restart sees to that.
        _schedule.Restart(_clock.UtcNow);
        _log.Write(DecisionLog.BackFromIdle(idle));

        // A hold can still be running here, when the retry gap is longer than the idle
        // minutes: it belonged to the countdown that has just been replaced.
        Suppression = ReminderSuppression.None;
        ClearHold();

        if (!Settings.IdleEnabled)
        {
            _log.Write(DecisionLog.SkippedOff(ReminderKind.Idle));
            return;
        }

        ShowReturnReminder(ReminderKind.Idle, Settings.IdleMessage, openOneJustClosed);
    }

    /// <summary>
    /// What the end of a lock does before any window is thought of, whether the unlock was
    /// heard or the workstation was found unlocked: the countdown gets a whole interval, the
    /// measuring of idle starts anew, a reminder that was being held back is forgotten, the
    /// timer is put right and <see cref="CountdownChanged"/> is raised.
    /// </summary>
    /// <param name="line">
    /// The line for the log: <see cref="DecisionLog.Unlocked"/> for an unlock that was heard,
    /// <see cref="DecisionLog.FoundUnlocked"/> for one that was found.
    /// </param>
    private void ResumeFromLock(string line)
    {
        // Heard or found, the lock of a start behind one is over: nothing asks any more.
        _startedLocked = false;
        _lockAskedAt = null;

        // The countdown restarts on EVERY unlock, before anything decides whether a window
        // appears. The debounce and the already-showing check are about windows, not about
        // the schedule, and letting either of them skip this would leave a deadline set
        // before a lock that may have lasted hours.
        _schedule.Resume(_clock.UtcNow);
        _log.Write(line);

        // Nothing was read behind the lock, and whatever stretch was running before it is the
        // unlock reminder's business now, not the idle one's: the measuring starts here, and
        // the keys pressed at the lock screen are not reported by the first tick.
        ResetIdle();

        // Cleared here rather than by the callers, because every path from here has just been
        // given a whole fresh interval: whatever was being waited on is gone. It is set again
        // by the unlock reminder if the user is busy.
        Suppression = ReminderSuppression.None;
        ClearHold();

        SyncTimer();
        CountdownChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// What a tick behind a lock does, and it does it only for a start behind a lock that has
    /// heard neither an unlock nor a lock since: every <see cref="DefaultLockedStartRefresh"/>
    /// it asks the monitor what the session is, and when the answer is
    /// <see cref="SessionLockState.Unlocked"/> it resumes as an unlock does, without the unlock
    /// reminder; an answer that cannot tell changes nothing (R-123). After a lock that was
    /// heard it does nothing.
    /// </summary>
    private void AskAfterLockedStart()
    {
        if (!_startedLocked)
        {
            return;
        }

        var now = _clock.UtcNow;

        if (_lockAskedAt is { } asked && IsWithin(now, asked, DefaultLockedStartRefresh))
        {
            return;
        }

        _lockAskedAt = now;

        // Only a plain "unlocked" ends the wait. An answer that cannot tell is not one: of the
        // hundreds of questions of a long lock a single failed call would otherwise start the
        // countdown and the reading of input behind the lock, the fault the wait exists for.
        if (_monitor.LockState != SessionLockState.Unlocked)
        {
            return;
        }

        // No unlock was heard for this lock, and it is over. Windows reports no unlock at a
        // sign-in, and what it reports for a copy started there was not measured, so the copy
        // does not wait for an event that may not come. No reminder: when the workstation was
        // unlocked is not known, only that it was within the last refresh, and an unlock that
        // is still on its way brings its own.
        ResumeFromLock(DecisionLog.FoundUnlocked);
    }

    /// <summary>
    /// Shows the reminder of a return, an unlock or a return from idle, once its own switch
    /// has been found on. Within the debounce of the last reminder shown nothing new appears,
    /// and a window that is open is raised with its text. Otherwise, unless what the user is in
    /// the middle of holds the reminder back, it is shown, in place of a reminder left open
    /// when there is one: two are never on screen (R-124). A return whose own input closed the
    /// open reminder shows nothing: that reminder was read by the user who is back.
    /// </summary>
    /// <param name="kind">Which reminder: the unlock or the idle one.</param>
    /// <param name="message">What it says.</param>
    /// <param name="openOneJustClosed">
    /// Whether the input that is the return closed a reminder that was open; never the case
    /// for an unlock, before which nothing can be closed.
    /// </param>
    private void ShowReturnReminder(ReminderKind kind, string message, bool openOneJustClosed = false)
    {
        var now = _clock.UtcNow;

        // First, because it is what collapses the two unlock events Windows can raise for one
        // unlock: the second finds the window the first one queued, and must neither close it
        // nor queue another. The window is raised as it is, with the text it has.
        if (_lastShownAt is { } last && IsWithin(now, last, _debounce))
        {
            if (_presenter.IsShowing)
            {
                _presenter.BringToFront();
                _log.Write(DecisionLog.BroughtToFront(kind));
            }
            else
            {
                _log.Write(DecisionLog.SkippedRecent(kind, now - last));
            }

            return;
        }

        // The first key of someone who is back can be the Esc that closes the reminder left
        // open, and the first click the one on its Close button. That reminder has met them;
        // the return's own, a second later, would be the second window in a row that a return
        // is meant to spare them. Before the pauses: nothing is going to appear, so there is
        // nothing to ask the registry about.
        if (openOneJustClosed)
        {
            _log.Write(DecisionLog.SkippedJustClosed(kind));
            return;
        }

        // Asked after the cheap check, because this is the one that reads the registry, and
        // BEFORE a window left open is touched. You can lock the workstation with a call still
        // running -- the meeting carries on without you -- and without this the reminder would
        // land on top of it the moment you came back; closing the open window first would
        // leave the call with none, or with a new one taking the focus.
        if (Evaluate() is var reason and not ReminderSuppression.None)
        {
            _log.Write(DecisionLog.Skipped(kind, reason));

            // Skipped, not postponed. With the periodic reminder off there is no countdown,
            // so nothing is held back: a reason kept here would stay in the tooltip for a
            // reminder that is not coming.
            if (!_schedule.IsCountingDown)
            {
                Suppression = ReminderSuppression.None;
            }

            // The reason changed, so the tooltip has something new to say.
            CountdownChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        _lastShownAt = now;

        if (kind == ReminderKind.Idle)
        {
            _idleShownAt = now;
        }

        // Whichever reminder is open -- most often the periodic one, which fell due over an
        // empty chair -- goes, and this one takes its place: the user who is back reads what
        // the return has to say, in one window (ADR 0093).
        if (_presenter.IsShowing)
        {
            _presenter.Close();
            _presenter.Show(message);
            _log.Write(DecisionLog.ShownInPlace(kind, message));
        }
        else
        {
            _presenter.Show(message);
            _log.Write(DecisionLog.ReminderShown(kind, message));
        }
    }

    /// <summary>
    /// What a lock does: the countdown is suspended and the timer stopped until the unlock.
    /// Nothing is shown on a lock, and an idle reminder shown within the debounce before it is
    /// closed: the input that brought it was the one that locked the workstation (R-123). A
    /// lock heard after a start behind a lock writes no line: it is the lock of that start.
    /// </summary>
    internal void HandleLock()
    {
        _schedule.Suspend();

        // A lock heard while a start behind a lock still waits is that same lock: it landed
        // while the copy was starting, or Windows reported it late. It has its line. And a
        // lock that is heard will have its unlock heard, so the asking ends here, and
        // SyncTimer below stops the timer that ran for it.
        if (_startedLocked)
        {
            _startedLocked = false;
            _lockAskedAt = null;
        }
        else
        {
            _log.Write(DecisionLog.Locked);
        }

        // A tick can see the Win+L, or the mouse move that ends a screen saver into a lock,
        // before the lock arrives. After a long read without input that is a return on the
        // tick count, and its reminder would wait behind the lock screen for an unlock that
        // may have no reminder of its own to replace it with. It was shown to nobody, so it
        // does not hold the unlock reminder to the debounce either.
        if (_idleShownAt is { } idleShownAt
            && IsWithin(_clock.UtcNow, idleShownAt, _debounce)
            && _presenter.IsShowing)
        {
            _presenter.Close();
            _lastShownAt = null;
            _log.Write(DecisionLog.ClosedAtLock());
        }

        // No tick runs behind a lock, so what the last one saw of the window says nothing
        // about the first one after the unlock.
        _idleShownAt = null;
        _showingAtLastTick = false;

        // Nothing is read behind a lock -- the timer is stopped -- so the stamp is cleared to
        // make the first tick after the unlock take a fresh reading rather than trust one
        // from before the lock.
        Suppression = ReminderSuppression.None;
        _lastActivityReadAt = null;
        ClearHold();
        SyncTimer();
        CountdownChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// What a tick does. Behind a lock it reads and shows nothing, and after a start behind
    /// one it asks whether the workstation is still locked (<see cref="AskAfterLockedStart"/>,
    /// R-123). With all reminders switched off it does nothing at all (R-130). Otherwise the
    /// last input is read first: one that ends a stretch of the idle
    /// minutes or more is a return from idle, and that is all the tick then does
    /// (<see cref="HandleIdleReturn"/>). Otherwise, once the deadline has passed, the periodic
    /// reminder is shown, or the one already open is raised; if what the user is in the middle
    /// of holds it back, it is postponed by the retry gap instead. On any other tick, <see cref="Suppression"/> is
    /// refreshed when the last reading is older than the refresh interval, and a tick that
    /// finds the clock moved back, the countdown started over by it, writes that to the log.
    /// Either way <see cref="CountdownChanged"/> is raised.
    /// </summary>
    internal void HandleTick()
    {
        // Behind a lock nothing is read and nothing is shown, and what the lock left for the
        // first tick after the unlock stays as it left it. After a lock that was heard the
        // timer is stopped, so no tick is expected at all; after a start behind a lock it
        // runs, for the one question asked here.
        if (_schedule.IsSuspended)
        {
            AskAfterLockedStart();
            return;
        }

        // The timer is stopped while all reminders are off, so this tick is not expected
        // either. One that comes all the same measures nothing: idle is not measured while the
        // switch is off, so there is no return for it to find (R-130).
        if (!Settings.RemindersEnabled)
        {
            return;
        }

        // Looked at before the tick does anything to the window, and kept for the next tick
        // after it has: a reminder that was there a second ago and is not now was closed by
        // whoever is at the keyboard.
        var openOneJustClosed = _showingAtLastTick && !_presenter.IsShowing;

        RunTick(openOneJustClosed);

        _showingAtLastTick = _presenter.IsShowing;
    }

    /// <summary>The work of a tick, as <see cref="HandleTick"/> describes it.</summary>
    /// <param name="openOneJustClosed">
    /// Whether a reminder open at the previous tick is gone at this one, which a return from
    /// idle seen by this tick needs to know (R-124).
    /// </param>
    private void RunTick(bool openOneJustClosed)
    {
        var now = _clock.UtcNow;

        // Before the deadline is looked at: a return restarts the countdown, so a reminder due
        // on this same tick is not shown beside the return's (R-125).
        if (ObserveInput() is { } stretch && stretch >= Settings.IdleThreshold)
        {
            HandleIdleReturn(stretch, openOneJustClosed);
            CountdownChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (_schedule.TryConsumeDue(now))
        {
            // The activity monitor is asked HERE and nowhere else on the tick path: once per
            // elapsed interval, and once per retry while a reminder is held back. Asking on
            // every tick would read the registry once a second to answer a question that only
            // matters in the instant a window would otherwise open.
            if (Evaluate() is var reason and not ReminderSuppression.None)
            {
                // TryConsumeDue re-armed a whole interval as it said yes; this overwrites it
                // with the much shorter retry gap, so the next look comes in seconds rather
                // than in half an hour.
                _schedule.Postpone(now, Settings.RetryInterval);

                // One line when the hold starts and one per change of reason, not one per
                // retry: a long call would otherwise write the same line every 20 seconds.
                if (_heldSince is null || reason != _heldReason)
                {
                    _log.Write(DecisionLog.HeldBack(reason, Settings.RetryInterval));
                }

                _heldSince ??= now;
                _heldReason = reason;

                CountdownChanged?.Invoke(this, EventArgs.Empty);
                return;
            }

            // The deadline is spent whether or not a window actually appears. A reminder
            // already on screen means the moment has been served; re-arming anyway is what
            // keeps a due deadline from firing again on the very next tick. It is raised
            // with whatever it already says -- possibly the unlock message -- rather than
            // having its text swapped under the user's eyes.
            _lastShownAt = now;

            if (_presenter.IsShowing)
            {
                _presenter.BringToFront();
                _log.Write(_heldSince is { } heldSinceRaise
                    ? DecisionLog.BroughtToFrontAfterHold(now - heldSinceRaise)
                    : DecisionLog.BroughtToFront(ReminderKind.Periodic));
            }
            else
            {
                _presenter.Show(Settings.PeriodicMessage);
                _log.Write(_heldSince is { } heldSince
                    ? DecisionLog.ShownAfterHold(now - heldSince, Settings.PeriodicMessage)
                    : DecisionLog.ReminderShown(ReminderKind.Periodic, Settings.PeriodicMessage));
            }

            ClearHold();
        }
        else
        {
            // A clock moved back restarted the countdown inside TryConsumeDue (R-025): the
            // postponement that was running is over, so the hold the log tracks is too. The
            // restart gets a line of its own: the next reminder comes a whole interval after
            // this tick, and nothing else in the log would say why (R-112).
            if (_schedule.JumpRestartedCountdown)
            {
                ClearHold();
                _log.Write(DecisionLog.ClockMovedBack());
            }

            RefreshSuppression(now);
        }

        CountdownChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Forgets a hold the log was tracking: the reminder appeared, or the countdown it belonged
    /// to was restarted or suspended.
    /// </summary>
    private void ClearHold()
    {
        _heldSince = null;
        _heldReason = ReminderSuppression.None;
    }

    /// <summary>
    /// Reads the activity monitor and records why a reminder may not appear, so the tooltip
    /// can say so. Nothing is read when both switches are off: an answer nobody would look at
    /// is not worth a walk through the registry. A reading that gives a reason also tells the
    /// idle detector that the user is there, though nothing is typed (R-120).
    /// </summary>
    /// <returns>
    /// Why a reminder may not appear now, as also kept in <see cref="Suppression"/>;
    /// <see cref="ReminderSuppression.None"/> when it may, or when both pauses are off.
    /// </returns>
    private ReminderSuppression Evaluate()
    {
        if (!Settings.PausesForAnything)
        {
            return Suppression = ReminderSuppression.None;
        }

        _lastActivityReadAt = _clock.UtcNow;
        Suppression = SuppressionPolicy.Evaluate(Settings, _activity.Read());

        // A call or a film is the user being there. The moment is the tick count of this
        // tick's reading of the last input, the clock the detector measures on.
        if (Suppression != ReminderSuppression.None && _inputNow is { } present)
        {
            _idle.MarkPresent(present);
        }

        return Suppression;
    }

    /// <summary>
    /// Reads the last input, once, and asks the detector whether it is a new one.
    /// </summary>
    /// <returns>
    /// The stretch a new input ended, however short; <c>null</c> when there was no new input,
    /// or when no input source was given.
    /// </returns>
    private TimeSpan? ObserveInput()
    {
        if (_input is null)
        {
            return null;
        }

        var reading = _input.Read();
        _inputNow = reading.NowMilliseconds;
        return _idle.Observe(reading);
    }

    /// <summary>
    /// Starts the measuring of idle anew from this moment: at the start, at an unlock and at a
    /// save of the settings. Does nothing when no input source was given.
    /// </summary>
    private void ResetIdle()
    {
        if (_input is null)
        {
            return;
        }

        var reading = _input.Read();
        _inputNow = reading.NowMilliseconds;
        _idle.Reset(reading);
    }

    /// <summary>
    /// Keeps <see cref="Suppression"/> current on ticks where nothing is due, so that the
    /// tooltip tells the truth while a call is in progress rather than only in the minute
    /// after a reminder was held back.
    ///
    /// Rate-limited to <see cref="DefaultActivityRefresh"/> rather than run on every tick.
    /// The read is cheap but not free, and a tray application that walks the registry once a
    /// second forever has stopped being unobtrusive.
    ///
    /// With no countdown running -- the periodic reminder off, the timer ticking for the idle
    /// reminder alone -- the reading is still taken, for the idle detector, and
    /// <see cref="Suppression"/> stays None: nothing is held back, so the tooltip has no reason
    /// to give (R-034).
    /// </summary>
    /// <param name="now">The current time, compared with the time of the last reading.</param>
    private void RefreshSuppression(DateTimeOffset now)
    {
        if (!Settings.PausesForAnything)
        {
            Suppression = ReminderSuppression.None;
            return;
        }

        if (_lastActivityReadAt is { } last && IsWithin(now, last, _activityRefresh))
        {
            return;
        }

        Evaluate();

        if (!_schedule.IsCountingDown)
        {
            Suppression = ReminderSuppression.None;
        }
    }

    /// <summary>
    /// Whether something stamped at <paramref name="stamp"/> happened less than
    /// <paramref name="window"/> ago. A stamp ahead of the clock is not recent: the clock was
    /// moved back since, and how long ago the stamp was taken is no longer known, so it is
    /// treated as stale rather than as fresh until the clock catches up with it (R-011, R-034).
    /// </summary>
    /// <param name="now">The current time.</param>
    /// <param name="stamp">When the thing happened, on the clock as it was then.</param>
    /// <param name="window">How long counts as recent; positive.</param>
    /// <returns>
    /// <c>true</c> when <paramref name="stamp"/> is at or before <paramref name="now"/> and
    /// less than <paramref name="window"/> before it.
    /// </returns>
    private static bool IsWithin(DateTimeOffset now, DateTimeOffset stamp, TimeSpan window)
        => stamp <= now && now - stamp < window;

    /// <summary>
    /// The timer runs only while there is something to count or to watch for: the countdown,
    /// or, with the idle reminder on, the next input (R-125). With both off, all reminders
    /// switched off (R-130), or the workstation locked, a tick would have nothing to decide and
    /// nothing to redraw. The one exception is a start behind a lock, whatever the switches: its
    /// ticks ask whether the workstation is still locked, until an unlock or a lock is heard
    /// (R-123).
    /// </summary>
    private void SyncTimer()
    {
        var watchesForIdle = _input is not null && Settings.IdleActive && !_schedule.IsSuspended;

        if (_schedule.IsCountingDown || watchesForIdle || _startedLocked)
        {
            _timer.Start();
        }
        else
        {
            _timer.Stop();
        }
    }

    /// <summary>
    /// Unsubscribes, stops and disposes the timer, and disposes the session monitor. The
    /// presenter and the activity monitor are not disposed. Calling it again does nothing.
    /// </summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        if (_started)
        {
            _monitor.Unlocked -= OnUnlocked;
            _monitor.Locked -= OnLocked;
            _timer.Tick -= OnTick;
        }

        _timer.Stop();
        _timer.Dispose();
        _monitor.Dispose();
        _disposed = true;
    }
}
