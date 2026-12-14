<p align="center">
  <img src="src/Assets/calm.png" width="104" alt="Calm">
  <img src="src/Assets/wonder.png" width="104" alt="Gamer · KVO STAVA app icon">
  <img src="src/Assets/stress.png" width="104" alt="Under load">
  <img src="src/Assets/blown.png" width="104" alt="Mind blown">
</p>

# KVO STAVA

**KVO STAVA helps you game with Blender, Unity or other work still open.** See what’s using your PC, choose a frame cap before launch and track how the session went.

Created by [Martin Stankov](https://stankovsolutions.com) · [MIT](LICENSE) · Windows x64 · 1.0.1 preview

This development preview is undergoing compatibility testing. See [roadmap verification](docs/ROADMAP-VERIFICATION.md) for what has been tested and the remaining release gates.

## Features

- **Game library** — Discover Steam, Epic and other supported games, add local games manually and find favourites quickly.
- **Smart Launch** — Get an FPS cap recommendation based on current CPU, GPU, RAM and VRAM use. Choose from six goals, including High refresh, Multitask and Quiet play.
- **Temporary game profiles** — Review changes for supported games before launch. KVO STAVA backs up managed settings and restores them after exit. Games opened elsewhere are monitored only.
- **Live monitoring** — Follow CPU and GPU load, memory, temperatures, power, fan speeds, disk and network activity where available.
- **Process rankings** — Search running apps and see which ones use the most CPU, GPU, RAM or VRAM.
- **Load review** — Spot sustained pressure across several resources, protect important apps, request a normal close for eligible windows and compare usage afterward.
- **Desktop widget** — Pin a resizable view to any monitor, reorder readings, adjust opacity or let clicks pass through. Choose a load-responsive mascot and theme.
- **Display schedules** — Set brightness by time of day on compatible SDR monitors or adjust SDR white levels on HDR displays. Hold a period or pause changes.
- **Health alerts** — Review simultaneous issues, snooze advisories and compare recent Windows incidents with recorded sensor readings.
- **Session history and exports** — Compare game sessions, optionally sample FPS and frame times with compatible tools, and export reports or logs with Ctrl+E.

## What to do next

- **Before a game**, Home compares available dedicated graphics memory with a rough estimate for the selected title. If memory looks tight, **View VRAM** opens the app ranking by dedicated memory across adapters. In Games, select a title to compare Auto, Picture quality, Stable frames, High refresh, Multitask and Quiet play. Review the draft before saving. Picture quality can turn off dynamic resolution in a supported profile.
- **During play**, high GPU use alone is expected. If frames stutter, open Review load with Ctrl+R in the dashboard. Protect apps you want left open. If you request an eligible window close, Review compares measured system use before and after, even if you leave the panel. Other work can affect the result.
- **After a problem**, press Ctrl+H for Health. Check which readings Windows provides, compare temperatures at similar power, and check recent system incidents. Save report exports the displayed timeline. Save sensor readings exports timestamps and selected numeric measurements from both rolling files. Neither export includes game names, app names or system paths. Review timestamps before sharing.
- **On another screen**, open the widget menu (…) to choose Thin for a single glance, Compact for processes or Expanded for work and play. The menu also moves the widget, manages opacity and toggles click-through.

In **Settings**, rerun guided setup or check GitHub for updates on demand. **Customize content** lets you reorder readings and panels. Optional readings include GPU temperature, power, slowest reported fan speed, battery, network and disk activity. A dash means no reading. **Health** lists simultaneous issues. Snooze a lower-priority advisory for 15 minutes or acknowledge its current occurrence. **History** records when reports start, change severity and clear.

**Monitor** includes on-demand Windows disk health and a latency check that sends five pings to a host you enter. A blocked ping cannot establish that a server is offline. **Displays** can save a local reference for resolution, refresh rate and HDR changes.

In **Monitor**, hover over the graph or focus it and use the arrow keys to inspect CPU and GPU samples. Home and End jump to the earliest and latest readings. The widget shows the same history on hover. Its colored bars follow the labels, with usage for CPU and GPU and free capacity for RAM and VRAM. Switch off **Animations** in Settings for instant transitions.

## Widget views

![Thin view with four resource readings](docs/widget-thin.png) ![Expanded work view showing sample processes and recent load](docs/widget-work.png)

## Earlier dashboard previews

[![Smart Launch dashboard beside the expanded process widget and compact trend graph](docs/dashboard.png)](docs/dashboard.png)

[![Display schedules, searchable process table and five selectable mascot themes](docs/controls.png)](docs/controls.png)

*These previews use the Windows app’s controls with a fictional game and sample readings. The FPS value shows the proposed launch limit.*

## See what’s busy

The dials show GPU and CPU utilization, plus the fraction of VRAM and system memory still free. Hover a memory dial to see the total. Thin view keeps all four readings and hides the dials.

Monitor and the widget have separate process rankings. Monitor adds a RAM tab. Expanded views show up to three apps, with fewer rows in compact mode. Hover for worker counts, process IDs, CPU, GPU and memory. **View all** opens a sortable table with individual processes. Search by name or PID, pause live updates to inspect a row, and press Esc to close. When Windows blocks an icon, the app uses an initial.

Processes with the same executable name are grouped, so unrelated Node.js projects can share one entry. CPU is normalized across logical processors. Each group sums available CPU, RAM working sets and VRAM allocations. Shared memory may be counted more than once. GPU shows the busiest engine of the busiest worker, so percentages need not add up to the device reading. The background summary picks active or memory-heavy apps dynamically and excludes the detected game and common system processes. Auto uses the highest background group readings alongside whole-system load. VRAM ranks dedicated allocations across adapters, with bars relative to the largest. Process rankings stay in memory. Protected processes may be omitted or labeled by ID. The widget’s Trend tab shows the last 90 seconds.

Click the portrait or open **Settings**. The teal-headset **Gamer** is the default and the app icon. You can also choose Sweaty gamer, Violet, Silver fox or Goth gamer. Selection saves immediately. Each mascot has a distinct color palette. Animations smoothly change the palette on selection and tint only the header as load changes. Disable motion in **Settings** or in Windows.

If a counter or sign-in setting is restricted, other controls remain available. If Windows blocks the app’s settings folder, check access to `%LOCALAPPDATA%\KvoStava` before restarting. Keep any pending recovery file intact.

## Start in a minute

1. Download **KvoStava-win-x64.zip** from [Releases](https://github.com/mstankov/kvo-stava/releases). Extract the entire folder to a permanent location. Open **KvoStava.exe**. The .NET runtime is included. This build is unsigned. Verify the SHA-256 checksum against the release before running it.
2. Open **Games**. KVO STAVA reads standard Steam libraries, Epic manifests and several known launcher locations. Choose **Scan again** after installing a game, or **Add game** for a trusted local executable. Ctrl+F searches. Stars mark favorites. Clear resets both filters and the search text. The last selected game is remembered.
3. Choose a title. Auto considers current CPU, GPU and memory pressure. The large FPS number is a proposed ceiling. Open **Game profile** to set a maximum, preferred minimum or Energy saver. Energy saver caps the target at 90 unless your preferred minimum is higher.
4. **Smart Launch** asks before applying temporary changes. Use **As installed** on Home or **Launch unchanged** in Game profile to skip them. Launcher-only titles always open normally. Some storefronts require launching through their own client.
5. Choose **Show widget**, drag the title to another monitor and resize from the corner. Double-click the title to collapse. Right-click the tray icon to unlock click-through. Escape or closing the dashboard hides it. **Settings → Restore displays and exit** stops monitoring.

### Optional offline install

For a Start menu shortcut, exit the app and all linked games. From the extracted folder in PowerShell, run `./Install.ps1`. It installs into `%LOCALAPPDATA%\Programs\KvoStava`. For upgrades, run the same command from a fresh extraction. If local script policy prevents installation, use the portable executable. **Settings → Check for updates** opens the latest release on GitHub in your browser. Compare the version in the sidebar before downloading.

## What changes on your PC

- **No account, cloud sync or analytics.** Normal use needs no administrator privileges. Sign-in startup, frame tools and display controls are optional. The program does not close editors or inject code into games.
- **Monitors** start unmanaged. Under Displays, set up each compatible display, select a period, change a slider and save. Automatic blends over 30 minutes. HDR uses SDR white in nits. The cards show live readings and the scheduled target separately, refreshing about every 15 seconds while Displays is open. DDC/CI controls compatible external SDR displays, including panels with brightness scales other than 100. If brightness is unavailable, check the monitor’s DDC/CI menu and connection. Laptops, virtual displays, docks and mirrored outputs may lack independent controls. No model list is required. Pause stops writes. Stop managing leaves the current level. A normal exit attempts to restore levels on still-managed displays, preserving manual changes when detected.
- **Smart Launch** supports recognized settings for Dota 2, Path of Exile 2, Diablo II Resurrected, Diablo IV, World of Warcraft, Cyberpunk 2077 and Euro Truck Simulator 2. File formats and install locations vary. For other recognized games such as World of Warships it can use an existing individual NVIDIA profile. It refuses to overwrite a custom limit. If setup fails, launch unchanged. No resolution changes are forced.
- **Session safety.** A local recovery record is written before managed changes. Leave KVO STAVA running until the game exits. Allow about 20 seconds for launcher transitions. The countdown shows the remaining grace period. Check History for restoration. If restore fails, use **Review recovery → Retry restore** after closing the game. A failure keeps the journal and blocks new managed launches. If the record is damaged, preserve it for troubleshooting. If a launch stalls, cancel it there after confirming the game is closed. Reopen the app after a crash to retry recovery. Never remove the data folder while restoration is pending.
- **Load and learning.** The mascot reflects the highest observed pressure from CPU, RAM, GPU utilization, temperature and free VRAM. A state change takes two samples. The label under the mascot explains which reading triggered it. The game tier also accounts for the memory needs of each title. GPU saturation alone is common in games. It does not prove a system fault. Auto rechecks at launch. During gameplay it offers advice and leaves the cap fixed. Learning requires consistent, credible samples from more than one session.
- **Hardware limits.** Windows provides adapter discovery and GPU engine counters where available. Health identifies the monitored adapter and available readings. Integrated graphics use system memory. Missing dedicated VRAM is shown as unavailable. NVIDIA profile launches fall back to ordinary launches when the detected adapter is unknown or from another vendor. Windows performance counters can provide per-process dedicated video memory across adapters. Reported allocations are estimates. Counter availability varies by driver, locale and permissions. Default caps use the primary display at startup. Restart after changing that display.
- **Online games.** Launch through the publisher or use **Launch unchanged** for monitoring without game configuration changes, NVIDIA profile edits or frame sampling. Display schedules remain independent. Check the publisher’s rules before enabling integrations. No anti-cheat compatibility or exemption is guaranteed.
- **Review load** in Home or the widget shows sustained CPU, GPU, RAM and VRAM pressure together. CPU at 90% or GPU at 95% for 15 seconds counts as busy. Readings below 80% or 85% respectively clear those signals. High utilization can be normal during play. Up to five background apps are ranked by their recent share of busy resources. The four live readings update while the list stays still until refreshed. Working sets can overlap, and per-process GPU counters can cover different adapters.
- **Inspect** filters the process table. **Close…** is restricted to selected browsers, chat and media apps after at least nine seconds of observation. Save work before confirming. KVO STAVA requests a normal window close and checks the process list again. It cannot guarantee a save prompt or a specific memory gain. It never force-kills workers, clears caches or automatically closes apps.
- **Health → System incidents** reads up to five recent Windows System events over seven days. It shows unexpected restarts, hardware warnings or errors, and selected display driver events. When local sensor history exists, it shows the closest earlier reading within one minute, or five minutes for a restart. Windows records event 41 at boot. Neither the timestamp nor a nearby reading proves why a machine stopped. No event data leaves the PC.
- **Health → Cooling → Save baseline** saves average temperatures for 50 W ranges with 20 or more samples. Compare the same GPU model under similar loads and room conditions. This optional reference stays in your local profile. The fan guide identifies some running utilities and explains how to check airflow. Assign roles yourself in your controller software. KVO STAVA never changes fan curves.
- **Launch checks and reports** warn about active cooling alerts or sustained low memory before launch. Cancel to inspect the computer or continue. History includes peak CPU usage, available GPU temperature peaks, worst sampled 99th-percentile frame time and observed cooling warnings for managed sessions. With sensor logging on, it can also name a busy background app.
- **Hardware support** includes Windows memory checks and incident history without a dedicated GPU. NVIDIA sensor readings require an unambiguous NVML device. Health also shows battery status, disk activity and the busiest network link when available. When NVML is unavailable, an already running LibreHardwareMonitor or OpenHardwareMonitor WMI provider can supply a single unambiguous GPU Core temperature. Other readings appear under board sensors. NVIDIA fan alerts and power comparisons need compatible NVML readings. No administrator access is required for basic monitoring.
- **Health → Cooling** shows available NVIDIA fan RPM channels and control modes. Hover over the widget temperature for fan readings. Expand the panel for ten minutes of temperature and fastest fan history, fan start and stop times, thermal events and averages grouped by 50 W of GPU power (at least ten samples per range). Compare similar workloads and room temperatures. Channel count may differ from physical fan count. The panel only reads sensors.
- **Widget and Home** keep temperature and power visible beside a warning. Hover for the reason and click for cooling history or processes sorted by memory use. Amber indicates a recent thermal slowdown or sustained low memory. Red means a GPU fan reports zero RPM while hot. RAM and VRAM use separate checks when readings are available. Each requires less than 5% and less than 1 GiB free for 15 seconds, clearing at 8% or 2 GiB free. Memory notices stay in the app. No fan settings or controller group assignments are bundled.
- **Cooling alerts** use increases in NVIDIA thermal slowdown counters. A zero RPM reading also triggers a warning after nine seconds at or above 65 °C if the GPU rises by at least 3 °C or reaches 75 °C. These are diagnostic heuristics. Missing RPM readings never count as stopped fans. Notifications follow app preferences. Optional live board readings require an available LibreHardwareMonitor or OpenHardwareMonitor WMI provider. L-Connect startup snapshots are dated and excluded from live logs and alerts.
- **Local sensor logging** is optional. Right-click the tray icon and choose **Start local sensor logging** to save readings approximately every three seconds, including outside games. **Stop sensor logging** turns it off. **Open sensor logs** opens the two rolling JSON Lines files in `%LOCALAPPDATA%\KvoStava\SensorLog` (about 8 MiB total). The choice persists across restarts. Logs include game names and up to three background app names. Keep them private. Each row is flushed to disk, though a freeze can interrupt the final write. NVIDIA thermal and power brake counters are cumulative nanoseconds. Compare readings within a boot. Missing metrics are unavailable, and the separate Fans array contains RPM and control mode where available.
- **Frame samples** are off by default, including for profiles from 0.2.0. Enable **Game profile → Sample frame rate** and save per game to allow periodic external measurements. The app can use an existing compatible NVIDIA FrameView SDK test client. Alternatively connect a trusted [PresentMon console](https://github.com/GameTechDev/PresentMon/releases) in Settings. The adapter uses [v1 CSV metrics](https://github.com/GameTechDev/PresentMon/blob/main/README-ConsoleApplication.md) and checks the chosen binary's hash before use. Reconnect after updates. ETW permissions may be required. Missing data, focus changes and timing gaps reduce confidence. Samples describe application presents and may differ from displayed FPS. The new adapter has fixture coverage and still needs live hardware validation.

## Memory use

**Settings → Reduce memory use** is on by default. KVO STAVA asks Windows to keep its own resident memory near 138 MiB. The dashboard, widget, monitoring interval and graphics acceleration remain available. The process can still commit more memory. Windows may reload pages when switching views. If you notice a slowdown, turn the setting off and restart KVO STAVA. If Windows denies the request or already enforces a limit, the app continues with the existing policy.

The [verification notes](docs/ROADMAP-VERIFICATION.md) describe the checks and tradeoffs. Results vary by computer. This setting does not change Windows global memory settings or other applications.

## Saving and sharing

Press **Ctrl+S** in Game profile or the display schedule editor to save your changes. KVO STAVA keeps preferences and supported configuration backups locally. It does not back up game progress or save slots.

Open **History → Export** or press **Ctrl+E** in the dashboard. Choose the contents and location, then use **Show in folder** to find the result. Nothing uploads automatically.

| What you need | Choose | Before sharing |
| --- | --- | --- |
| Investigate a restart | System incidents · TXT | Includes local times and nearby readings for up to seven days. |
| Graph a slowdown | Sensors · CSV or JSONL | UTC times and selected numbers only. Choose 15 minutes, an hour, a day or all retained samples. Recording must have been enabled at the time. |
| Review what happened in the app | Game sessions, issue history or activity · TXT | Personal logs may include game and app names, local paths and errors. Read them first. |

Exports write a temporary file beside the destination before replacing a confirmed file. If no sensor samples match, the old file stays in place. Choose a writable location outside the app and its data folder.

[Preview the export window](docs/export.png)

## Data and removal

Settings, game paths, optional tool details, session history, recovery data and local configuration backups stay in `%LOCALAPPDATA%\KvoStava`. Do not share that folder. To remove the app, finish sessions, disable launch at sign-in, choose Restore displays and exit, then run `./Uninstall.ps1` for a managed installation or delete the portable folder. Remove the local data folder separately if you want to erase history. Share the original release ZIP with friends.

## Development

Use Windows x64, PowerShell 7, Git and the .NET 10 SDK. Run `./tools/verify.ps1` from the repository root, followed by `./tools/package.ps1`. Build output goes to artifacts. The app targets a Windows desktop session. Linux is unsupported.

See the [v1 plan](docs/V1-PLAN.md), [engineering guide](CONTRIBUTING.md) and [third-party notices](NOTICE.md). Hardware adapters and artwork have separate considerations described there.
