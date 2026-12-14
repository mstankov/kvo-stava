# Shared design and engineering contracts

[Work plan](README.md) · [Screen specifications](SCREENS.md) · [Verification](VERIFY.md)

These are proposed implementation decisions for a Windows desktop upgrade. Existing symbols below are integration points. Proposed types and token names are examples. No new UI framework, permanent service or telemetry provider is required.

## C1 · Native application boundary

- Keep .NET 10 Windows x64, WPF and WinForms tray support. [Project file](../../src/KvoStava.csproj) embeds UI/*.xaml with logical file names and disables default page compilation. [Bootstrap](../../src/UI/Bootstrap.cs) loads Dashboard.xaml from the assembly using XamlReader. Keep XAML resources at that depth with unique basenames or explicitly extend the project and exercise resource loading in the published build. No assumptions about generated fields, x:Class handlers or automatic resource merging.
- Apply theme resources before loading windows. Prefer simple WPF Grid, Border, TextBlock, Button, RangeBase, virtualized tables and reusable lightweight drawings. Reuse styles for generated controls too. Initialize once in Bind methods, update changed text/brush/geometry in Paint or Refresh. Remove subscriptions when windows close. Do not construct the full tree on each sample.
- Retain the dashboard route IDs in Dashboard.Tab. 0 Home, 1 Displays, 2 History, 3 profile under Games, 4 Games, 5 Settings, 6 Health, 7 Monitor. Guided setup remains its own flow. Review is an owned window via OpenReview, not a renumbered page. Widgets in the rail opens configuration/preview. Header action remains Show widget, Focus widget or Unlock widget according to state. Make the two actions distinct in copy and automation.
- Give entry actions a small context record with origin window, resource ID, optional app filter, optional incident/session key and return focus. Map the selected resource explicitly at boundaries. Preserve search, sort, filter, scroll, keyboard focus and chart selection on return where valid. Never use translated labels as IDs. Re-evaluate the selected entity if it disappeared.
- Keep one timer and the current sampling pipeline. Bootstrap ticks every 250 ms and samples after 12 ticks in normal use. Widget movement and coalesced saves can use the existing quicker tick. Do not poll devices per control. Preserve the existing asynchronous device, scan and update paths. Ignore late responses from an older screen, adapter or query. Avoid blocking the dispatcher on disk or network requests.

## C2 · Visual tokens

Use Windows logical units (DIP), Segoe UI with native fallbacks and tabular lining figures for comparable numbers. Prefer application resources and DynamicResource, including menu, popup and generated controls. Extend Theme.cs deliberately across every palette and the high-contrast fallback. Do not reuse a single Accent brush for identity, selection, chart series and warning severity.

| Role | Default | Application |
| --- | --- | --- |
| Canvas / rail / surface | #111419 / #16191F / #1A1E25 | Quiet background, fixed navigation, grouped content |
| Input / rule / track | #22272F / #30353D / #373D47 | Inputs, decorative separators, meter trough. Add a stronger outline where needed for control recognition. |
| Primary / secondary text | #F5F7FB / #A8B2C0 | Main label and supporting information |
| Action / ink / active nav | #63EFCB / #08241C / #213932 | Primary button, foreground, selected destination |
| GPU / CPU / VRAM / RAM | #60E7C7 / #B2A1FF / #FFBF69 / #82BFFC | Stable series identity in all standard themes. Always show a label. |
| Advisory / critical / success | #FFBF69 / #FF858B / #63EFCB | Pair with explicit text and icon. Use a tinted band for urgent context. VRAM color alone never signals a warning. |
| Focus | #F5F7FB outer, #111419 gap | 2 DIP ring separated by 2 DIP gap. Must remain visible over filled actions, chart and selected tab. |

- Type ramp — page 28–30 semibold, section 19–21, body and buttons 14–16, secondary 13–14, primary readings 32–36 with 24–28 compact fallback, units 15–17. Widget labels 12–14, readings 20–24, large 28–34, gaming FPS 38–44. Preserve units and decimal separators with locale-aware formatting. No scaling down an entire screen via Viewbox.
- Use 4 DIP increments. Typical content insets 24–32 desktop, 16 compact, 12–18 widget. Section gap 16–24, related controls 8–12, panels 12–16 corner radius, buttons 8. Targets 36–42 high desktop and at least 30 for frequent widget actions. Expand hit surfaces independently of 16–20 DIP glyphs. Reserve space for changing digits.
- One primary action per decision group. Distinguish hover, pressed, selected, focused, disabled with reason, in-progress, success and failure. Show confirmed state only after the operation succeeds. Provide persistent inline text for failures and next steps. Never make a tooltip the only way to learn why a control is unavailable.
- Keep all five mascot sets and four load expressions. Mascot tinting may affect chrome and selection. Leave readings stable as load changes. Keep brief transitions around 120–180 ms for nonurgent changes, no continuous decorative motion. Respect the app and Windows motion switches, high contrast and critical alerts immediately. Verify actual contrast for text, controls and focused states in every theme.
- Use native glyphs or original geometries with fallback text. Existing local game artwork and initials are runtime inputs. No dependence on online assets or screenshot crops.

## C3 · One reading model

Create a pure mapping from one sampled snapshot to reusable display records. Suggested fields below are not current APIs.

```text
ResourceId = Gpu | Cpu | Vram | Ram
Reading = { id, sampledAt, sourceId, quality, used, total?, available?,
            usedFraction?, unit, severity, duration?, sourceLabel, availabilityReason? }
Quality = Sampling | Live | Delayed | Unavailable | Paused
```

| Input | Display and formula | Edge behavior |
| --- | --- | --- |
| data.Valid, data.GPU and data.CpuAvailable, data.CPU | percentage used, fraction = percent / 100 | Accept finite 0 through 100. Keep busiest thread and process engines separate. |
| data.VramAvailable, data.Free, data.Capacity | dedicated VRAM used = capacity − free | Same adapter and unit, positive capacity, free within range. |
| data.RamAvailable, data.Ram, data.TotalRam | system RAM used = total − available | Honor availability even if a cached total exists. Label available memory as available. |
| ProcessSnapshot / Workload | app-level usage in percent or MiB, display GiB for large amounts | No proportional capacity bar against the largest app. Sort raw numbers. Grouping by executable can merge unrelated workers. |
| Power, temperature, fan, battery, disk, network | W, °C, lowest reported RPM, % remaining, MiB/s | Identify device/link and time. Battery remaining is separately labeled and must not masquerade as CPU usage. |

**Invariant** — 1.0 GiB free of 8.0 gives 7.0 / 8.0 GiB used, 1.0 GiB free and 87.5% fill on every capacity surface. Compute using unrounded units. Round only for display. A known zero draws an empty track with a numeric zero. Unknown has no fill, an em dash and a status or reason, never a zero. Do not fabricate a total for shared or unsupported GPU memory. Reserve room for values like 100% and 4096.0 GiB. Memory values in the widget mean used, label them explicitly even when only one tile is visible.

- Share the visual presenter between LoadDial.cs replacement, Home, Monitor, Health, ReviewPanel.Stats and Widget.PaintWidget. Preserve freshness authority from LoadReview and existing device availability flags. Proposed display-only fallback for feeds without a freshness policy — after two missed expected updates mark Delayed with sample age, after four show Unavailable. Do not weaken existing expiry rules or use this UI timeout to permit actions. Pausing an inspection freezes the view only.
- Named IDs prevent silent swaps. Home and widget use GPU, CPU, VRAM, RAM, while LoadReview.Resources starts CPU, GPU, RAM, VRAM. Rankings index 3 means RAM on dashboard and Trend on widget. Introduce translation helpers and tests for each mapping. Keep user ordering keyed to WidgetModule, never the visual index.
- Distinguish three independent judgments. Current system pressure follows sustained-load policy. Game fit follows title requirements, confidence and adapter context. A proposed FPS cap follows existing game policy. Light load and insufficient game headroom may coexist. Explain both under their respective labels. Maintain Issues.cs priority, occurrence, snooze and acknowledgement behavior. Do not derive a red warning from high GPU usage alone.
- Pass the full accessible phrase to AutomationProperties.Name or an appropriate peer, including resource, amount used, total, remaining, severity and age. Preserve actual keyboard value access. Announce new warnings once, not every refresh.

## C4 · History, graphs and tables

- Replace the three parallel queues in Widget.RecordChart and LoadHistory with a bounded shared time series keyed by timestamp plus stable sample ID. Retain the latest 90 seconds by default, approximately 31 samples. Offer 5 and 15 minutes within the current session using a bounded buffer of about 301 samples at normal cadence. Use a monotonic clock for age and ordering and local time for display. Do not enable disk logging implicitly. Separate opt-in recorded history from live ranges.
- Capture all four measurements simultaneously. Preserve nulls as gaps, including suspend/resume and device change. Reset affected series or segment on source/capacity changes. Use actual elapsed time for x positions. Do not extend samples into missing history. State the collected duration during warm-up. CPU/GPU axis 0–100%, memory 0 to actual capacity in GiB. Label time, unit, endpoints and selected series. Pair CPU/GPU with solid/dashed lines and direct labels. No shared percent and GiB axis.
- Use one shared chart presenter and per-view cursor state. Hover recomputes value and markers on every redraw, even at a stationary x. Arrow keys move one sample, Home/End reach endpoints, Enter or click pins a timestamp, Escape returns live before closing the parent. Freeze the bounded visible slice on pin, with a clear return action. Preserve separate ongoing sampling. Show current, valid-sample mean, peak and coverage for the selected range. A pinned sample must not relabel live process rows as historical. Correlate only where actual matching samples exist.
- Keep bounded geometry and reusable controls. Virtualize the full process list and recycle rows. Never update selection by row index while a live sort moves entries. Use PID plus start identity where available. Format unavailable cells consistently and place them last in either sort direction. Avoid changing row order under a pending confirmation.
- Use a separate comparison model for compatible recorded sessions. Retain existing game, settings, driver, hardware, display, profile and sampling eligibility guards. No automatic baseline learning from incompatible captures.

## C5 · Safety, storage and accessibility

- Preserve LocalData.Root, existing filenames, per-user permissions, recovery records, SafeSave patterns and startup/restore semantics. No destructive migration. Add versioned optional UI preferences for chart range, text preset and pinned IDs separately from the positional widget file. Old installs load defaults, unknown IDs are ignored, malformed data falls back with a repair path. Round-trip existing settings unchanged when no edit is made.
- Keep explicit opt-ins for local logs, frame capture, login, display management and temporary game changes. No automatic process termination, forced memory clearing, external transfers, provider installation or surprise device writes. Do not make sample data a fallback in production.
- Centralize new copy through L, DashboardTranslation, WidgetLanguage and TranslateDialog as appropriate. Translate dynamic strings, errors, plural forms, access keys, tooltips and automation names. Keep vendor/model names intact. Test English and Bulgarian with non-Latin paths and locale decimals. Resolve duplicate menu mnemonics per visible menu and language.
- Preserve Ctrl+F game search, Ctrl+R Review, Ctrl+H Health, Ctrl+E export, Ctrl+S where saved, Escape, widget Apps/Shift+F10 and Ctrl+I for issues. Check focused editing controls first. Provide keyboard equivalents for drag, resize, reorder, tooltip and chart actions. Restore focus to the originating control when a popup closes. Use native system colors in high contrast and reapply on runtime changes.
