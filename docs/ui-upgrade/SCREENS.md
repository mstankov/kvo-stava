# Screen specifications and task flows

[Work plan](README.md) · [Shared contracts](CONTRACTS.md) · [Verification](VERIFY.md)

Use the reference images at native resolution. Text and spacing may reflow. Preserve the order of information, decisions and feedback. All displayed games, readings, providers and outcomes in these pictures are examples. Read live availability, policy and session state before selecting copy or enabling actions.

## S0 · Shell and navigation · 01

At 1120 × 800 use an approximately 184–200 DIP rail, 24 DIP content inset, title and contextual shortcut, then one vertical content flow. Group Home and Games, then Monitor, Review load, Health, Displays and History. Place widget configuration and Settings near the bottom. Keep the mascot and app name, quiet load summary and accessible build information. Relocate persistent version/credit to About where space is scarce. Show the top actionable issue and count once, with access to all issues. Preserve display-management status and operation feedback without a footer covering content.

At a narrow window collapse to a 64–72 DIP rail with accessible names and tooltips. At 910 × 620 reduce section gaps and art height before reducing values. Below the existing minimum, clamp window limits to the active screen's usable area transformed into DIP, allow the rail to scroll, reflow measurements into two columns and collapse imagery. Use measured content width including scrollbar, not resolution alone. Keep warning and primary action in view. Let lower detail scroll. Check owned dialogs too. Recompute on DPI, work-area or monitor changes without resetting scroll or unsaved edits.

**Pass** when keyboard users can reach every destination, identify selection, open Review or a dialog and return to the same control. At 910 × 620 all four default values, active advisory and launch choice are readable without scrolling.

## S1 · Guided setup · 03

![Four companion layouts for setup, library, profile and launch consent](Launch.png)

Keep the existing four steps with progress, Back, Continue, Skip and a final Apply summary. Step 1 leads with monitoring availability and what stays unchanged. Move CPU topology, adapter, driver, sensor source, disk and network data behind Hardware details. Step 2 offers Keep current and supported goals only for an eligible selected game. Otherwise explain how to choose one later. Step 3 stages widget visibility, Windows startup and optional local log storage with the existing names and storage disclosure. Link to protection and explain separate display and sampling setup. Step 4 compares pending and current choices. Never infer consent from navigating forward.

**Pass** when skipping makes no new optional changes, backing up retains staged values, unavailable startup is explained, an individual failure names what failed, and setup can be rerun from Settings without overwriting unrelated preferences.

## S2 · Home, launch and session lifecycle · 03

![Overview design](../design-preview/Home.png)

1. Display GPU, CPU, VRAM and RAM in a single shared strip with equal columns. Show name, number, used track and secondary data. Identify the source of temperature and power. Click or activate a metric to open Monitor focused on that resource.
2. Place the game title and cap on the left of the launch surface with a readable art crop on the right. Fall back to initials. Keep Change game, Smart Launch, Launch unchanged and Edit profile. Put the one-launch override behind a labeled expander. Show whether limits are supported, which settings are temporary and when they restore. Never imply a predicted frame rate.
3. Put game fit and action next to launch. Example wording — “3.9 GiB available. This game may need 5 GiB, about 1.1 GiB more.” Distinguish all-adapter allocations from selected adapter capacity. If requirements are uncertain, say so. If an actionable sustained-load issue exists, open Review with that resource. For a fit-only warning, open the relevant sorted app/process list even if no sustained issue exists. Label that action “View VRAM usage”. Never show an empty recommendation list for this path.
4. Show top grouped background apps in the same column order as readings. Default sort by the implicated resource, otherwise remember the user's sort for this window. Mark protected work. Expose All processes and Review load separately. Preserve any higher-priority recovery and hardware issue actions.

