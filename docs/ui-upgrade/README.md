# WHAT NOW · Windows UI upgrade

**Worker handoff · 14 December 2026 · Baseline 4a78bc3 · Native implementation · [QA status and captures](RESULTS.md)**

The goal is to answer three questions quickly. Can I launch this game while my work stays open? What is consuming resources right now? What changed after the session? A second-screen user should be able to read a warning, the limiting measurement and the next step from their seat.

## Start here

1. Open the [interactive concept](../design-preview/index.html) locally. Click a metric, scrub Monitor, sort a column, inspect a protected app and switch widget text size. It uses sample data. Its other destinations are sketches.
2. Read the [shared design and engineering contracts](CONTRACTS.md) before touching code. Use the [screen specifications](SCREENS.md) for layouts, actions and failure cases and the [verification matrix](VERIFY.md) for proof of completion.
3. Use the implementation table below alongside the open release gates in RESULTS.md. Record the owner, branch, dependency revisions and evidence in the change description. Check off the package only after the listed tests and its screen criteria pass. Each package includes production behavior, English and Bulgarian copy, keyboard access, tests and captures.
4. Use this plan for new UI decisions in place of the earlier [interface review](../INTERFACE-PLAN.md). Keep [existing capabilities and limits](../ROADMAP-VERIFICATION.md), [product behavior](../../README.md) and [release procedure](../RELEASING.md). If a picture and a rule disagree, preserve the product's safeguards, then follow the written contract, then the picture. Document deviations with a capture and reason.

## Design atlas

| Detailed screen | Companion layout studies |
| --- | --- |
| [Home](../design-preview/Home.png) · metrics, selected game, advisor, apps | [Setup, library, profile and confirmation](Launch.png) |
| [Performance](../design-preview/Monitor.png) · selectable history, comparison and rankings | [Health, diagnostics, sessions and export](Diagnostics.png) |
| [Review load](../design-preview/Review.png) · protected work and contributors | [Processes, protection, close confirmation and outcome](Investigate.png) |
| [Widget family](../design-preview/Widgets.png) · Glance, Compact, Gaming, Work | [Displays, settings, editor and widget menu](Controls.png) |

The four companion boards show content order and transitions. Each quadrant is a separate view. Fit native tables, radio groups, date ranges, switches and menus to the specifications. Avoid turning all controls into rows just because the boards compress them. Keep these assets and the HTML together when handing off. They are documentation only. Never ship the HTML, sample telemetry, game screenshots or a browser runtime inside the Windows client.

## Work sequence and owners

Built indicates code or baseline work is in place. QA includes tasks that require physical equipment and an independent tester. See the [evidence by package](RESULTS.md) for what has passed and what is still open.

Paths below are relative to [src](../../src). File names under UI omit the prefix. IDs denote work packages, not new runtime modules. High priority determines ordering, not scope. All packages are required for completion.

