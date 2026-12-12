# Contributing to KVO STAVA

## Local workflow

Use a Windows x64 desktop, .NET 10 SDK and PowerShell 7. Restore the pinned formatter with `dotnet tool restore`. Run `dotnet csharpier format src` after edits. Stage intended files and run `./tools/verify.ps1`. The Windows workflow repeats formatting, SDK analyzer, compiler, application and privacy checks. `./tools/package.ps1` builds a fresh self-contained ZIP and checksum. Review the archive before release.

## Boundaries

- Games owns discovery, supported setting keys, launch policy, history and recovery. Keep recipe keys explicit. Test edits on disposable fixtures, including failure and concurrent user edits. Journal before writing and only restore values that still match the app's changes.
- Monitoring owns measurements, pressure classification and confidence. Reject missing or unusable samples. Keep raw process names out of exported reports. Use the same candidate criteria when comparing strategies.
- Displays owns hardware discovery and opted-in brightness profiles. Recheck display identity and mode before writes. A failed sensor must not make unrelated functions unavailable.
- Platform owns user data locations, NVIDIA interop and local diagnostics. UI contains WPF views and a partial Desktop controller for the single tray instance. Keep new policy and parsing logic in independently testable services. Move shared mutable UI state behind explicit dependencies when extending it.
- Start at src/UI/Bootstrap.cs. The entry point loads embedded XAML, sets up the widget and starts the dispatcher. The dashboard renders every three seconds. Counter sampling runs outside the UI thread.

## Review rules

Name values by their role and include units where ambiguous. Keep one reason to change per type. Prefer small pure operations, guard clauses and composition. Introduce interfaces at variable hardware boundaries when they enable a second implementation or a test double. Keep dependency direction toward domain code. Comment invariants, units and recovery decisions. Avoid swallowed exceptions, secret literals, user-specific paths, unrelated changes and blocking I/O in render loops. Do not waive analyzer failures without explaining the reason.

## Test and release checklist

- Run the verification script. Test mode uses an isolated temporary directory and synthetic settings. It renders all pages, checks controls and validates timing fixtures. It does not launch a game or change a monitor. Previews and results stay local.
- Before a stable release, exercise a fresh account with no game client, more than one Steam library, mixed DPI displays, unsupported DDC, missing NVML and non-English Windows. Check tray dismissal, click-through recovery and restart after a crash.
- Verify a managed game, normal launch and an intentionally rejected profile. Check restore after the game changes its own file. Compare frame samples to an independent recording. Never assume a successful parser test proves live compatibility.
- Review git diff, packaged files and notices. Only publish an archive built from the intended commit. Never attach local settings, raw logs, game artwork or the source portrait to a bug report.
