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

using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using MindfulnessReminder.Core;
using WinFormsApplication = System.Windows.Forms.Application;
using MessageBox = System.Windows.MessageBox;
using WpfApplication = System.Windows.Application;

namespace MindfulnessReminder.App;

/// <summary>
/// Composition root. There is no main window: the app lives in the tray, which is why
/// ShutdownMode is OnExplicitShutdown -- otherwise closing the reminder would quit.
/// </summary>
public partial class App : WpfApplication
{
    /// <summary>Per-session, so a second desktop session gets its own instance.</summary>
    private const string SingleInstanceMutexName = @"Local\MindfulnessReminder.SingleInstance";

    /// <summary>Name of the value under the Run key; also what Task Manager displays.</summary>
    private const string AutoStartValueName = "MindfulnessReminder";

    private Mutex? _singleInstanceMutex;
    private TrayIconHost? _tray;
    private ReminderCoordinator? _coordinator;
    private ISettingsStore? _settingsStore;
    private SettingsWindow? _settingsWindow;
    private AboutWindow? _aboutWindow;

    /// <summary>
    /// The tooltip text last written to the tray. The countdown ticks every second but only
    /// changes once a minute, and every write is a Shell_NotifyIcon call, so the string is
    /// compared before it is set.
    /// </summary>
    private string? _tooltip;

    /// <summary>
    /// 1 once <see cref="ReportCrash"/> has started. The dialog it shows pumps messages, so a
    /// second error can arrive while it is up; the first one is the one that ends the process.
    /// </summary>
    private int _crashReported;

    /// <summary>
    /// The decision log of the tray copy, in <c>Logs</c> beside the executable (R-110); <c>null</c>
    /// in <c>--preview</c> and <c>--detect</c> and in a second copy. Disposed last, in <see cref="OnExit"/>.
    /// </summary>
    private DecisionLogFile? _logFile;

    /// <summary>The log's <c>Process</c> logger: the start, the exit and the crashes (R-111, R-114, R-115).</summary>
    private IDecisionLog? _processLog;

    /// <summary>The log's <c>Settings</c> logger, for the store and a Save (R-113, R-046).</summary>
    private IDecisionLog? _settingsLog;

    /// <summary>Runs from the start of <see cref="OnStartup"/>, for the exit line (R-115).</summary>
    private readonly Stopwatch _uptime = new();

    /// <summary>
    /// Runs <c>--preview</c> or <c>--detect</c> when one is given; each quits when it is done.
    /// Otherwise claims the single-instance mutex, so that a second copy quits at once, and
    /// starts the tray icon, the reminders and, on the very first run, auto-start.
    /// </summary>
    /// <param name="e">The command line, in <see cref="StartupEventArgs.Args"/>.</param>
    protected override void OnStartup(StartupEventArgs e)
    {
        _uptime.Start();
        base.OnStartup(e);

        if (PreviewMessage(e.Args) is { } previewMessage)
        {
            ShowPreview(previewMessage);
            return;
        }

        if (DetectDuration(e.Args) is { } duration)
        {
            ShowDetection(duration);
            return;
        }

        _singleInstanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out var isFirstInstance);
        if (!isFirstInstance)
        {
            // Windows can hand us a second launch (Run key plus a manual start); the one
            // already in the tray owns the session.
            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
            Shutdown();
            return;
        }

        // Only the tray copy is worth bringing back: Windows starts it again, with --restarted,
        // after a crash or a hang once it has run for a minute (R-100, ADR 0072).
        var registration = ApplicationRestart.ShouldRegister(e.Args) ? RestartRegistration.Register() : 0;

        // The log exists from here on: --preview and --detect returned above and write nothing,
        // and a second copy has quit (R-110). Its first line says what this copy is, what
        // Windows will do for it and where the log is.
        _logFile = LogSetup.Open(AppContext.BaseDirectory, LocalApplicationData());
        _processLog = _logFile.For(LogSetup.ProcessLogger);
        _settingsLog = _logFile.For(LogSetup.SettingsLogger);
        _processLog.Write(DecisionLog.Started(
            VersionInfo.Banner,
            RuntimeInformation.FrameworkDescription,
            e.Args,
            registration,
            _logFile.Folder,
            _logFile.FellBack));

        DispatcherUnhandledException += OnDispatcherUnhandledException;

        // An exception on another thread reaches neither the dispatcher nor the crash dialog,
        // and the runtime ends the process after this handler: the log is the one place that
        // keeps it with its stack, besides the Windows Application log (R-114).
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

