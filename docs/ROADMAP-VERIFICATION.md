# Roadmap verification for the Windows 1.0 development preview

This review uses the original assessment, particularly sections 4–8 and the seven releases in section 11. The [previous audit](V1-AUDIT.md) records the starting point. The version number identifies the executable. Public release approval remains open.

## Implementation and evidence

| Priority and original milestone | Implemented | Evidence and limits |
| --- | --- | --- |
| P0 · 0.4 and 0.8 reliability | Persistent warning slot in Thin, Compact and Expanded. A selected gaming layout alone never implies readiness. Busy in-game graphics alone is neutral. Unknown game requirements and unavailable readings remain unknown. | WidgetChecks, RoadmapChecks, GameIntelligenceChecks and StateChecks cover combined alerts, missing readings, restoration and context. See the 1.0.1 memory results below for the updated resident target and private commit. |
| P1 · 0.4 design | Home, Games, Monitor, Health, Displays, History and Settings. Game profile lives under Games. Shared controls and palette, restrained change fades, instant urgent messages, keyboard actions and Windows motion preference. | Minimum-size and normal-size WPF captures. Page navigation and translated automation names tested. Theme contrast, live transition timing and full keyboard traversal still require user testing. |
| P2 · 0.4 screens | Home leads with advice and launch choices. Monitor separates time series, app rankings and deeper diagnostics. Games shows readiness, observed FPS where available, launch limits and profile goals. Display cards link to period editing, with optional mode comparison. | Check HomeMinimum, Monitor, Games, SmallScreens and Performance in the isolated test folder. Frame timing and game details are grouped as session content. The widget menu separates size from Adaptive, Gaming and Work content. Reorder or hide readings and panels in Settings. Critical messages stay visible. |
| P3 · 0.5 advice | Shared issue priorities, simultaneous constraints, acknowledgement for the current occurrence, 15-minute snooze for lower severities, optional critical sound, issue history and recovery. Protected apps, stable review rows, individual confirmation, measured impact and recent outcomes. | Recovery fixtures cover stale or missing counters. Recent shares are estimates. A process name cannot reliably establish whether a meeting, build or unsaved document is active. No automatic killing, memory flushing or promise of a specific amount freed. |
| P4 · 0.6 compatibility | Windows adapter discovery, game association, dedicated versus shared memory, NVIDIA NVML and available Windows driver telemetry, power source and battery context. Memory commit, busiest logical processor, engine activity, network and disk rates. Manual disk health and a five-ping check for a user-entered host. | Tested locally with GeForce RTX 5080 and AMD integrated graphics. Windows returned two disks. No external ping sent during QA. No dedicated AMD ADLX or Intel vendor SDK backend. Physical discrete AMD, Intel, hybrid laptops, battery transitions, internal-panel brightness and controller coverage remain open. |
| P4 · 0.7 diagnostics | Opt-in rolling logs, unexpected restart review, selectable event and preceding readings, redacted reports, sampled driver and clock context, comparisons across CPU, memory, GPU temperature and clocks. | Read-only event query succeeded. Restart workflow tested with fixtures. History requires recordings. An abrupt shutdown can lose samples and an event cannot establish the cause. No induced crash or reboot. |
| P4 · 0.8 gaming | Six intents, title-specific advice, estimated requirements and observed performance kept separate. Matching game, settings, driver, hardware, displays and profile context constrain learning. | Missing context disables learning. Only eligible primary-display captures qualify. No live game or change to the user's graphics during QA. Cross-game performance improvement remains unmeasured. |
| P5 · 0.9 setup and distribution | Guided setup with explicit opt-ins, app protection, per-user install, rollback and uninstall scripts, manual GitHub version check including previews, and a signed-release workflow. | English and partial Bulgarian coverage across navigation, setup and controls. Dynamic and technical text still includes English. No automatic executable downloads. Version comparison tested with fixtures. Narrator, high contrast, full translation, a trusted signer and live release automation are outstanding. |
| P6 · 1.0 validation | Formatter, analyzers, warnings-as-errors build, WPF regression suite, portable archive, isolated installation and benchmark harness. | The matrix below is a local snapshot. Public release requires physical compatibility testing, a clean Windows profile, long-running stability checks, a signed artifact and verification on a separate machine. |

## 1.0.1 memory and responsiveness

