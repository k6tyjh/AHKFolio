# Contributing to AHKFolio

Bug reports and suggestions are welcome in English or Chinese. For security or privacy problems, use [the private reporting instructions](SECURITY.md) instead of a public issue.

## Report a problem

Search existing issues first. Include the AHKFolio version, Windows version, AutoHotkey v2 version and what you expected to happen. Use a small script you wrote for the report rather than a work script. For hotkey conflicts, say which combination you tried and whether it works after the other application releases it. For overlay problems, mention monitor count and Windows scaling.

## Make a change

1. Start a branch from `main`. Keep each change focused. Discuss behavior or configuration changes in an issue first.
2. Use PowerShell 7 and the .NET 10 SDK on Windows x64. Run `./tools/build.ps1` for an offline restore, build, non-interactive tests and local publish. No external NuGet packages are required.
3. For hotkeys, the editor or overlay, install AutoHotkey v2 and run `./tools/build.ps1 -WindowsTests` on an interactive desktop. State which modes or displays you tested; do not report untested cases as passing.
4. Put binding rules in `src/AHKFolio.Core`, Windows and UI integration in `src/AHKFolio.Desktop`, and regression tests in `tests/AHKFolio.Tests`. Update both READMEs for user-facing changes.
5. Open a pull request explaining the behavior change, tests and any data migration. Use only sample data in screenshots. Do not commit personal scripts, workspace settings, build output or credentials.

See the [conduct guidelines](CODE_OF_CONDUCT.md) and [release checklist](docs/RELEASING.md).
