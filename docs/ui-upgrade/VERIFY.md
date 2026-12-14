# Implementation and release checks

[Work plan](README.md) · [Design contracts](CONTRACTS.md) · [Screen specifications](SCREENS.md)

See [native build results](RESULTS.md) for this run. No item below is marked passed by prototype screenshots. Record pass, fail or blocked with evidence, revision and environment per row. Use deterministic synthetic inputs for screenshots that enter the repository. Never publish real usernames, project paths, process lists, hardware identifiers or raw test folders.

## Reproducible Windows checks

Use PowerShell 7 from the repository root with .NET 10 on an interactive Windows desktop. Run on the unchanged baseline and the candidate on the same host. Do not mix benchmark and verification runs. Choose separate output folders per run.

```powershell
./tools/verify.ps1
if (-not $?) { throw 'Verification failed' }
$bin = (Resolve-Path 'src/bin/Release/net10.0-windows/win-x64').Path
$captures = Get-Content -LiteralPath (Join-Path $bin 'test-result.log') -Raw
$captures = $captures.Trim()
Get-Content -LiteralPath (Join-Path $captures 'Test-result.txt')
Get-ChildItem -LiteralPath $captures -Filter '*.png'

$run = Join-Path 'artifacts' ('ui-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $run | Out-Null
$scenarios = 'hidden','dashboard','thin','compact','gaming','work','logging','navigation','combined'
./tools/measure.ps1 -Executable (Join-Path $bin 'WhatNow.exe') -OutputPath (Join-Path $run 'measure.json') -Scenarios $scenarios -Seconds 65 -Repeat 3 -MaxResidentMB 150
```

[verify.ps1](../../tools/verify.ps1) restores tools, checks formatting, style and analyzers, builds Release with warnings as errors, runs the isolated /test harness and checks tracked files. Add assertions to the existing check suites under src and ensure RunChecks actually invokes them. Keep the 90-second test timeout in mind. Use a separate opt-in capture pass for an expensive full matrix. Inspect the emitted PNGs as well as the check count. An off-screen render cannot establish physical readability, focus behavior or correct hardware writes.

[measure.ps1](../../tools/measure.ps1) measures lifetime working set, including startup. The configured threshold is strictly below 150,000,000 bytes for every measured run. Do not compare end-of-run MiB to decimal MB. Retain the JSON on failure. Compare private commit, CPU, peak and ending working set and UI update P95 by scenario, including the motion-enabled combined run. Compare medians on identical hardware and investigate regressions over 10% or sustained growth across repeated navigation. Record any pre-existing budget miss and its owner. A baseline miss does not relax the gate. Keep raw measurements out of Git.

## Evidence matrix

| ID | Owner and suite | Minimum checks and expected outcome |
| --- | --- | --- |
| V0 | 00, 11 · Checks.cs, Bootstrap.cs | Record revision, tools, DPI, locale, adapter availability, current routes, control names and config schema. Preserve baseline report and comparable captures. Log pre-existing failures. Confirm XAML resources load in test and published builds. |
| V1 | 01, 10 · RoadmapChecks, LanguageChecks | Traverse all destinations including profile, owned dialogs and tray. Confirm selected state, shortcuts, restored focus, scroll and return path. Check minimum and short work areas. No cropped essential values, covered controls, inaccessible footer or unexpected horizontal scrolling. |
| V2 | 02, 04 · new presentation checks, WidgetChecks, ReviewChecks | Inject 1 of 8 GiB free, 0 free, all free, valid zero CPU, negative, NaN, missing total, over-capacity, unknown and delayed samples. Assert fraction, units, accessible phrase and no false Normal. Compare all four surfaces and reordered modules. Verify system use, group allocation and current game fit remain distinct. |
| V3 | 02, 04 · chart checks, RoadmapChecks | Use irregular times, fewer than 31 readings, a single-sensor gap, device change, suspend, range switch, flat line and two identical adjacent samples. Assert exact time/value and correct current, mean, peak. Stationary mouse updates on tick. Keyboard pin survives two updates and buffer eviction. Escape returns live. Ensure hidden charts stop drawing. |
| V4 | 03 · StateChecks, GameIntelligenceChecks, RoadmapChecks | Exercise all setup steps, skip, denied settings, zero titles, manual add, search, favorite, all six goals, unsupported profile, unknown requirement, failed capture provider, saved versus temporary cap and all eight session states. Simulate timeout, reopen, restore success and failure. External sessions perform no writes. Recovery blocks a second launch. |
| V5 | 04, 05 · ProcessChecks, ReviewChecks | Test hundreds of PIDs, sort numeric extremes, missing icons, blocked processes, same-name workers and stale list. Inspect, pause, refresh, return. Exercise protection persistence, defaults, unreadable file and cancellation. Simulate PID reuse and target change during consent. Verify exactly one valid normal close request, zero on failure. Exercise partial and missing outcome samples. Use mock windows only. |
| V6 | 06, 09 · HardwareChecks, ExtraMonitorChecks, ExportChecks | Test simultaneous alerts, snooze expiry, acknowledgements, new occurrence, critical sound opt-out, unavailable board data, empty and failed event query, incident timeline, incompatible sessions and missing logs. Stub ping/disk results. Validate six export kinds, ranges, counts, UTC where applicable, extension checks, no writes into app directory, redaction, cancellation, denied write, retry and no prior file loss. |
| V7 | 07 · HardwareChecks, StateChecks | Simulate mixed SDR/HDR, DDC timeout, permission denial, display loss during edit, duplicate model names, changed order and reference mismatch. Verify periods, midnight rollover, override, resume, save, restore and recovery. No write to an unrelated screen. Perform supported live tests only on a designated test display with original settings recorded. |
| V8 | 08 · WidgetChecks, StateChecks | Run Thin, Compact, Expanded × Adaptive, Gaming, Work × standard and large text. Test all ten modules, reorder/hide, selection and preview cancel, simultaneous alerts, blocked sensors, click-through and tray unlock. Check legacy nine-field settings, malformed data, monitor disconnect, negative coordinates, edge resize, 55% and 100% opacity, pin and restart. Verify no focus stealing. |
| V9 | 01, 09, 10 · LanguageChecks and manual | English and Bulgarian, five mascot themes, Windows high contrast and reduced motion. Tab, Shift+Tab, Enter, Escape, arrows, shortcuts and menu mnemonics. Use Narrator for readings, chart, issue count, process headers, protection and confirmation. Check text contrast targets 4.5:1 normal and 3:1 large, meaningful controls/focus 3:1. Check at rest and over bright wallpaper. Provide an opaque text backing if needed. No duplicate tick announcements. |
| V10 | 10, 11 · Benchmark.cs | Record all nine measurement scenarios. Repeatedly switch pages, open/close Review and editor, move widget between monitors, exercise animations. Confirm no growing subscriptions, unbounded collections, extra polling, UI stalls or working-set gate breach. |
| V11 | 11 · packaging and task validation | Perform end-to-end tasks below, verify local package with existing scripts, isolated install/upgrade/rollback and previous preferences. Record physical coverage separately for dedicated/integrated adapters, hybrid laptop, battery and display capabilities. Any unsupported or untested case stays explicit. |