| Status | ID · owner | Depends on | Deliverable and implementation boundary | Proof |
| --- | --- | --- | --- | --- |
| Built | 00 · Integration | — | Establish clean baseline, inventory named controls, command routes, config files, captures and resource costs. Record failing checks separately. | V0 |
| Built | 01 · Shell | 00 | Theme.cs, Appearance.cs, Motion.cs, Mascot.cs, Shell.cs, Dashboard.cs, Dashboard.xaml shell/styles, Bootstrap.cs. Tokens, page hosts, work-area sizing, focus, global navigation, warning priority and reusable dialog defaults. | V1, V9 |
| Built | 02 · Telemetry UI | 00 | Extract pure resource formatting and timestamp samples from LoadDial.cs and Widget.cs RecordChart. Own new shared meter and time-series code. Provide adapters to old controls until consumers migrate. | V2, V3 |
| Built | 03 · Launch | 01, 02 | Home.cs, Setup.cs, Onboarding.cs, GameLibrary.cs, Performance.cs, Editing.cs, FrameSampling.cs, SessionState.cs and SessionController.cs. Implement S1–S3 including game discovery, confirmation and every session state. | V4 |
| Built | 04 · Monitoring | 01, 02 | LoadHistory.cs, Rankings.cs, Processes.xaml, ProcessWindow.cs, ProcessIcons.cs, ExtraMonitor.cs. S4–S5 and shared sortable tables, diagnostics and chart presenter. | V2, V3, V5 |
| Built | 05 · Review | 04 | Review.xaml, ReviewProtection.xaml, ReviewPanel.cs. S6, scope-aware entry, protection editor, freshness and outcome. Preserve Platform/AppClose.cs validation. | V5 |
| Built | 06 · Diagnostics | 01, 02 | Health.cs, HardwareHealth.cs, Issues.cs, CoolingPanel.cs, DiagnosticsWindows.cs, Exports.cs, ExportChoices.xaml. S7–S8, warnings, timeline, comparison and redaction. | V6 |
| Built | 07 · Displays | 01 | Displays.cs, DisplayReference.cs, MonitorCards.cs and ScheduleEditor.cs. S9, compatibility and scheduling. | V7 |
| Built | 08 · Widget | 01, 02, 04 | Widget.xaml, Widget.cs after 02 handoff, WidgetLayout.cs, WidgetModules.cs, WidgetEditor.cs, WidgetMenu.cs and WidgetLanguage.cs. S10–S11 including tray recovery, large text and all state combinations. | V8 |
| Built | 09 · Preferences | 01, 06, 08 | Preferences.cs and settings sections. S12, opt-ins, updates, theme, provider and memory choices. Wire editor and history entry points. | V6, V8, V9 |
| Built | 10 · Integration and accessibility | 03–09 | Complete cross-window routes, translations, automation names and focus. Remove superseded dials and duplicated rendering after the last consumer moves. Confirm stale handlers, obsolete keys and hidden polling are gone. | V1–V9 |
| QA | 11 · Release QA | 10 | Full regression, measurement, hardware checks, signed-off exceptions, refreshed user guide and README images, package smoke and rollback rehearsal. | V0–V11 |

**First integration checkpoint** — land 00, then 01 and 02. Demonstrate one shared reading for 1 GiB free of 8 GiB on Home, Review and Thin using a fixture before duplicating any layout. Confirm that a critical alert still wins and a missing sensor does not become zero. Do not stop at this checkpoint.

**Second checkpoint** — run 03, 04, 06 and 07 after their dependencies. Start 05 and 08 against the merged table/chart contract. Run 09 after the editor and export routes are stable. Finish with 10 and 11. Parallel work is possible only across independent files.

## Shared-file protocol

- One integrator owns Dashboard.xaml, Dashboard.cs, Bootstrap.cs, Shell.cs, DashboardTranslation.cs, Checks.cs and shared tool scripts. During 01 publish a map of existing named hosts and route delegates. Feature workers supply scoped XAML fragments and registration diffs to the integrator or take an exclusive edit slot. Do not independently rewrite the entire dashboard. Keep each merge buildable.
- 02 owns RecordChart until its extraction is merged. 04 owns the chart and rankings public surface. 03 consumes it on Home, 05 opens it for inspection and 08 hosts it in Expanded. 06 owns issue routing and supplies a testable issue snapshot to 03 and 08. 09 owns persistence of preferences, 08 owns widget module serialization. One owner per persisted value.
- In the partial Desktop class, search every name, translation and check before removing or moving a control. If a separate resource creates a new namescope, give that component its own lookup and registration. Avoid breaking existing window.FindName calls. Keep helpers internal and narrowly scoped.
- Each worker adds a dedicated check file or edits its allocated existing suite. Integrator wires new checks into RunChecks, merges capture cases and reviews all public labels. Changes to domain thresholds, launch policy, file formats or device writes require a separately documented reason and compatibility tests.
- Submit one independently revertible change per package or coherent substep. Keep legacy readers until upgrade and rollback tests pass. Do not clear user preferences to make layout tests pass.

## Acceptance and handoff

For each change include ID, actual files and named controls, before/after images at both dashboard sizes or widget presets, data source, empty/error evidence, keyboard path, translation coverage, command output, memory delta and any unverified cases. Keep raw machine data private. Use anonymized fixtures for published evidence.

A screen is complete when a user can finish its task, recover from unavailable data and return to the originating place without losing context. A static rendering, stub command, sample value or disabled placeholder does not close a package. A release decision requires the evidence in [VERIFY.md](VERIFY.md).