| CurrentState | What Home and widget must do |
| --- | --- |
| Empty | Keep monitoring. Offer discovery and manual Add game. No invented cap. |
| Ready | Show proposed cap and estimated fit. Launcher-only titles use Open launcher and suggestion language. Confirm managed changes with the actual method, cap, background limit if applicable, frame provider, backup and restoration. Cancel is safe. |
| Preparing | Show progress, block duplicate launches and conflicting profile edits. Surface preparation failure and recovery. |
| Waiting | Show remaining time and link to Cancel in History. Never assume a launcher means the game has started. |
| Playing | Identify tracked game, active cap and measured FPS separately. Show optional frame times, lows and capture coverage. Explain disabled or unsupported sampling. |
| Closing | Show actual restoration countdown. Resume tracking on reopen. Confirm successful restoration. |
| External | Identify monitoring only. No applied cap, mutation or restore promise. |
| Recovery | Lead with pending restore and open History recovery. Keep launch blocked until the existing session guard clears. Preserve pending backup and error information. |

**Pass** when a user can tell available capacity, limiting resource, estimated game need and proposed change before approving, and can trace any managed session to its restore outcome. Exercise all eight states on both surfaces.

## S3 · Games and profile · 03

Use the Launch board above for structure. Keep installed count, manual add, rescan, search, recent, favorites and launcher discovery. Prefer a responsive grid of local banners, titles and a single game-specific fit summary. Switch to a list if two legible cards no longer fit. Show system availability once. Show distinct selected, focused, favorite, missing art, scanning, no games, no matches, unsupported and failed-discovery states. Keep search and selection when returning from edit. Make favorite toggling independent from launching.

Show selected display, refresh/HDR, observed FPS where valid and estimated requirement with confidence. Present six mutually exclusive goals with short tradeoffs. Auto adapts, Picture quality prioritizes resolution, Stable frames targets consistency, High refresh favors responsiveness, Multitask keeps headroom and Quiet play reduces power demand. Use existing calculation paths in Games/Policy.cs and the actual profile mapping. Expand for FPS limits, automation and frame sampling/provider controls. Distinguish preview, one-time override, saved preference, reset and installed behavior. Keep the primary-display eligibility explanation. Explain unsaved changes on navigation. Ctrl+S saves only the current editor.

**Pass** when editing a saved profile, applying an override and launching unchanged have independent, observable results and invalid input cannot replace a known-good profile.

## S4 · Monitor and diagnostics · 04

![Monitor design](../design-preview/Monitor.png)

Keep the same strip at the top. Below it place the selected chart, labeled series, duration switch, inspection status, average and peak. Implement C4 including pinned samples. On GPU/CPU show both series with selected series solid, foreground and first in the legend. For memory show only the selected measurement and actual capacity. Follow with the grouped sortable table and the All processes route. Keep live rankings explicitly labeled during historical inspection.

Under Diagnostics, group adapter selection/identity, source, driver, dedicated/shared memory, engine activity, busiest logical processor, memory commit, battery/power, temperature, clocks, disk and network throughput. Label unavailable or stale sources and units. Keep disk health user-triggered with pending, no provider and failure states. Validate host input before the five-ping test. Show replies and latency, including timeout/blocked or inconclusive results. Never run network tests on navigation.

**Pass** when a user can select a resource, inspect a spike, read the same value after two new samples, return live and identify the current largest contributor. One missing series leaves the others intact.

## S5 · Rankings and All processes · 04

![Processes, protection, close request and follow-up layouts](Investigate.png)

The compact process study represents hierarchy. Implement the full table with name/icon, PID, GPU, CPU, VRAM and RAM columns, units and sortable headers with accessible direction. Use grouped executable names and worker counts on summary surfaces, individual PIDs in All processes. Expose differences between background exclusions, all rows and system totals. Explain CPU normalization, busiest GPU engine, potentially overlapping working sets and cross-adapter VRAM in Details.

Search by name or PID, show matched count, preserve sort, pause/resume and show the frozen time. Keep a selected process stable during refresh. Allow Clear search, missing icon fallback, restricted process, no results and vanished target states. Use Escape to dismiss. Keep separate widget and dashboard rankings. At narrow widths retain name and selected metric, expose all others via row details or table scrolling.

**Pass** when sorting by each raw numeric field, filtering, pausing and opening from a widget or dashboard preserve the intended metric and never substitute a different process.

## S6 · Review load, protection and recovery · 05

![Review load design](../design-preview/Review.png)

Keep the shared readings followed by sustained resource, duration, observation window and last refresh time. Each recommendation shows app, dominant usage, protected state and one concise next step. Inspect opens supporting measurements, worker list, app-specific advice and qualified potential savings. Let users view recent outcomes. A protected badge is informational. Manage protection through the editor, never a one-click silent removal as in the mockup.

