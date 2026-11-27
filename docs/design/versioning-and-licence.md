# Versioning and licence

> Moved unchanged on 2026-10-09 (ADR 0035) from `CLAUDE.md`, "Versioning" and "Licensing". Where a
> paragraph became a decision record, its number is given after it. **Covers:**
> `Directory.Build.props`, `src/MindfulnessReminder.Core/Version.cs`,
> `src/MindfulnessReminder.Core/LicenseInfo.cs`,
> `src/MindfulnessReminder.App/MindfulnessReminder.App.csproj`,
> `tests/MindfulnessReminder.Tests/VersionTests.cs`,
> `tests/MindfulnessReminder.Tests/LicenseHeaderTests.cs`, `LICENSE`, `THIRD-PARTY-NOTICES.md`. A change to the code this
> describes means this note is updated in the same task, or deleted with the decision it explains.

## Versioning

`<Version>` in `Directory.Build.props` is the single source of truth. `Version.cs` does
**not** hardcode it — `VersionInfo.Value` reads `AssemblyInformationalVersion` back out of
the assembly and trims any `+sourcerevision` suffix. `R090_No_project_overrides_the_shared_version`
fails if a `<Version>` appears in any `.csproj` (outside `.claude/`, where task worktrees
live: ADR 0045).

See ADR 0045.

**The user bumps the version manually**, per feature or fix, choosing the increment
themselves. **Never bump it on your own initiative** — not as part of a change, not "while
you're in there". If a change seems to warrant a bump, say so and let them decide.

Since 2026-10-09 this is the process rule "Version and year are the owner's" (ADR 0029).

Bumping breaks nothing: there are no golden files here, and `VersionTests` asserts the shape
of the version and the plumbing behind it, never a particular number.

## Licensing

GPLv3-or-later. Four things follow, all pinned by `LicenseHeaderTests`:

- **Every `.cs` and `.xaml` file starts with the notice** — SPDX line, copyright, all three
  standard paragraphs. `//` for C#, one `<!-- -->` block for XAML.
- **About displays the copyright and the warranty disclaimer** (GPLv3 §5(d)). It cannot go on
  the reminder window without defeating the point of the reminder.
- **One source of truth for the copyright string**: `<Copyright>` in `Directory.Build.props`,
  read back through `AssemblyCopyrightAttribute` by `LicenseInfo.Copyright`.
- **`LICENSE` ships with the build**, so About's "next to the executable" stays true after a
  `dotnet publish`.

See ADR 0043 for the notice and ADR 0044 for the other three.

Since 2026-11-27 a fifth, also in `LicenseHeaderTests` (R-094): **`THIRD-PARTY-NOTICES.md` ships
beside `LICENSE`**, copied by the same kind of item in the App's csproj, with a `## <name>`
section and the licence text for every package Core or the App references. The one package is
NLog, whose BSD-3-Clause licence asks for its notice to go with every binary copy (ADR 0097).
The test reads the `PackageReference` items of the two csproj files, so a package added without
its section fails it; About is unchanged and names only the GPL.

The year and the author are the user's call, exactly like the version. Don't roll the year
forward on your own initiative.

Since 2026-10-09 this is the process rule "Version and year are the owner's".