        // The tray menu is Windows Forms, whose window procedure catches an error in a menu
        // action and would show its own dialog; this sends it to the same one as the rest.
        WinFormsApplication.ThreadException += (_, e) => ReportCrash(e.Exception);

        // Both stacks share one process-wide DPI mode, PerMonitorV2, and it is not set here:
        // app.manifest declares it, so it is in force before any code runs (R-077, ADR 0086).
        // A call here has no effect: measured on 2026-11-13, the process stayed system-aware
        // with one, WPF having declared a mode of its own by the time this method runs.

        // NotifyIcon menu is a Windows Forms control and renders unthemed without this.
        WinFormsApplication.EnableVisualStyles();

        var registry = new WindowsRegistryStore();
        var autoStart = new RegistryAutoStartManager(registry, AutoStartValueName, ResolveExecutablePath());

        _settingsStore = new RegistrySettingsStore(registry, _settingsLog);

        // The coordinator, which holds the settings in force, is made further down. Until it is,
        // there is no switch to be off; the menu asks again each time it opens.
        _tray = new TrayIconHost(autoStart, () => _coordinator?.Settings.RemindersEnabled ?? true);
        _tray.RemindersToggleRequested += (_, _) => ToggleReminders();
        _tray.ExitRequested += (_, _) => Shutdown();
        _tray.SettingsRequested += (_, _) => ShowSettings();
        _tray.AboutRequested += (_, _) => ShowAbout();

        _coordinator = new ReminderCoordinator(
            new SystemEventsSessionMonitor(Dispatcher),
            new WpfReminderPresenter(Dispatcher),
            new DispatcherPeriodicTimer(Dispatcher, ReminderCoordinator.DefaultTickInterval),
            _settingsStore.Load(),
            new WindowsActivityMonitor(),
            log: _logFile.For(LogSetup.CoordinatorLogger),
            input: new WindowsLastInputSource());
        _coordinator.CountdownChanged += (_, _) => UpdateTooltip();
        _coordinator.Start();

        if (new StartupRegistrar(registry, autoStart, _logFile.For(LogSetup.AutoStartLogger)).EnsureRegisteredOnFirstRun())
        {
            _tray.ShowBalloon(
                VersionInfo.Name,
                "Running in the tray. It now starts with Windows -- untick that in the tray menu to stop it.");
        }

