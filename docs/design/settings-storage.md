# Settings storage

> Moved unchanged on 2026-10-09 (ADR 0035) from `CLAUDE.md`, "Settings storage". Where a paragraph
> became a decision record, its number is given after it. **Covers:**
> `src/MindfulnessReminder.Core/RegistrySettingsStore.cs`,
> `src/MindfulnessReminder.Core/IRegistryStore.cs`,
> `src/MindfulnessReminder.Core/StartupRegistrar.cs`,
> `src/MindfulnessReminder.Core/ReminderSettings.cs`,
> `src/MindfulnessReminder.Core/SettingsCommit.cs`,
> `src/MindfulnessReminder.App/SettingsWindow.xaml.cs`. A change to the code this describes means
> this note is updated in the same task, or deleted with the decision it explains.

## Settings storage

`HKCU\Software\MindfulnessReminder`, the key `StartupRegistrar` already keeps
`AutoStartInitialized` under. Twelve values:

| value | contents |
|---|---|
| `RemindersEnabled` | `"1"` / `"0"`, the switch for all reminders |
| `PeriodicRemindersEnabled` | `"1"` / `"0"` |
| `PeriodicIntervalMinutes` | decimal string |
| `PauseWhileMicrophoneInUse` | `"1"` / `"0"` |
| `PauseWhileFullScreen` | `"1"` / `"0"` |
| `PauseRetrySeconds` | decimal string |
| `UnlockReminderEnabled` | `"1"` / `"0"` |
| `UnlockMessage` | the text, as typed after normalization |
| `PeriodicMessage` | the text, as typed after normalization |
| `IdleReminderEnabled` | `"1"` / `"0"` |
| `IdleMinutes` | decimal string |
| `IdleMessage` | the text, as typed after normalization |

All of them **strings, not DWORDs**, so `IRegistryStore` stays the four methods it had and
`FakeRegistryStore` needed no change.

Reading is deliberately forgiving. A missing value is a fresh machine, a corrupt one is a
hand-edited registry, and neither is a reason to fail to start; both land on the defaults
(the switch for all and the three reminders **on**, 30 minutes, idle after 20 minutes, both
pauses **on**, 20 seconds, "Ground yourself" on each) — and a value missing because it was
written by an older build is exactly the first of those. Out-of-range values are **clamped
rather than rejected** — a hand-edited `0` would otherwise mean a reminder on every tick of the
timer. A blank or over-long message is treated the same way: the default text, or the text cut
at the limit.

The dialog is the exception: it refuses to save an out-of-range number and says so, because
there is a user standing there to tell. Clamping silently is for the registry, where there
is not.

The idle minutes are the one number with two users: the idle reminder, and the periodic one,
whose countdown a return from idle restarts with the idle reminder off. So their row in the
window is enabled while either checkbox is ticked (`SyncIdleMinutesAvailability`, set in code
as the retry gap's row is), and `Save` refuses a number that does not read under the same
condition, and saves the default when both are off.

With the switch for all reminders unticked `Save` refuses nothing: every field is then one of a
switched-off feature, and its box is greyed, so a complaint about it could not be answered.
One that does not read is saved as its default, like any other.

See ADR 0061, ADR 0092 and ADR 0103.

Writing can be refused too (a policy, security software), and `RegistrySettingsStore.Save`
throws then, as `ISettingsStore` says. The Settings window does not call it: it is given one
function, `SettingsCommit.TrySaveAndApply` bound by `App.ShowSettings` to the store, the
coordinator's `ApplySettings` and the log. That function writes first and applies second, so
settings are never in force that the next start would not read back; on a write refusal
(`RegistryRefusal.IsWriteRefusal`) it writes the log line, applies nothing and returns
`false`, and the window shows its complaint and stays open with what was typed. That
complaint, like the one about a box, goes with the next edit of any box or change of any
checkbox (`OnAnyTextChanged`, `OnSwitchToggled`, `OnIdleMinutesUserToggled`,
`OnPauseToggled`). Any other
exception is not caught and ends in the crash handler. The twelve values are written one by
one with no rollback. A refusal that comes from the key's permissions comes at the first
value, before anything is written: `WindowsRegistryStore.SetString` opens the key for writing
at every value. A refusal that began between two values, or one aimed at a single value, would
leave some of them written while the old settings stay in force; nothing guards against that,
and `SettingsCommitTests` refuses every write, so it does not show it.

The tray's `Reminders enabled` is the other way to a save. `SettingsCommit.TryToggleReminders`
flips that one switch in the settings in force, not in what an open Settings window holds, and
goes through `TrySaveAndApply`, so all twelve values are written and everything above holds; on
`false` `App.ToggleReminders` shows the window's own complaint in a balloon.

See ADR 0085 and ADR 0103.

Silently towards the user, not towards the log: `Load` writes one line with every setting it
ended up with, the names of the values that were missing or unreadable and fell back, and each
number the clamp changed (`<name> <read> -> <kept>`); a key the account may not read says so in
the same line. `Save` writes the settings it wrote. The three `Read*` helpers add a value's name
to the list of fallbacks as they fall back; the clamps are found by comparing the two numbers
before and after `Normalize`. The three messages are named in the same line: `ReadText` adds to
the fallbacks a stored text that `ReminderSettings.IsMessageEmpty` calls empty, which
`NormalizeMessage` then turns into the default, and `AddCut` reports one whose trimmed length
is above the limit (`cut <name> <length read> -> <length kept>`, after the clamps), unless
nothing of it was kept, which the fallbacks already say; trimming alone is not reported
(ADR 0090). `StartupRegistrar`, which shares the key, writes a line when it
registers the Run entry, when it repairs its path, and when the registry refuses (ADR 0073).
