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
using System.Windows;
using System.Windows.Controls;
using MindfulnessReminder.Core;
using TextBox = System.Windows.Controls.TextBox;
using TextCompositionEventArgs = System.Windows.Input.TextCompositionEventArgs;

namespace MindfulnessReminder.App;

/// <summary>
/// The Settings window, opened from the tray menu.
///
/// It edits a <see cref="ReminderSettings"/> and hands it to the save function it was given
/// rather than exposing a result property, because it is modeless: there is no ShowDialog
/// call to return to. Saving is refused, with the reason spelled out in the window, rather
/// than silently clamping a number the user typed -- clamping happens on the way out of the
/// registry, where there is nobody to tell.
/// </summary>
public partial class SettingsWindow : Window
{
    /// <summary>
    /// What the window says when the save function reports that the settings were not stored
    /// (R-046); the tray says the same when its own click is refused (R-131).
    /// </summary>
    internal const string SaveRefusedComplaint = "The settings could not be saved: Windows refused the change.";

    /// <summary>Stores and applies the settings Save read; <c>false</c> when they were not stored.</summary>
    private readonly Func<ReminderSettings, bool> _save;

    /// <summary>
    /// A Settings window filled in from <paramref name="current"/>, not yet shown.
    /// </summary>
    /// <param name="current">The settings in force, which the boxes start from.</param>
    /// <param name="save">
    /// Called by Save with the edited settings, normalized, and never on Cancel; not null. It
    /// stores and applies them and returns <c>true</c>, after which the window closes, or
    /// returns <c>false</c> when they could not be stored, after which the window says so and
    /// stays open (R-046).
    /// </param>
    public SettingsWindow(ReminderSettings current, Func<ReminderSettings, bool> save)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(save);

        _save = save;

        InitializeComponent();

        // Never taller than the screen: what is between the switch for all reminders and the
        // buttons scrolls instead (R-042).
        // The work area is the primary monitor's, the one known before the window has a
        // handle; on a second monitor that is smaller the window can still be too tall.
        MaxHeight = SystemParameters.WorkArea.Height;

        RemindersCheck.IsChecked = current.RemindersEnabled;

        UnlockCheck.IsChecked = current.UnlockEnabled;
        UnlockMessageBox.Text = current.UnlockMessage;

        IdleCheck.IsChecked = current.IdleEnabled;
        IdleMinutesBox.Text = current.IdleMinutes.ToString(CultureInfo.InvariantCulture);
        IdleMessageBox.Text = current.IdleMessage;

        EnabledCheck.IsChecked = current.PeriodicEnabled;
        IntervalBox.Text = current.IntervalMinutes.ToString(CultureInfo.InvariantCulture);
        PeriodicMessageBox.Text = current.PeriodicMessage;

        PauseMicrophoneCheck.IsChecked = current.PauseWhileMicrophoneInUse;
        PauseFullScreenCheck.IsChecked = current.PauseWhileFullScreen;
        RetryBox.Text = current.RetrySeconds.ToString(CultureInfo.InvariantCulture);