- Keep executable-name matching, case-insensitive deduplication, editable list, defaults, Save and Cancel. Explain scope across projects with the same executable name. If storage is unreadable, preserve the original, explain recovery, and require explicit confirmation before replacement. Reject malformed entries without dismissing the editor.
- Preserve ListCurrent, freshness, target eligibility, Resolve before confirmation and ConfirmAndRequest revalidation. A stale list disables close and offers Refresh. A confirmation names the app and PID, requests one normal window close and warns about unsaved work, downloads and calls. Default to keeping it open. Do not promise other windows stay open. No bulk or forced close.
- During follow-up disable duplicates, show save-prompt guidance, compare measured before/after in matching units and distinguish missing evidence, still running, changed load, completion and failure. Never infer causation or exact savings. Respect the original measurement and protection logic even when reopened.

**Pass** when a protected, stale, replaced, cancelled or unresolved target produces no request, and the fixture for a valid confirmation produces exactly one request and a measured result.

## S7 · Health, cooling and incidents · 06

![Health, diagnostics, session comparison and export studies](Diagnostics.png)

Lead with simultaneous active issues by priority and duration. Provide Inspect, acknowledge this occurrence, and 15-minute snooze only for eligible lower-severity advisories. Keep optional critical sound and preserve alert transitions in History. In a healthy state indicate coverage rather than certifying unobserved hardware. Keep a compact system summary and route detailed live analysis to Monitor.

Show current temperature and sensor source separately from history collection, power, reported fan speed, board sensors, missing providers and reference comparison at similar power. Label unknown baseline and insufficient coverage. Preserve cooling setup/help. In System incidents show actual loading, refresh, empty, query failure, last seven days and up to five events. Open an event with the preceding recorded readings, boot-time caveat and report action. Missing logs should explain how to enable future recording.

**Pass** when a current sensor can coexist with incomplete history without contradiction, multiple issues remain reachable, and clearing or snoozing one cannot hide a critical one.

## S8 · History, comparison and export · 06

Separate Sessions, Activity and Issues with entry points for system events and active recovery. Keep the timestamp, outcome and relevant destination for each row. Pin restore and waiting-session actions above passive chronology. Remove unrelated live stats. Explain each empty state with a concrete next step. Select two completed comparable captures, show both values and differences for supported measurements only. Identify mismatches rather than silently mixing settings or machines.

Export by subject then valid format. Map incidents, sessions, issues and activity to TXT. Map sensor readings to CSV or JSONL. Offer 15 min, 1 h, 24 h or all saved only where supported. Show actual coverage, eligible row count and a content-specific privacy summary computed from the same filtered data as Save. Preserve numeric sensor exports with UTC timestamps, exclusions and existing redaction. Avoid a second unbounded read. Handle logging off with prior records, no matching rows, invalid destination, cancellation and retry.

**Pass** when the saved row set agrees with preview, excluded fields stay excluded and no opt-in changes as a side effect of visiting or exporting.

## S9 · Displays and schedule · 07

![Display schedule, settings, editor and menu studies](Controls.png)

Group screens by stable device identity, show primary, model, resolution, refresh, HDR and management status. Place SDR white in nits for HDR and brightness percent for SDR beside each value. Show unavailable, unsupported, unmanaged and failed reads explicitly. Save comparison/reference is distinct from enabling management or saving a schedule. Highlight changed resolution, refresh and HDR against the reference.

Set up focuses the matching device row. Show Automatic, Hold selected period, Pause changes and Resume, current effective period and next transition when automatic. Retain four editable periods, start-time validation, per-screen controls, save/dirty feedback, Ctrl+S and restore. Keep slow DDC queries asynchronous. Preserve edits on refresh or hot-plug and require remapping if identity changes. Never apply values to a replacement by ordinal.

**Pass** when mixed HDR/SDR, unavailable device, hot-plug, invalid time and failed write cases leave the displayed state truthful and user edits recoverable.

## S10 · Widget family · 08

![Four widget designs](../design-preview/Widgets.png)

