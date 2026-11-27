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

using System.Windows;
using MindfulnessReminder.Core;
using Key = System.Windows.Input.Key;
using Point = System.Windows.Point;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Screen = System.Windows.Forms.Screen;
using WinFormsControl = System.Windows.Forms.Control;

namespace MindfulnessReminder.App;

/// <summary>
/// The reminder window: a light card with the message and a Close button, topmost, centred on
/// the primary monitor's work area. A click on the button and Esc close it; Enter and Space do
/// not (R-071).
/// </summary>
public partial class BreakWindow : Window
{
    /// <summary>A reminder window that says <paramref name="message"/>, not yet shown.</summary>
    /// <param name="message">
    /// What the window says. In the tray it comes from the coordinator, which is the one thing
    /// that knows whether this is the unlock reminder or the periodic one; under
    /// <c>--preview</c> it comes from the command line. The window itself has no idea, and does
    /// not need one.
    /// </param>
    public BreakWindow(string message)
    {
        ArgumentNullException.ThrowIfNull(message);

        InitializeComponent();

        MessageText.Text = message;
    }

    /// <summary>
    /// Once the window has a handle and before it is first drawn: puts it on the primary
    /// monitor, asks for the foreground and gives the focus to Close.
    /// </summary>
    /// <param name="e">Passed on to the base class.</param>
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        MoveToPrimaryScreen();

        // Windows only grants foreground activation to a process with recent input, and a
        // freshly unlocked desktop has none, so Activate may be refused. What puts the window
        // in front of whatever was left open before the lock is Topmost in the XAML: the
        // handle is created always-on-top, at the top of that band.
        Activate();
        CloseButton.Focus();
    }

    /// <summary>
    /// Centres the reminder again when the scale it is drawn at changes (R-070, R-077).
    ///
    /// The process is per-monitor DPI aware, so a window is measured at the scale of the
    /// monitor it is on. The handle can be created on another monitor than the primary one
    /// (Windows picks where a new window starts), and the first placement is then worked out
    /// at that monitor's scale; moving onto the primary monitor changes the scale, and with it
    /// the window's size in pixels and what its coordinates mean. The same is expected when
    /// the user changes the primary monitor's scale while a reminder is open; that case was
    /// not measured.
    ///
    /// The placement is queued, not made here. The change of scale arrives in the middle of
    /// the first placement, as it assigns <c>Left</c> and before it assigns <c>Top</c>, and a
    /// placement made from inside it is overwritten when the first one resumes: measured on
    /// 2026-11-13, the window ended at 685, 286 instead of 740, 390. Queued, it runs once the
    /// change is over.
    /// </summary>
    /// <param name="oldDpi">The scale before the change; not read.</param>
    /// <param name="newDpi">The scale now in force; not read, the window's source has it.</param>
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);

        Dispatcher.BeginInvoke(MoveToPrimaryScreen);
    }

    /// <summary>
    /// Puts the reminder on the primary monitor, always the same one.
    ///
    /// Following the mouse pointer instead sounds friendlier but is not reproducible: the
    /// pointer sits wherever it was left before the lock, or wherever the logon screen parked
    /// it, so the reminder surfaced on a different monitor each time.
    /// </summary>
    private void MoveToPrimaryScreen()
    {
        if (PresentationSource.FromVisual(this) is not { } source)
        {
            return;
        }

        // Screen reports physical pixels; WPF positions in device-independent units.
        var toDip = source.CompositionTarget.TransformFromDevice;

        // PrimaryScreen is null only if the desktop has no monitor at all; the pointer's
        // screen is then as good a guess as any and keeps the window on something visible.
        var screen = Screen.PrimaryScreen ?? Screen.FromPoint(WinFormsControl.MousePosition);
        var bounds = screen.WorkingArea;

        var origin = toDip.Transform(new Point(bounds.Left, bounds.Top));
        var size = toDip.Transform(new Point(bounds.Width, bounds.Height));

        var (left, top) = WindowPlacement.CenterIn(
            new WorkArea(origin.X, origin.Y, size.X, size.Y),
            Width,
            Height);

        Left = left;
        Top = top;
    }

    /// <summary>Closes the window.</summary>
    /// <param name="sender">The Close button; not read.</param>
    /// <param name="e">The click; not read.</param>
    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    /// <summary>
    /// Swallows Enter and Space before anything can act on them (R-071).
    ///
    /// Since the reminder became periodic it arrives while the user is working, and it takes
    /// the focus when it does. Enter and Space are the keystrokes most likely to be already on
    /// their way, Space between any two words, and the focused Close button answers both:
    /// closing on either would dismiss a reminder nobody read and lose the keypress from
    /// whatever was being typed. It has to be Preview: KeyDown bubbles up from the focused
    /// Close button, which would already have handled the key by the time the window saw it.
    /// A Space swallowed here never presses the button, so its key-up clicks nothing either.
    ///
    /// Esc still closes, on purpose: nobody types it mid-sentence.
    /// </summary>
    /// <param name="e">The key; Enter and Space are marked handled, and every other key goes on.</param>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);

        if (e.Key is Key.Enter or Key.Space)
        {
            e.Handled = true;
        }
    }

    /// <summary>Closes the window on Esc, and keeps the key to itself (R-071).</summary>
    /// <param name="e">The key that was pressed; Esc is marked handled.</param>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (e.Key == Key.Escape)
        {
            // Handled before the window closes. An Esc left unhandled goes on to WPF's search
            // for a cancel button, and by then the window that is active is the one behind:
            // the focus of a Settings window being typed in moved to its Cancel button, where
            // the next Space or Enter threw the edits away (measured on 2026-11-27).
            e.Handled = true;
            Close();
        }
    }
}