## Capture checklist

Use existing Play, HomeMinimum, SmallPlay, Setup, Games, Performance, Monitor, Health, Activity, Screens, SmallScreens, Settings, LowerSettings, Review, ReviewMinimum, Processes, Export and Widget capture names as anchors. Add fixture captures that distinguish every important new state.

| View | Capture at minimum |
| --- | --- |
| Dashboard | 1120 × 800 and 910 × 620 DIP. Include fit-only warning, high-priority issue, no game, active session and restore pending. |
| Monitor and Review | Warm-up, spike pinned, missing series, memory-only scale, sortable data, protected, stale, confirmation and measured outcome. |
| Diagnostics and preferences | Unsupported hardware, partial history, export preview, display edit, failed save and large localized labels. |
| Widget | 318 × 86, 318 × 192, 368 × 432 plus resized and large text. Include dense Bulgarian, missing sensor, external game, warning plus count, menu and editor. |
| Real desktop | 100%, 125%, 150% and 200% Windows scaling, including 1366 × 768 at 125%, two unlike DPI monitors and a disconnected target. Note physical pixels and DIP separately. |

Inspect actual render bounds and text clipping after layout. Do not approve a changed capture by regenerating a baseline without review. If a hardware case is inaccessible, name the gap and test fixture coverage separately.

## Task-based sign-off

Use a fresh tester where possible. Record the observed answer, steps, hesitations and time. Proposed usability targets follow.

1. Show Home for five seconds. The tester identifies the limiting resource, differentiates proposed cap from measured FPS and locates the next action without opening a tooltip.
2. From their normal second-monitor viewing position the tester reads GPU, available or used VRAM with the right meaning, the active issue and the gaming FPS. Repeat with the larger preset.
3. Starting with a warning, reach the relevant app list in one action. Identify which app is protected, inspect it without closing it and return to the same selection.
4. Pin a spike, wait through two samples, explain what is historical and return live. Compare two matching sessions and explain why an incompatible one is excluded.
5. Enable click-through in a test profile, unlock from the tray, change monitor, restart and recover the same readings. Repeat without a mouse where supported.
6. On test fixtures walk through preview, cancellation, managed launch, restore, failed recovery and monitored-only external play. Confirm every step explains what changes and how to recover.

## Rollout and rollback

- Integrate each package behind existing routes. Keep a working release baseline and fixture copies of configuration. Before removing adapters, test both fresh and upgraded profiles. Recheck that the installer excludes design assets and benchmark logs.
- Follow the [release checklist](../RELEASING.md) for a local unsigned test archive and isolated install. Do not publish, sign or change a user's installed copy as part of this plan. Keep public release approvals separate.
- Block rollout on wrong values, clipped critical actions, accidental settings writes, broken protection, failure to restore, unrecoverable click-through, privacy regressions or failed required checks. Record residual limitations and owner.
- On regression stop rollout, allow active sessions to restore through the supported path, preserve recovery records and restore the last verified package in the isolated environment. Never delete recovery files to clear a warning. Verify older settings and new optional preference fallback. Revert the affected package in reverse dependency order if needed and rerun its matrix plus integration checks.

### Evidence entry template

```text
Package / owner / revision / dependencies
Files, named controls and state transitions changed
Environment, scaling, language, theme, hardware and test fixtures
Before and after captures, automation results and exact commands
Performance comparison and fallback or rollback evidence
Unverified cases, blockers, responsible owner and next test
Reviewer / date / disposition
```