The preview limits short-lived .NET allocation space with a 4 MiB generation-zero budget, decodes Settings thumbnails separately from full-size avatars and processes exported sensor rows in one pass. A separate [Windows working set policy](https://learn.microsoft.com/en-us/windows/win32/api/memoryapi/nf-memoryapi-setprocessworkingsetsizeex) requests 138 MiB for this process. That leaves room below 150,000,000 bytes for brief overshoot. Windows can still commit more memory. No heap hard limit, periodic working-set flush, forced collections, global changes or changes to game processes are involved.

A 90-second offscreen combined trial exercised 31 page changes, the expanded widget and sensor logging. With the budget, the final working set was 136.5 MiB and private commit was 180.5 MiB. Without the resident budget these were 252.9 and 174.2 MiB. CPU averaged 0.37% in both. The 95th percentile update was 49.9 vs 42.0 ms and timer delay was 30.5 vs 29.9 ms. The first run with the budget counted 2,105 hard faults during sampling versus 4 on the second run without it. File cache warmth and test order can affect this result. This is a tradeoff, especially on slower storage. Offscreen runs cannot establish perceived smoothness.

To compare, repeat runs in both orders from the same directory. Set the test shell's KVO_SYSTEM_WORKING_SET variable to 1 to leave residency to Windows and remove the variable for the default. Settings → Reduce memory use controls the same preference for regular users after restart. Windows restrictions and existing hard limits take precedence.

```powershell
./tools/measure.ps1 -Executable ./KvoStava.exe -Seconds 90 -Repeat 2 -MaxResidentMB 150 -Scenarios hidden,thin,compact,gaming,work,dashboard,logging,navigation,combined -OutputPath ./measurements.json
```

### Interface pass

[Screen review and design plan](INTERFACE-PLAN.md). After the redesign, 354 isolated checks passed including keyboard inspection of chart samples, absent GPU values and persistence of the memory preference. A 90-second combined offscreen run with motion enabled reached 139.99 MiB peak working set and ended at 180.4 MiB private commit. CPU averaged 0.48%, update P95 was 58 ms and timer delay P95 was 30.5 ms. The earlier combined runs suppressed UI transitions in test mode. These numbers represent different runs, not a controlled estimate of animation cost.

The 1.0.1 package also passed the 150,000,000-byte lifetime working-set check across all nine scenarios in a separate short run (10 measured seconds per scenario). The maximum was 139.99 MiB. In the combined scenario the short run saw a 210 ms update P95 over only three measured updates, including first page visits. Compare against longer runs before drawing conclusions about startup and sustained use. The launch-state tests explicitly exercise both an unavailable adapter and a simulated NVIDIA adapter so results do not depend on the CI machine.

## Earlier verification · 14 December 2026

346 isolated checks passed on Windows x64. Home now links a game-specific VRAM shortfall to the dedicated-memory ranking. That ranking covers all adapters, so closing an app may release memory on another device. The estimate does not predict actual FPS. Warning access, localized controls and mascot selection have keyboard or render checks. Physical Narrator and mixed-DPI testing remain open.

[Export window](export.png) · Ctrl+E opens the six choices. Export checks cover interruption, locked files, overwrite conflicts, empty ranges, CSV and JSONL redaction and separate session, activity and incident fixtures. Ctrl+S saves a game profile or display period. File replacement protects individual writes. It cannot guarantee recovery of the last readings during a hard reset. These are diagnostic records and preferences, not game progress.

After process sampling changes, separate 40-second offscreen runs measured the following.

| Scenario | CPU | Working MiB | Private MiB | Managed allocations MiB/s |
| --- | ---: | ---: | ---: | ---: |
| Hidden | 0.14% | 203.0 | 133.7 | 1.06 |
| Compact | 0.28% | 244.3 | 174.4 | 1.10 |
| Dashboard | 0.31% | 248.6 | 191.4 | 1.12 |

A separate 120-second navigation run completed 41 steps at 0.25% CPU, 282.5 MiB working set and 213.2 MiB private. The 95th percentile UI update took 53.6 ms over 40 samples. This short run cannot establish long-term memory stability. This measurement predates the 1.0.1 residency policy.

## Earlier resource measurements

Offscreen Windows runs on a 16-logical-processor system. Each scenario started a separate process, warmed for six seconds and measured about 15 seconds. The table covers the integration build before final widget and copy refinements. CPU is a share of the entire machine. Memory is the final reading in MiB. The UI column is the 95th percentile of a small number of update calls, excluding compositor presentation.

| Scenario | CPU | Working set | Private | UI ms |
| --- | ---: | ---: | ---: | ---: |
| Hidden | 0.25% | 197.7 | 128.4 | 16.8 |
| Dashboard | 0.71% | 252.0 | 195.7 | 49.3 |
| Thin | 0.41% | 240.3 | 168.4 | 15.4 |
| Compact | 0.66% | 248.6 | 176.9 | 36.3 |
| Gaming | 0.70% | 252.3 | 180.0 | 26.8 |
| Work | 0.77% | 246.9 | 173.1 | 24.6 |
| Dashboard with logging | 1.36% | 243.1 | 180.9 | 24.2 |

Separate 65-second runs measured hidden at 0.14% CPU, 212.8 MiB working and 145.7 MiB private, and dashboard with logging at 0.31%, 255.6 MiB working and 191.9 MiB private. The short logging run exceeded 1% CPU. Working set exceeded the original 150 MB goal throughout. Deferred mascot previews and skipping inactive Home updates were included. Compare allocations during repeated navigation and visible rendering before drawing conclusions about leaks.

## Repeat the checks

From the repository in PowerShell 7 on Windows, run `./tools/verify.ps1` and `./tools/package.ps1`. Extract the ZIP into a new directory. Run `./tools/measure.ps1 -Executable <path-to-KvoStava.exe> -Seconds 120 -Repeat 2` for repeated measurements. Check the [release procedure](RELEASING.md) before publishing.

The UI suite renders at 96, 120, 144 and 192 DPI and checks minimum-size launch access. Render targets do not simulate moving a live window between different Windows scaling settings. Test actual 100%, 125%, 150% and 200% transitions, removal of a screen, restored widget placement, keyboard focus, Narrator and high contrast on physical displays. Test extended play and session recovery without deliberately crashing a PC.

Optional AI, direct hardware tuning and unrelated experiments in the [earlier plan](PLAN.md) remain outside section 11. No private device profiles, live logs or user screenshots belong in a release.
