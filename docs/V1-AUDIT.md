# KVO STAVA 1.0 scope and experience review

13 December 2026 · Local Windows build 1.0.0.0

## Decision

Keep this build in testing. The original conversation’s section 11 is the baseline. The later [delivery plan](V1-PLAN.md) narrowed it. The [older engineering roadmap](PLAN.md) lists additional experiments. Passing 250 checks establishes coverage of the assertions in the suite. It cannot establish release readiness.

## Original roadmap

| Stage | Working today | Outstanding |
| --- | --- | --- |
| 0.4 User experience | Overview advice, separate Health page, thin and compact views, contextual gaming and work panels, overflow menu | Single warning model for every surface, user-selectable modules, clear Monitor and History destinations, move game controls into Games |
| 0.5 Smart recommendations | Rule-based priorities, sustained pressure across four resources, app protection, confirmation and measured outcomes | Explain estimated benefit and uncertainty before acting, recognize real work such as builds and calls where reliable, retain issue acknowledgements, allow snoozing and show recovery |
| 0.6 Hardware compatibility | Windows adapter discovery and counters, shared memory awareness, battery, network and disk activity, available sensor sources | Discrete AMD and Intel telemetry and physical validation, laptop power and thermal behavior, live adapter changes, broader display and controller testing |
| 0.7 Diagnostics | Optional rolling logs, up to five recent Windows events with nearby samples, redacted export, GPU temperature baseline by power range | Automatic post-restart review, a navigable pre-incident timeline, driver and clock context, broader longitudinal baselines and trend comparisons |
| 0.8 Gaming intelligence | Per-title limits, conditional history-based cap suggestions, three draft presets and Auto | Source and confidence for game requirements, learning by device and game configuration, invalidation after system changes, complete intent profiles including picture and stability |
| 0.9 Distribution | Portable package, optional PowerShell installation with rollback, rescan, welcome banner, keyboard shortcuts, reduced motion, link to latest release | Guided priorities and opt-ins, version comparison, localization, assistive-technology testing and signing |
| 1.0 Public release | Documentation, Windows checks, build and archive workflow, isolated installation tests | Clean-account and language matrix, DPI and monitor transitions, repeatable overhead and soak tests, verified release automation and published signed build |

## Fix first

1. **Keep the widget trustworthy.** In UI/WidgetLayout.cs Thin hides StatusRow. In UI/Widget.cs ThinStatus uses session or battery text. The Gaming layout can also say Ready to play based solely on layout. Drive Home, every widget size, tray and mascot from the same prioritized issue list. Keep the highest-priority text and number of additional issues visible. Never hide a cooling warning behind a title or battery value. Keep high GPU utilization during a game neutral without corroborating trouble. Verify with cooling plus low RAM and VRAM, recovery, normal GPU saturation and missing sensors in all sizes.
2. **Label evidence honestly.** Games/Catalog.cs assigns 4 GiB to generic entries. UI/Home.cs presents positive Need values as estimates for the title. Show unknown for unprofiled titles and separate generic reserves from measured use. Show the data source and age. Clear learned caps when relevant device or settings context changes. Verify unknown titles, shared graphics and stale history.
3. **Measure app overhead.** A 20-second live sample averaged 0.35% of total CPU and showed 316 MiB working set and 305 MiB private bytes at the end. The earlier memory target was below 150 MB. The sample does not isolate a cause or demonstrate a leak. Repeat cold and warm runs with dashboard hidden, open, each widget mode and logging enabled or disabled. Check image caches, repeated navigation and process updates. Record working set, private bytes, CPU and update latency.

## Interface acceptance criteria

| Surface | User-facing change | Pass condition |
| --- | --- | --- |
| Home | One recommendation with evidence, selected game and one main action. Merge first-run prompts. Put advanced overrides behind game preferences. | At minimum width the recommendation, action and four readings remain visible without scrolling. No competing prompts or duplicate review actions. |
| Widget | One control for size and another for content. Expose both in Settings and the menu. Add optional metrics and ordering. | The same selection survives restart. Moving to a different scale or losing a monitor preserves access to the menu and critical warnings. |
| Monitor and Review | Align numbers and units, distinguish available memory from utilization, show pressure duration, stable rows and protected work. | No row moves under a pointer. Keyboard users can inspect or protect an app. Old data disables close actions. Show outcome or explain missing evidence. |
| Games | Show a consistent cover or deliberate fallback, preferred profile and readiness on each tile. | Users can distinguish launch-only titles, suggested caps and observed FPS without hovering. |
| Health and History | Separate current problems, past events and technical sensor detail. Replace the duplicate empty Activity messages with one explanation. | Users can open a warning, inspect evidence and see when it resolved. An unexpected restart never asserts a cause. |
| Displays | Keep live monitor cards. Connect each card to its own setup and distinguish live, scheduled and unsaved brightness. | A new user can enable one screen, identify the active period and undo a change without touching another monitor. |
| Settings | Group appearance, widget, monitoring, privacy, startup and updates. Explain unavailable controls inline. | A first-time user can find every permission and reverse it. Keyboard focus stays visible throughout. |

## Motion and readability

Keep the existing mascot palette, restrained header tint and gauge transitions. Use tabular numerals, stable column widths, clear text labels and sufficient contrast across all themes. Reserve animation for a meaningful state change. Crossfade a changed recommendation once in 150–200 ms. Keep urgent text immediate and stationary. Avoid pulsing, repeated fades on sample ticks and motion during row selection. Windows reduced motion or the app switch should disable decorative motion while leaving status legible.

Inspect live transitions at 100%, 125%, 150% and 200% Windows scaling, keyboard-only navigation, Narrator and high contrast. Static captures cannot validate motion, focus order or screen-reader output.

## Evidence boundaries

Reviewed dashboard, game list, displays, settings, activity, performance, health, review and widget captures alongside the WPF code, tests, release workflow and plans. Several captures use fixtures. No live game, fan curve, display setting or application setting was changed for this audit. The original optional AI and vendor-specific automation ideas remain separate from the core release gates.