Use the four pictures as separate windows at real size. They are previews, not a simultaneous desktop overlay. Keep WidgetPresentation (Thin, Compact, Expanded) independent of context (Adaptive, Gaming, Work) and text size. Preserve the existing layout enum/index mapping and saved dimensions. Report actual presentation in the editor.

| Presentation | Required anatomy | Responsive behavior |
| --- | --- | --- |
| Glance (existing Thin) | Header, issue slot, four default values and one track each. No miniature dials. | Retain 318 × 86 compatibility. At minimum drop decorative chrome and reduce gaps. Reserve space for the priority alert. Wrap custom readings into measured rows without silently switching mode. |
| Compact | Glance plus selected top contributor, Review and access to Trend and All processes. | At 318 × 192 show at least one contributor. Reveal up to three when space allows. Preserve selector and menu access. |
| Expanded Gaming | Title, measured FPS first, 1% low, frame time with correct statistic, cap and GPU temperature, meters and shared trend. | At 368 × 432 favor session data, collapse optional panels into a switch. At larger sizes permit the combined chart and process view. |
| Expanded Work | Readings, dominant apps, relevant memory or usage values and protection status, trend toggle. | Keep app names and primary value readable. Drop secondary columns first. No duplicated background summary. |
| Larger readings | Two pinned resources, larger values, accessible full details and alert. | Keep the standard list intact on return. If fewer than two are enabled show only available choices. Never hide a critical warning behind customization. |

Adaptive follows actual state, including idle/ready, managed gameplay, external game and pending recovery. Gaming selection alone cannot imply a running session. Show the game name once. Respect module visibility, order and the optional context card. Distinguish a missing FPS provider from zero FPS. A warning takes precedence over branding, includes the affected resource and count of further issues, and opens the relevant surface. Test long Bulgarian labels and all ten readings.

**Pass** when every preset is legible, every state can be identified with color removed, and the widget can remain passive on a second monitor without stealing input.

## S11 · Widget editor, menu, placement and tray · 08

Use the Controls board. Show a live local preview of staged changes with target width/height, view, context, readable text size, opacity and destination screen. Support drag and keyboard Move up/down for GPU, CPU, VRAM, RAM, battery, disk, network, GPU temperature, power, fan, monitor and context panels. Keep defaults, Apply and Cancel. Reuse module readers/writers. Suppress optional animation in the editor and never subscribe to a second meter.

Group menu items under View, Actions and Window. Retain size presets, Customize, launch and next profile, Games, Dashboard, current issues, Health, Review, brightness state/setup, pin, opacity, next display, click-through and Hide. Keep the keyboard menu and issue shortcuts. Make the tray and dashboard unlock instructions visible before pass-through. Distinguish closing to tray, hiding widget, restoring displays and exiting. Preserve session guards.

Use the actual monitor work area including negative origins. Convert pixels to DIP consistently. Clamp the resize grip against remaining width and height from the current origin, then re-clamp position after fit and on release. Handle lost monitor, taskbar changes and mixed DPI. Keep the nine-field layout record and existing opacity range 55–100%. Thin/Compact/Expanded are currently inferred at 192 and 370 DIP. If adaptive content crosses a boundary, persist explicit preset intent separately, infer legacy intent once and avoid oscillation during LayoutHud. Preserve debounced saves and last expanded height.

**Pass** when restart, restore defaults, cancel, edge resize, screen removal and click-through recovery work without clearing the user's layout.

## S12 · Settings, appearance, help and lifecycle · 09

Order sections by task. Widget, Monitoring and recording, Notifications, Startup and behavior, Appearance and language, About and help. Show immediate versus staged changes. Preserve widget visibility/size/pin, logging disclosure, frame provider selection, notifications and critical sound, sign-in permissions, reduced memory preference and restart guidance. Keep animation controls, five mascot previews and English/Bulgarian selection. Lazy-load large previews. Rerun setup, open guide, check GitHub manually including preview versions and view releases. Provide progress, offline and retry states. Do not download executables automatically. Put Restore displays and exit in a separate clearly labeled area with current-session guard.

**Pass** when settings survive restart, failed writes roll back the visible switch with guidance, changing appearance reaches open windows, declining opt-ins remains effective and ordinary navigation makes no update request.