        SyncRetryAvailability();
        SyncIdleMinutesAvailability();
    }

    /// <summary>
    /// Sets the switch for all reminders after it was changed from the tray menu, so that a Save
    /// here does not undo that (R-132). Every other box keeps what was typed in it.
    /// </summary>
    /// <param name="enabled">The switch as it is now in force.</param>
    internal void SetRemindersEnabled(bool enabled) => RemindersCheck.IsChecked = enabled;

    /// <summary>
    /// The title bar is the one part of this window WPF does not paint, so the dark theme
    /// merged in the XAML stops at the client area and the caption has to be asked for
    /// separately. This is the first moment there is an HWND to ask about, and it is still
    /// before the first paint, so the caption is never seen light.
    /// </summary>
    /// <param name="e">Passed on to the base class.</param>
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        ImmersiveDarkMode.Apply(this);
    }

    /// <summary>
    /// Reads every box and, when what is needed is usable, hands the settings, normalized, to
    /// the save function and closes. When a box does not read, or the save function reports
    /// that the settings were not stored, says what is wrong and stays open.
    /// </summary>
    /// <param name="sender">The Save button; not read.</param>
    /// <param name="e">The click; not read.</param>
    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        // With all reminders off nothing below is going to be used, so no box is refused: a
        // greyed box could not be corrected without switching everything on again (R-043).
        var remindersEnabled = RemindersCheck.IsChecked == true;
        var unlockEnabled = UnlockCheck.IsChecked == true;
        var idleEnabled = IdleCheck.IsChecked == true;
        var enabled = EnabledCheck.IsChecked == true;
        var pauseForMicrophone = PauseMicrophoneCheck.IsChecked == true;
        var pauseForFullScreen = PauseFullScreenCheck.IsChecked == true;

        // The boxes are read from the top of the window down, so that the one a refusal names
        // is the first that does not read, not one further down (R-043).

        // The messages follow the rule the numbers do, below: only a reminder that is
        // switched on needs a usable one. A blank box with its reminder switched off falls
        // back to the default text rather than standing in the way of the save.
        if (!TryReadMessage(UnlockMessageBox, out var unlockMessage))
        {
            if (remindersEnabled && unlockEnabled)
            {
                Refuse(MessageComplaint, UnlockMessageBox);
                return;
            }

            unlockMessage = ReminderSettings.DefaultMessage;
        }

        if (!TryReadIdleMinutes(out var idleMinutes))
        {
            // The idle minutes have two users: the idle reminder, and the periodic one, whose
            // countdown a return from idle restarts (R-122). With both off nothing reads them.
            if (remindersEnabled && (idleEnabled || enabled))
            {
                Refuse(
                    "Enter a whole number of minutes between "
                    + ReminderSettings.MinIdleMinutes
                    + " and "
                    + ReminderSettings.MaxIdleMinutes
                    + ".",
                    IdleMinutesBox);

                return;
            }

            idleMinutes = ReminderSettings.DefaultIdleMinutes;
        }

        if (!TryReadMessage(IdleMessageBox, out var idleMessage))
        {
            if (remindersEnabled && idleEnabled)
            {
                Refuse(MessageComplaint, IdleMessageBox);
                return;
            }

            idleMessage = ReminderSettings.DefaultMessage;
        }

        if (!TryReadInterval(out var minutes))
        {
            // Only an enabled feature needs a usable number. Switching the feature off with
            // rubbish left in the box would otherwise be impossible, which is the one moment
            // the user is least interested in the interval.
            if (remindersEnabled && enabled)
            {
                Refuse(
                    "Enter a whole number of minutes between "
                    + ReminderSettings.MinIntervalMinutes
                    + " and "
                    + ReminderSettings.MaxIntervalMinutes
                    + ".",
                    IntervalBox);

                return;
            }

            minutes = ReminderSettings.DefaultIntervalMinutes;
        }

        if (!TryReadMessage(PeriodicMessageBox, out var periodicMessage))
        {
            if (remindersEnabled && enabled)
            {
                Refuse(MessageComplaint, PeriodicMessageBox);
                return;
            }

            periodicMessage = ReminderSettings.DefaultMessage;
        }

        if (!TryReadRetry(out var seconds))
        {
            // Same rule as the interval, for the same reason: the number only has to be
            // usable if something is going to use it.
            if (remindersEnabled && (pauseForMicrophone || pauseForFullScreen))
            {
                Refuse(
                    "Enter a whole number of seconds between "
                    + ReminderSettings.MinRetrySeconds
                    + " and "
                    + ReminderSettings.MaxRetrySeconds
                    + ".",
                    RetryBox);

                return;
            }

            seconds = ReminderSettings.DefaultRetrySeconds;
        }

        var settings = new ReminderSettings(enabled, minutes)
        {
            RemindersEnabled = remindersEnabled,
            UnlockEnabled = unlockEnabled,
            UnlockMessage = unlockMessage,
            PeriodicMessage = periodicMessage,
            IdleEnabled = idleEnabled,
            IdleMinutes = idleMinutes,
            IdleMessage = idleMessage,
            PauseWhileMicrophoneInUse = pauseForMicrophone,
            PauseWhileFullScreen = pauseForFullScreen,
            RetrySeconds = seconds,
        };

        if (!_save(settings.Normalize()))
        {
            // No box is at fault, so none is focused: what was typed stays, for another try
            // or for Cancel.
            ShowError(SaveRefusedComplaint);
            return;
        }

        Close();
    }

    /// <summary>Closes the window without saving anything.</summary>
    /// <param name="sender">The Cancel button; not read.</param>
    /// <param name="e">The click; not read.</param>
    private void OnCancelClick(object sender, RoutedEventArgs e) => Close();

    /// <summary>
    /// The retry gap is shared by the two pauses, so it stays available while either is on.
    /// An OR of two checkboxes is not something a plain binding can express, and a
    /// MultiBinding would mean a converter class for one line of logic.
    /// A complaint on screen goes with the change, as it does with an edit of a box (R-043).
    /// </summary>
    /// <param name="sender">The pause checkbox that changed; not read.</param>
    /// <param name="e">The change; not read.</param>
    private void OnPauseToggled(object sender, RoutedEventArgs e)
    {
        SyncRetryAvailability();
        ClearError();
    }

    /// <summary>
    /// Clears the complaint when a reminder, or all of them, is switched on or off: unticking
    /// the reminder whose box was refused resolves the complaint as much as retyping the box
    /// does, and a line left on screen until the next Save would be about nothing (R-043).
    /// </summary>
    /// <param name="sender">The checkbox that changed; not read.</param>
    /// <param name="e">The change; not read.</param>
    private void OnSwitchToggled(object sender, RoutedEventArgs e) => ClearError();

    /// <summary>
    /// The idle minutes are shared by the idle reminder and the periodic one, whose countdown a
    /// return from idle restarts, so their row follows both checkboxes; a complaint on screen
    /// goes with the change (R-043).
    /// </summary>
    /// <param name="sender">The idle or the periodic checkbox; not read.</param>
    /// <param name="e">The change; not read.</param>
    private void OnIdleMinutesUserToggled(object sender, RoutedEventArgs e)
    {
        SyncIdleMinutesAvailability();
        ClearError();
    }

    /// <summary>
    /// Enables the idle minutes' row while the idle or the periodic reminder is ticked, and
    /// greys it out otherwise.
    /// </summary>
    private void SyncIdleMinutesAvailability()
        => IdleMinutesPanel.IsEnabled = IdleCheck.IsChecked == true || EnabledCheck.IsChecked == true;

    /// <summary>
    /// Enables the retry gap's row while either pause is ticked, and greys it out otherwise.
    /// </summary>
    private void SyncRetryAvailability()
        => RetryPanel.IsEnabled =
            PauseMicrophoneCheck.IsChecked == true || PauseFullScreenCheck.IsChecked == true;

    private static string MessageComplaint
        => "Enter what the reminder should say, up to "
           + ReminderSettings.MaxMessageLength
           + " characters.";

    /// <summary>
    /// Reads a message box. Trimming and the rest are Normalize's job on the way out. Only
    /// whether it is acceptable is decided here, because that is the part with a user to
    /// tell.
    /// </summary>
    /// <param name="box">The message box to read.</param>
    /// <param name="message">The text as typed, acceptable or not.</param>
    /// <returns><c>true</c> when the dialog may save the text.</returns>
    private static bool TryReadMessage(TextBox box, out string message)
    {
        message = box.Text;
        return ReminderSettings.IsMessageAcceptable(message);
    }

    /// <summary>Reads the interval box.</summary>
    /// <param name="minutes">
    /// The number typed, when it is a whole number, in range or not; 0 when it is not.
    /// </param>
    /// <returns><c>true</c> when the box holds a whole number of minutes in range.</returns>
    private bool TryReadInterval(out int minutes)
        => int.TryParse(
               IntervalBox.Text.Trim(),
               NumberStyles.Integer,
               CultureInfo.InvariantCulture,
               out minutes)
           && ReminderSettings.IsIntervalInRange(minutes);

    /// <summary>Reads the idle minutes box.</summary>
    /// <param name="minutes">
    /// The number typed, when it is a whole number, in range or not; 0 when it is not.
    /// </param>
    /// <returns><c>true</c> when the box holds a whole number of minutes in range.</returns>
    private bool TryReadIdleMinutes(out int minutes)
        => int.TryParse(
               IdleMinutesBox.Text.Trim(),
               NumberStyles.Integer,
               CultureInfo.InvariantCulture,
               out minutes)
           && ReminderSettings.IsIdleMinutesInRange(minutes);

    /// <summary>Reads the retry box.</summary>
    /// <param name="seconds">
    /// The number typed, when it is a whole number, in range or not; 0 when it is not.
    /// </param>
    /// <returns><c>true</c> when the box holds a whole number of seconds in range.</returns>
    private bool TryReadRetry(out int seconds)
        => int.TryParse(
               RetryBox.Text.Trim(),
               NumberStyles.Integer,
               CultureInfo.InvariantCulture,
               out seconds)
           && ReminderSettings.IsRetryInRange(seconds);

    /// <summary>Says what is wrong and puts the cursor where it can be fixed.</summary>
    /// <param name="message">What is wrong, as the window shows it.</param>
    /// <param name="box">
    /// The box at fault; it gets the focus, with its text selected, and is scrolled into view.
    /// </param>
    private void Refuse(string message, TextBox box)
    {
        ShowError(message);
        box.Focus();
        box.SelectAll();

        // Gaining the focus scrolls a box into view, but the box at fault may have it already,
        // left behind by the wheel on a screen where the window scrolls (R-043).
        box.BringIntoView();
    }

    /// <summary>
    /// Keeps non-digits out of the box. This is a convenience, not the validation: a paste
    /// goes around it, which is why Save parses the text again rather than trusting this.
    /// </summary>
    /// <param name="sender">The interval, the idle minutes or the retry box; not read.</param>
    /// <param name="e">
    /// The text being typed; marked handled, and so dropped, when it holds a non-digit.
    /// </param>
    private void OnIntervalPreviewTextInput(object sender, TextCompositionEventArgs e)
        => e.Handled = !e.Text.All(char.IsAsciiDigit);

    /// <summary>Shared by every box: any edit clears the complaint about any of them.</summary>
    /// <param name="sender">The box that changed; not read.</param>
    /// <param name="e">The change; not read.</param>
    private void OnAnyTextChanged(object sender, TextChangedEventArgs e) => ClearError();

    /// <summary>Shows a complaint in the window's error line.</summary>
    /// <param name="message">What is wrong.</param>
    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    /// <summary>Hides the complaint, if one is showing.</summary>
    private void ClearError()
    {
        // ErrorText is null while the constructor is still running InitializeComponent and
        // the initial Text assignment fires this handler.
        if (ErrorText is not null)
        {
            ErrorText.Visibility = Visibility.Collapsed;
        }
    }
}