        if (ApplicationRestart.IsRestart(e.Args))
        {
            // Windows restarts a registered copy after a hang or an installer too, not only
            // after a crash, so the balloon says who restarted it and names the log only as
            // the place an error would be (R-102).
            _tray.ShowBalloon(
                VersionInfo.Name,
                "Restarted by Windows. If an error caused it, the details are in the Windows Application log.");
        }
    }

    /// <summary>
    /// Finds the message <c>--preview</c> should show. The switch shows the reminder once and
    /// quits, so the window can be checked without locking the machine: no tray icon, no
    /// registry access, no session hook. An optional argument after it is the message, so a
    /// text can be tried against the window before it is saved, which is the only way to see
    /// what the length cap looks like without the registry being involved; without one it
    /// shows the default text. Core says whether the switch was given and picks the text among
    /// the arguments (<see cref="CommandLineSwitches.TryGetPreviewText"/>, never one of the
    /// application's own switches); the text goes through the same normalization the saved
    /// setting does, so the preview shows what the app would actually show, and an empty or
    /// missing one is the default message.
    /// </summary>
    /// <param name="args">The command-line arguments, without the program's name.</param>
    /// <returns>The message, or <c>null</c> when the switch was not given.</returns>
    private static string? PreviewMessage(string[] args)
        => CommandLineSwitches.TryGetPreviewText(args, out var text)
            ? ReminderSettings.NormalizeMessage(text)
            : null;

    /// <summary>Shows the reminder window, and quits when it is closed.</summary>
    /// <param name="message">What the window says, already normalized.</param>
    private void ShowPreview(string message)
    {
        var window = new BreakWindow(message);
        window.Closed += (_, _) => Shutdown();
        window.Show();
    }

    /// <summary>
    /// Finds how long <c>--detect</c> should watch for. The switch reports what the activity
    /// monitor can see and quits. The two pause settings cannot be exercised without a real
    /// call or a real game, so this is the only way to tell a signal that is not arriving from
    /// a setting that is switched off.
    ///
    /// It takes an optional number of seconds to watch for. That is not a convenience: a
    /// single reading taken as the switch runs is no use for the full-screen check, because
    /// getting to a terminal to run it means leaving full screen and destroying the state
    /// being measured. With a duration you start it, go and do the thing, and read the
    /// timeline when you come back.
    ///
    /// The reading of the arguments is Core's
    /// (<see cref="CommandLineSwitches.TryGetDetectDuration"/>): the two forms of the switch,
    /// the fallback to a single reading and the ten-minute cap.
    /// </summary>
    /// <param name="args">The command-line arguments, without the program's name.</param>
    /// <returns>
    /// The duration, at most <see cref="CommandLineSwitches.MaxDetectDuration"/>; zero for the
    /// one-shot reading; <c>null</c> when the switch was not given.
    /// </returns>
    private static TimeSpan? DetectDuration(string[] args)
        => CommandLineSwitches.TryGetDetectDuration(args, out var duration) ? duration : null;

    /// <summary>
    /// The diagnostic behind <c>--detect</c>. A WinExe has no console to print on,
    /// so it goes in a message box -- the same reasoning that puts the version in the crash
    /// dialog. The raw shell state is shown alongside the reading taken from it, because the
    /// number is what tells a state Windows has stopped reporting from one this build does
    /// not know about.
    ///
    /// Neither this nor --preview touches the single-instance mutex, which is claimed further
    /// down OnStartup. That is deliberate here: the point is to watch what the copy already
    /// sitting in the tray would be seeing, so it has to run alongside it.
    /// </summary>
    /// <param name="duration">
    /// How long to take a reading once a second; zero or less takes a single reading.
    /// </param>
    private void ShowDetection(TimeSpan duration)
    {
        var monitor = new WindowsActivityMonitor();
        var settings = new RegistrySettingsStore(new WindowsRegistryStore()).Load();

        if (duration <= TimeSpan.Zero)
        {
            // The last input is here so that the idle reminder's one Windows call can be
            // looked at without a tray start: started from a terminal it reads the seconds
            // since the Enter that started it (R-080). A call that failed is said to have
            // failed: the seconds of such a reading are those since Windows started.
            var lastInput = new WindowsLastInputSource().Read();

            Report(
                monitor.Describe()
                + "Last keyboard or mouse input: "
                + (lastInput.HasInput
                    ? ((long)lastInput.Idle.TotalSeconds).ToString(CultureInfo.InvariantCulture) + " s ago"
                    : "not known")
                + "\n\nWith the current settings: "
                + SuppressionPolicy.Evaluate(settings, monitor.Read()));

            return;
        }

        // One reading a second, the same cadence the app itself ticks at. The message box
        // waits until the run is over, so it cannot disturb what is being measured -- which
        // is the whole reason the duration exists.
        var samples = new List<DetectionSample>();

        // A stopwatch, not the wall clock. A clock set back during the run made the elapsed
        // time negative, so a run of 60 seconds went on for as long as the clock had lost and
        // could pass the ten-minute cap; a clock set forward ended a run early (R-081).
        var watch = Stopwatch.StartNew();
        var timer = new DispatcherPeriodicTimer(Dispatcher, ReminderCoordinator.DefaultTickInterval);

        timer.Tick += (_, _) =>
        {
            var elapsed = watch.Elapsed;
            var snapshot = monitor.Read();

            samples.Add(new DetectionSample(
                elapsed,
                snapshot,
                SuppressionPolicy.Evaluate(settings, snapshot)));

            if (elapsed < duration)
            {
                return;
            }

            timer.Dispose();
            Report(
                "Watched for " + duration.TotalSeconds + " seconds.\n\n"
                + DetectionLog.Render(samples));
        };

        timer.Start();
    }

    /// <summary>
    /// Shows what <c>--detect</c> found, with the banner, in a message box, then quits.
    /// </summary>
    /// <param name="body">The report to show.</param>
    private void Report(string body)
    {
        MessageBox.Show(
            body + "\n\n" + VersionInfo.Banner,
            VersionInfo.Name + " detection",
            MessageBoxButton.OK,
            MessageBoxImage.Information);

        Shutdown();
    }

    /// <summary>
    /// Opens Settings, or raises the one already open. Modeless and single-instance: two
    /// copies of the window could be saved in either order, and the loser would silently win.
    /// </summary>
    private void ShowSettings()
    {
        if (_coordinator is not { } coordinator)
        {
            return;
        }

        if (_settingsWindow is { } existing)
        {
            if (existing.WindowState == WindowState.Minimized)
            {
                existing.WindowState = WindowState.Normal;
            }

            existing.Activate();
            return;
        }

        if (_settingsStore is not { } store)
        {
            return;
        }

        // The rule is Core's: written, then applied, and a write the registry refuses leaves
        // the window open to say so instead of ending the application (R-046).
        var window = new SettingsWindow(
            coordinator.Settings,
            settings => SettingsCommit.TrySaveAndApply(store, settings, coordinator.ApplySettings, _settingsLog));

        window.Closed += (_, _) => _settingsWindow = null;

        _settingsWindow = window;
        window.Show();
        window.Activate();
    }

    /// <summary>
    /// Switches all reminders off, or on again, at once: the click on the tray menu's item
    /// (R-131). The rule is Core's, <see cref="SettingsCommit.TryToggleReminders"/>. A write the
    /// registry refuses changes nothing and is told in a balloon, the menu having closed with
    /// the click.
    /// </summary>
    private void ToggleReminders()
    {
        if (_coordinator is not { } coordinator || _settingsStore is not { } store)
        {
            return;
        }

        if (!SettingsCommit.TryToggleReminders(
                store,
                coordinator.Settings,
                coordinator.ApplySettings,
                _settingsLog))
        {
            _tray?.ShowBalloon(VersionInfo.Name, SettingsWindow.SaveRefusedComplaint);
            return;
        }

        // An open Settings window was filled in before the click, and its next Save would put
        // the switch back without a word (R-132).
        _settingsWindow?.SetRemindersEnabled(coordinator.Settings.RemindersEnabled);
    }

    /// <summary>
    /// Opens About, or raises the one already open. It was a MessageBox until the dark theme
    /// arrived: a Win32 dialog cannot be themed, and a white About box opening out of a dark
    /// tray menu reads as a different program. Modeless for the same reason Settings is -- a
    /// modal dialog would disable every other window, and a reminder falling due behind it
    /// would appear with a dead Close button.
    /// </summary>
    private void ShowAbout()
    {
        if (_aboutWindow is { } existing)
        {
            if (existing.WindowState == WindowState.Minimized)
            {
                existing.WindowState = WindowState.Normal;
            }

            existing.Activate();
            return;
        }

        var window = new AboutWindow();
        window.Closed += (_, _) => _aboutWindow = null;

        _aboutWindow = window;
        window.Show();
        window.Activate();
    }

    /// <summary>
    /// Pushes the countdown into the tray tooltip, and only when the visible text actually
    /// changes -- which, with a per-minute countdown off a per-second tick, is 1 write in 60.
    /// </summary>
    private void UpdateTooltip()
    {
        var text = TrayTooltip.Format(
            VersionInfo.Banner,
            _coordinator?.Remaining,
            _coordinator?.Suppression ?? ReminderSuppression.None,
            _coordinator?.Settings.RemindersEnabled ?? true);

        if (text == _tooltip)
        {
            return;
        }

        _tooltip = text;
        _tray?.SetTooltip(text);
    }

    /// <summary>
    /// Names the root of the log's fallback, the user's local application data (R-110). When
    /// Windows cannot name that folder the result is empty, and the log has no fallback, rather
    /// than one in the working directory.
    /// </summary>
    /// <returns>The folder's full path, or an empty string.</returns>
    private static string LocalApplicationData()
        => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    /// <summary>
    /// Writes an exception that ends the process from a thread other than the UI thread, which
    /// the crash dialog never sees, at <c>FATAL</c> with its stack (R-114). The runtime ends the
    /// process after this handler returns, as it would have without it.
    /// </summary>
    /// <param name="sender">Not read.</param>
    /// <param name="e">The exception; .NET wraps anything thrown that is not an <see cref="Exception"/>, so it always is one.</param>
    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is not Exception exception)
        {
            return;
        }

        try
        {
            _processLog?.Fatal(DecisionLog.Crashed(CrashReport.Format(exception, VersionInfo.Banner)), exception);
        }
        catch (Exception)
        {
            // Nothing here may stand between the runtime and the end it has decided on.
        }
    }

    /// <summary>
    /// Finds the path to record for auto-start. <see cref="Environment.ProcessPath"/> is the
    /// right answer for a normal launch (single-file publish and "dotnet run" included); when
    /// the app is started through the shared host, as "dotnet MindfulnessReminder.dll", it
    /// points at dotnet.exe instead, so the apphost next to the assembly is used.
    /// </summary>
    /// <returns>The full path of the executable to start with Windows.</returns>
    private static string ResolveExecutablePath()
    {
        var processPath = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(processPath)
            && !string.Equals(Path.GetFileName(processPath), "dotnet.exe", StringComparison.OrdinalIgnoreCase))
        {
            return processPath;
        }

        return Path.GetFullPath(Path.ChangeExtension(Environment.GetCommandLineArgs()[0], ".exe"));
    }

    /// <summary>
    /// Ends the app through its own crash dialog when an exception escapes on the UI thread.
    /// </summary>
    /// <param name="sender">Not read.</param>
    /// <param name="e">The exception, which is marked handled.</param>
    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        ReportCrash(e.Exception);
    }

    /// <summary>
    /// Takes the tray icon down and closes Settings and About, shows the error in a message
    /// box, and ends the process with a fail-fast, which Windows takes as a crash: it logs the
    /// text and the stack, writes a dump where it is set to, and starts the registered copy
    /// again (R-076, R-100). Never returns.
    /// </summary>
    /// <param name="exception">What went wrong; rendered by <see cref="CrashReport.Format"/>.</param>
    private void ReportCrash(Exception exception)
    {
        // The dialog below pumps messages, so whatever is still alive under it, an open
        // reminder or a callback already queued, keeps running; an error from it lands here
        // again. The first error is the one reported and the one that ends the process; a
        // second one returns to its handler, which has already marked it handled, and waits
        // for the OK.
        if (Interlocked.Exchange(ref _crashReported, 1) == 1)
        {
            return;
        }

        // A tray app that dies silently just vanishes; say so before going. The banner goes
        // along: a screenshot of this dialog is often all a bug report has, and it has to say
        // which version broke -- and, since 2026-10-26, which file was missing.
        var text = CrashReport.Format(exception, VersionInfo.Banner);

        // Stops the timer and the session hook, so that what failed is not run again under the
        // dialog; nothing in the coordinator's teardown is worth a second failure here.
        try
        {
            _coordinator?.Dispose();
        }
        catch (Exception)
        {
        }

        // Written before the dialog, so the file has it even if nobody reads the dialog, with the
        // stack below it; the log swallows its own failures, so this cannot get in the way of
        // the fail-fast (R-114). The file target flushes every line, so the fail-fast loses none.
        _processLog?.Fatal(DecisionLog.Crashed(text), exception);

        // Out of reach before the dialog, not after it (ADR 0096). With the icon still in the
        // tray its menu worked under the dialog: Exit ran Shutdown there and was followed, on
        // OK, by the fail-fast and a restart of the copy the user had just exited; Save in
        // Settings wrote the registry and failed to apply, the coordinator being disposed. A
        // Settings window that was already open saves the same way, so it goes too, and About
        // with it. The fail-fast skips OnExit, so the icon has to be taken down here in any
        // case. Each in its own guard: an error taking one of them down must not keep the
        // dialog or the fail-fast from happening.
        try
        {
            _tray?.Dispose();
        }
        catch (Exception)
        {
        }

        try
        {
            _settingsWindow?.Close();
        }
        catch (Exception)
        {
        }

        try
        {
            _aboutWindow?.Close();
        }
        catch (Exception)
        {
        }

        MessageBox.Show(
            text,
            VersionInfo.Name + " stopped",
            MessageBoxButton.OK,
            MessageBoxImage.Error);

        // Not Shutdown(): WPF's shutdown path loads assemblies, and on 2026-10-26 it was the
        // second failure after the first, inside this very handler. A fail-fast needs nothing,
        // and a clean exit would not be a crash to Windows, so nothing would restart (ADR 0072).
        Environment.FailFast(text, exception);
    }

    /// <summary>
    /// Disposes the coordinator and the tray icon, writes the exit line and closes the log
    /// (R-115), and releases and disposes the single-instance mutex -- whichever of them this
    /// run created.
    /// </summary>
    /// <param name="e">Passed on to the base class.</param>
    protected override void OnExit(ExitEventArgs e)
    {
        _coordinator?.Dispose();
        _tray?.Dispose();

        // Closed before the mutex is released: a copy started the moment it is free opens the
        // same file, and must not find it still held by this one.
        _processLog?.Write(DecisionLog.Exited(_uptime.Elapsed));
        _logFile?.Dispose();

        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();

        base.OnExit(e);
    }
}
