# Native Windows UI implementation and QA

14 December 2026 · [Work packages](README.md) · [Test matrix](VERIFY.md) · [User guide](../../README.md)

This local working tree is based on 4a78bc3. The native WPF client remains a preview. Physical, production and usability checks below need separate sign-off before public release.

## WHAT NOW 1.0.2

The renamed preview passed 529 checks in both the Release build and the extracted ZIP. This includes all 20 avatar and tray resources, legacy theme names, the stable app icon and both window titles. The 12 native captures below are from this build. The [theme gallery](../../README.md#five-themes-four-reactions) shows all four reactions per character.

An isolated upgrade from KVO STAVA passed, including a repeat installation, removal, preservation of a saved theme and refusal to install with pending recovery. The local upgrade also passed executable and DLL hash checks. The Start menu and existing sign-in command both point to WhatNow.exe. The legacy profile path and process coordination names remain stable across upgrades.

Unsigned WhatNow-win-x64.zip SHA-256 `a2e1de2a6a9641740b2cef769eb1dc54947455b4f339339f4452315b7c2a653b`.

The performance measurements and 503-check results below are for the earlier 1.0.1 UI build. The full benchmark was not repeated for the branding update.

## What changed

| Package | Native implementation and evidence |
| --- | --- |
| 00 | Clean checkout of 4a78bc3. The Release verification script passed 354 checks. Compared the same nine benchmark scenarios on the same host. Kept raw captures, package files and machine readings outside version control. |
| 01 | Dashboard.xaml, Workspace.cs, Theme.cs and Shell.cs implement a labeled or compact rail, page scroll restoration, system motion and palette handling. CheckWorkspace and CheckRedesign cover compact routes, accessible names and work areas. |
| 02 | LoadDial.cs now supplies MeterReading and MeterStrip. PresentationChecks covers missing, zero, invalid, delayed and expired readings, 7 of 8 GiB used and review equivalence. System fit uses current capacity. Recommendations retain their smoothing. |
| 03 | Setup, Onboarding, GameLibrary, Performance, Home and SessionController cover discovery, staged goals, launch preview, unchanged launch and restore. StateChecks, CheckHome and CheckGameIntelligence exercise fixture states. An external game is observed only. |
| 04 | Monitor uses LoadHistory, Rankings, ExtraMonitor and ProcessWindow. CheckRedesign exercises metric links, three ranges and pinning through two updates. PresentationChecks covers eviction, gaps and changed sources. The process table stays live while the chart is pinned. |
| 05 | ReviewPanel, ReviewCopy, ReviewProtection and LoadReview expose pressure, protected groups, freshness and outcomes. CheckReview exercises process safeguards with test data. No live application was asked to close. |
| 06 | HardwareHealth, CoolingPanel, Issues, DiagnosticsWindows, SessionBrowser and Exports cover incidents, alert priority, recorded sessions, eligibility and snapshots. CheckCooling, CheckHardwareHealth, CheckExports and CheckRedesign cover sensor gaps, comparison rejection and privacy. |
| 07 | DisplayReference, MonitorCards, Displays and ScheduleEditor distinguish actual and target levels, revalidate changes and report schedule state. Hardware and workspace tests include mode differences, refresh tolerance, midnight and duplicate start times. No writes to the user's displays. |
| 08 | WidgetPresentation, WidgetLayout, WidgetEditor, WidgetModules and WidgetMenu share meters and charts. WidgetChecks covers three views × three contexts × two text sizes, editing, geometry, malformed data, warning and measured frame states. Glance is called Thin internally. |
| 09 | Settings groups widget, recording, notifications, startup, appearance and support tasks. Existing consent and restart requirements remain. CheckRedesign injects a failed preference save. Setup and language checks cover rerouting. |
| 10 | Integrated new destinations, translated dashboard and tray commands, keyboard actions and automation properties. CheckRedesign exercises both languages and theme text contrast against the main surfaces. Automated contrast checks cover the named solid brush pairs only. |
| 11 | Release verification, measurements, guide, local unsigned packaging and remaining gates are recorded below. |

### Route and persistence map

Dashboard.Tab retains the original numeric routes. PlayTab opens Home (0), ScreenTab opens Displays (1), MoreTab opens History (2), Configure opens the game profile (3), LibraryTab opens Games (4), SettingsTab opens Settings (5), HealthTab opens Health (6) and MonitorTab opens Monitor (7). ReviewTab and WidgetTab open owned tools. Ctrl+R opens Review, Ctrl+H opens Health, Ctrl+F finds games and Ctrl+E opens export.

The original per-user root, game backups, pending recovery files, Interface.txt and nine-field widget layout remain in use. ChartRange.v1 adds an optional 90, 300 or 900 second chart preference. WidgetSizing.txt stores the view and large-text preference alongside the persisted height. Missing or malformed sizing falls back to legacy height inference. The live chart retains at most 301 in-memory points. Logging stays opt-in.

## Native captures

The following images show WPF controls rendered by the test executable with sample data. The game artwork on Home comes from the local game library. In the export example, the dates come from the privacy test fixture.

| Task | Screens |
| --- | --- |
| Decide whether to launch | [Home](native/OverviewSample.png) · [Bulgarian at minimum size](native/OverviewMinimumBG.png) |
| Investigate resource use | [Monitor](native/PerformanceSample.png) · [Review load](native/Review.png) · [Export](native/Export.png) |
| Watch a second display | [Glance](native/Widget-Thin.png) · [Compact with multiple alerts](native/Widget-Compact-Warning.png) · [Work](native/Widget-Work.png) · [Gaming](native/Widget-Play.png) |
| Choose reading density | [Editor](native/Widget-Editor.png) · [Large](native/Widget-Large.png) · [Bulgarian with ten readings](native/Widget-Dense-Expanded-BG.png) |

## Evidence

### Earlier 1.0.1 preview

The candidate passed all 503 checks through tools/verify.ps1. CSharpier checked 106 source files. Style, analyzers and warnings-as-errors build passed. The source scan also covered new C# and XAML files. No raw user process captures were included.

Windows build 26300, en-US, PowerShell 7.6.9, .NET SDK 10.0.405, Release win-x64. Run [the verification commands](VERIFY.md) from the root. Local results are kept under the ignored artifacts directory. The baseline and candidate were measured sequentially. The baseline overlapped development and a running game. The game closed during the second candidate pass and packaging briefly overlapped that pass. Treat small differences as noisy.

### Performance

Three runs per scenario, each with a six-second warmup and 65 measured seconds. Values are medians, baseline → candidate. Peak uses lifetime working set including startup in decimal MB. End working set and private commit use MiB. CPU is percentage of total processor capacity.

| Scenario | Peak MB | End MiB | Private MiB | CPU % | Update P95 ms |
|---|---:|---:|---:|---:|---:|
| hidden | 144.7 → 144.7 | 133.8 → 133.6 | 99.7 → 97.9 | 0.178 → 0.147 | 31.0 → 23.2 |
| dashboard | 146.7 → 146.7 | 133.9 → 133.3 | 161.6 → 158.4 | 0.317 → 0.246 | 33.8 → 27.2 |
| thin | 146.7 → 146.7 | 128.1 → 130.2 | 133.2 → 139.4 | 0.241 → 0.240 | 31.7 → 24.5 |
| compact | 146.7 → 146.7 | 131.7 → 130.8 | 141.7 → 137.5 | 0.292 → 0.279 | 32.7 → 24.2 |
| gaming | 146.7 → 146.7 | 133.2 → 129.3 | 141.1 → 137.6 | 0.318 → 0.277 | 35.7 → 24.7 |
| work | 146.7 → 146.7 | 131.9 → 128.3 | 137.0 → 135.4 | 0.328 → 0.275 | 30.5 → 30.3 |
| logging | 146.7 → 146.7 | 134.7 → 134.1 | 160.8 → 158.2 | 0.332 → 0.252 | 37.7 → 25.1 |
| navigation | 146.7 → 146.7 | 128.6 → 128.0 | 168.4 → 169.4 | 0.490 → 0.427 | 69.5 → 66.2 |
| combined | 146.7 → 146.7 | 134.5 → 135.5 | 172.7 → 181.5 | 0.593 → 0.512 | 86.5 → 65.0 |

Baseline maximum across 27 runs was **146.77 MB**.

Candidate maximum across 27 runs was **146.73 MB**.

All 27 candidate runs stayed below 150,000,000 bytes. No scenario median regressed over 10% on the five measures above. The combined run includes motion and logging with both windows visible offscreen. Each navigation and combined run made 23 page changes. These measurements do not predict frame rates in a game.

End-of-run managed heap estimates increased by 1.8–3.0 MiB in Compact, Work, logging and navigation (12–17%). These estimates use GC.GetTotalMemory(false) without forcing collection. Managed allocation rates in those scenarios changed by at most 0.06 MiB/s. Median GC committed memory increased from 23.07 to 27.31 MiB in navigation and 24.94 to 28.71 MiB in combined. Median combined private commit rose 5.1%. Keep private commit separate from the resident limit.

Two additional 180-second candidate runs each made 61 page changes. Navigation and combined peaked at 146.74 and 146.57 decimal MB respectively (rounded). Ending private commit reached 180.37 and 191.67 MiB. Managed heap estimates ended at 21.63 and 12.28 MiB, and allocation rates were 1.46 and 1.55 MiB/s. The longer runs stayed under the resident limit. The higher final private commit warrants a longer soak with time-series measurements before release. These endpoints alone cannot establish sustained growth or rule out a leak.

### Installation rehearsal

The installer refused to proceed while a game was active. After normal game exit, the isolated install passed using Install.ps1 and Uninstall.ps1 with a fresh -FixtureRoot under artifacts. The sequence was baseline → candidate → baseline → uninstall. Each step verified the installed DLL hash against its source and checked the fixture shortcut. A seeded Interface.txt stayed byte-identical through removal. A separate fixture with Pending.txt correctly blocked installation before creating an app directory. This rehearses a downgrade, without injecting a failure halfway through file replacement.

The unsigned offline archive passed the payload allowlist and SHA-256 verification. After extraction into another fresh directory, KvoStava.exe /test passed all 503 checks. Checksum for this local build is `b4e1c1aca6ae85c268d9fdc01bb5e979ca46dce28098bb29828de93baefe3b4b`.

## Open release gates

- Accessibility QA needs Narrator speech and focus checks, Windows high contrast toggled live, actual 100–200% scaling and a move across dissimilar monitors. Automated checks of labels and logical dimensions do not demonstrate those interactions.
- Hardware QA needs a designated HDR/SDR setup, hot unplug, DDC refusal and restore, integrated and hybrid GPU coverage, battery behavior and a managed game launch with driver and file restoration. Run these with a disposable profile on test hardware.
- Desktop QA needs click-through recovery from the real tray, sign-in permissions, startup after a user session and a full physical restart with legacy preferences. Keep pending recovery records intact.
- A fresh tester should run the six [task trials](VERIFY.md#task-based-sign-off), including reading the widget at normal viewing distance. No usability timings are inferred from screenshots.
- Public signing and distribution remain outside this local preview.
