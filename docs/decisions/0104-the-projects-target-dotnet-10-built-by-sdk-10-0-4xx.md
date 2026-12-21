# 0104. The projects target .NET 10, built by SDK 10.0.405 or a later 10.0.4xx; the release needs the .NET 10 Desktop Runtime

Date: 2026-12-21
Status: accepted 2026-12-21
Supersedes: 0037 in part (the SDK pin and the target framework); 0041 in part (the .NET version of the shared framework); 0042 in part (the target frameworks); 0080 in part (the Desktop Runtime's version); 0082 in part (the Desktop Runtime's version); 0083 in part (the Desktop Runtime's version); 0086 in part (the muted analyzer's ID)

## Context

The four projects targeted `net8.0` (`net8.0-windows` for the App), and `global.json` pinned SDK
9.0.318 with `latestPatch` (ADR 0037, which kept the project on .NET 8 as the kit's guide
advised). Microsoft's support policy page for .NET
(`https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core`, last updated
2026-12-08, read on 2026-12-21) lists .NET 8 and .NET 9 as out of support since 2026-11-10, and
.NET 10 as an LTS release supported until 2028-11-14; .NET 11, an STS release, ends the same
day. On 2026-12-21 the owner asked to migrate the application to .NET 10. SDK 10.0.405 and the
WindowsDesktop runtime 10.0.16 are installed on the development machine.

Measured on 2026-12-21, first on a copy of `main` retargeted in a scratch folder, then on the
task branch: the Release build with `-warnaserror` failed on one error, `WFO0003` "Remove high
DPI settings from app.manifest". It is the analyzer ADR 0086 mutes as `WFAC010`, under the ID
it has had since .NET 9. With that ID muted the build has 0 warnings and 0 errors,
`dotnet format --verify-no-changes` finds nothing, and the 555 unit tests pass on `net10.0`.
Restore changes the lock files in two ways only: the framework key, and the transitive
`System.Reflection.Metadata` 1.6.0 of the two test projects, which `net10.0` provides itself,
is gone (SDK 10 prunes such packages for .NET 10 and later).

The review of the branch found one more change of SDK 10's defaults for .NET 10, read in its
`NuGet.targets` (10.0.405) and confirmed with `dotnet msbuild -getProperty`: `NuGetAuditMode`
is `all` for a target of .NET 10 or later, `direct` before, so NuGet's security audit now
covers the transitive packages too, and `TreatWarningsAsErrors` turns an advisory
(NU1901 to NU1904) into a restore error. A locked restore against nuget.org's advisories of
2026-12-20 gave no warning. Asked on 2026-12-21, the owner chose to keep `all`.

## Decision

- Core and the two test projects target `net10.0`, the App `net10.0-windows`. `global.json`
  pins SDK 10.0.405 with `latestPatch`, so any 10.0.4xx from that patch on builds; CI installs
  it from `global.json`.
- The App's csproj mutes `WFO0003` in place of `WFAC010`, for the reason ADR 0086 gives;
  the comments of the csproj and of `app.manifest` name the new ID.
- No package changes version and none is added; the four lock files are regenerated.
- NuGet's audit keeps SDK 10's default for .NET 10, `NuGetAuditMode` `all`, with its advisories
  errors like every other warning: nothing in the projects sets the mode or exempts NU1901 to
  NU1904.
- The release stays framework-dependent and x64 (ADR 0080), so it needs the .NET 10 Desktop
  Runtime for x64, which the README names in "Download" and in "Build and run".

This replaces, in the Decisions of earlier records, every mention of .NET 8: the pin and the
target framework of ADR 0037, the shared framework of ADR 0041, the target frameworks of ADR
0042, the Desktop Runtime of ADR 0080, ADR 0082 and ADR 0083, and the muted ID of ADR 0086.

## Alternatives rejected

- **Staying on .NET 8.** Out of support since 2026-11-10: the runtime the release asks users to
  install gets no more security fixes.
- **.NET 11.** The owner asked for .NET 10. SDK 11.0.101 is installed here too, but .NET 11 is
  an STS release whose support ends on the same day as .NET 10's, so it would buy no time.
- **A looser pin (`latestFeature` or `latestMajor`).** ADR 0037 chose `latestPatch` so that
  every machine and CI build with the same feature band; that reason holds, and a move to a later
  band is a change of its own.
- **Removing the suppression by moving the DPI mode out of the manifest.** ADR 0086 measured
  that neither the project property nor the call works under a WPF entry point; only the
  analyzer's ID changed.
- **`NuGetAuditMode` `direct`, the behaviour on .NET 8.** An advisory against a transitive
  package would go unseen, in the tests today and in the executable's folder as soon as a
  package of Core brings one.
- **`all`, with NU1901 to NU1904 in `WarningsNotAsErrors`.** The advisory would be a warning
  that a green gate lets through, where every other warning fails it (ADR 0037).

## Consequences

- A machine that has only the .NET 8 Desktop Runtime cannot start a release built from this
  change on; the CHANGELOG and the README say which runtime to install.
- Building needs a 10.0.4xx SDK; the .NET 9 SDK no longer builds the solution.
- An advisory published against any package of the four projects, a transitive one of the tests
  included (Newtonsoft.Json 13.0.1 through `Microsoft.NET.Test.Sdk`, for one), fails restore
  with no file changed: the gate, so every commit, CI and `scripts/release.ps1 -Build` stop until
  the package is updated, which is a task of its own.
- The examples in R-101, R-111 and R-114 and the tests that use the same strings
  (`UIAutomationTypes, Version=8.0.0.0`, `.NET 8.0.33`) stay: they are inputs of pure
  functions, not the runtime the tests run on.
- Looked at on the task branch, 2026-12-21: `--preview`, with and without a text, shows the
  reminder and ends with exit code 0 when its Close button is pressed; `--detect` and
  `--detect 10` show their report and end with exit code 0 on OK. `scripts/mutate.ps1` on
  `TrayTooltip.cs` runs with Stryker.NET 4.16.0 (ADR 0008) and gives what `main` gives on .NET
  8: 11 mutants, 9 killed, the same 2 survivors, 81.8 %.
- Not looked at: the tray start on .NET 10, which needs a full start (ADR 0042); the owner looks
  at it in their own copy after the merge.
