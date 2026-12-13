<p align="center">
  <img src="src/Assets/calm.png" width="104" alt="Calm">
  <img src="src/Assets/wonder.png" width="104" alt="Gamer · KVO STAVA app icon">
  <img src="src/Assets/stress.png" width="104" alt="Under load">
  <img src="src/Assets/blown.png" width="104" alt="Mind blown">
</p>

# KVO STAVA

**KVO STAVA helps you game with Blender, Unity or other work still open.** Smart Launch checks CPU, GPU and memory use, then suggests a frame cap for supported games. Pin the widget on another screen to see which apps are busy. Schedule brightness for each compatible monitor and choose a mascot that reacts to system load.

Created by [Martin Stankov](https://stankovsolutions.com) · [MIT](LICENSE) · Windows x64 preview

## App preview

[![Smart Launch dashboard beside the expanded process widget and compact trend graph](docs/dashboard.png)](docs/dashboard.png)

[![Display schedules, searchable process table and five selectable mascot themes](docs/controls.png)](docs/controls.png)

*These previews use the Windows app’s controls with a fictional game and sample readings. The FPS value shows the proposed launch limit.*

## See what’s busy

The dials show GPU and CPU utilization, plus the fraction of VRAM and system memory still free. Hover a memory dial to see the total. The widget omits the system RAM dial to fit narrow screens.

Overview, Performance and the widget have independent GPU, CPU and VRAM tabs. Expanded views show up to three apps, with fewer rows in compact mode. Hover for worker counts, process IDs, CPU, GPU and memory. **View all** opens a sortable table with individual processes. Search by name or PID, pause live updates to inspect a row, and press Esc to close. When Windows blocks an icon, the app uses an initial.

Processes with the same executable name are grouped, so unrelated Node.js projects can share one entry. CPU is normalized across logical processors. Each group sums available CPU, RAM working sets and VRAM allocations. Shared memory may be counted more than once. GPU shows the busiest engine of the busiest worker, so percentages need not add up to the device reading. The background summary picks active or memory-heavy apps dynamically and excludes the detected game and common system processes. Auto uses the highest background group readings alongside whole-system load. VRAM ranks dedicated allocations across adapters, with bars relative to the largest. Process rankings stay in memory. Protected processes may be omitted or labeled by ID. The widget’s Trend tab shows the last 90 seconds.

Click the portrait or open **Widget & app**. The teal-headset **Gamer** is the default and the app icon. You can also choose Sweaty gamer, Violet, Silver fox or Goth gamer. Selection saves immediately. Each mascot has a distinct color palette. Animations smoothly change the palette on selection and tint only the header as load changes. Disable motion in **Widget & app** or in Windows.

If a counter or sign-in setting is restricted, other controls remain available. If Windows blocks the app’s settings folder, check access to `%LOCALAPPDATA%\KvoStava` before restarting. Keep any pending recovery file intact.

## Start in a minute

1. Download **KvoStava-win-x64.zip** from [Releases](https://github.com/mstankov/kvo-stava/releases). Extract the entire folder to a permanent location. Open **KvoStava.exe**. The .NET runtime is included. This preview is unsigned. Verify the SHA-256 checksum against the release before running it.
2. Open **Games**. KVO STAVA reads standard Steam libraries, Epic manifests and several known launcher locations. Choose **Scan again** after installing a game, or **Add game** for a trusted local executable. Ctrl+F searches. Stars mark favorites. Clear resets both filters and the search text. The last selected game is remembered.
3. Choose a title. Auto considers current CPU, GPU and memory pressure. The large FPS number is a proposed ceiling. Open **Performance** to set a maximum, preferred minimum or Energy saver. Energy saver caps the target at 90 unless your preferred minimum is higher.
4. **Smart Launch** asks before applying temporary changes. Use **Launch unchanged** on Overview or Performance to skip them. Launcher-only titles always open normally. Some storefronts require launching through their own client.
5. Choose **Show widget**, drag the title to another monitor and resize from the corner. Double-click the title to collapse. Right-click the tray icon to unlock click-through. Escape or closing the dashboard hides it. **Widget & app → Restore displays and exit** stops monitoring.

## What changes on your PC

- **No account, cloud sync or analytics.** Normal use needs no administrator privileges. Sign-in startup, frame tools and display controls are optional. The program does not close editors or inject code into games.
- **Monitors** start unmanaged. Under Displays, set up each compatible display, select a period, change a slider and save. Automatic blends over 30 minutes. HDR uses SDR white in nits. The cards show live readings and the scheduled target separately, refreshing about every 15 seconds while Displays is open. DDC/CI controls compatible external SDR displays, including panels with brightness scales other than 100. If brightness is unavailable, check the monitor’s DDC/CI menu and connection. Laptops, virtual displays, docks and mirrored outputs may lack independent controls. No model list is required. Pause stops writes. Stop managing leaves the current level. A normal exit attempts to restore levels on still-managed displays, preserving manual changes when detected.
- **Smart Launch** supports recognized settings for Dota 2, Path of Exile 2, Diablo II Resurrected, Diablo IV, World of Warcraft, Cyberpunk 2077 and Euro Truck Simulator 2. File formats and install locations vary. For other recognized games such as World of Warships it can use an existing individual NVIDIA profile. It refuses to overwrite a custom limit. If setup fails, launch unchanged. No resolution changes are forced.
- **Session safety.** A local recovery record is written before managed changes. Leave KVO STAVA running until the game exits. Allow about 20 seconds for launcher transitions. The countdown shows the remaining grace period. Check Activity for restoration. If restore fails, use **Review recovery → Retry restore** after closing the game. A failure keeps the journal and blocks new managed launches. If the record is damaged, preserve it for troubleshooting. If a launch stalls, cancel it there after confirming the game is closed. Reopen the app after a crash to retry recovery. Never remove the data folder while restoration is pending.
- **Load and learning.** The mascot reflects the highest observed pressure from CPU, RAM, GPU utilization, temperature and free VRAM. A state change takes two samples. The label under the mascot explains which reading triggered it. The game tier also accounts for the memory needs of each title. GPU saturation alone is common in games. It does not prove a system fault. Auto rechecks at launch. During gameplay it offers advice and leaves the cap fixed. Learning requires consistent, credible samples from more than one session.
- **Hardware limits.** Full GPU telemetry uses NVIDIA NVML on adapter zero. On other GPUs the CPU and RAM monitor and ordinary launch still work. Windows performance counters can provide per-process dedicated video memory across adapters. Reported allocations are estimates. Counter availability varies by driver, locale and permissions. Default caps use the primary display at startup. Restart after changing that display.
- **Online games.** Launch through the publisher or use **Launch unchanged** for monitoring without game configuration changes, NVIDIA profile edits or frame sampling. Display schedules remain independent. Check the publisher’s rules before enabling integrations. No anti-cheat compatibility or exemption is guaranteed.
- **Activity → System incidents** reads up to five recent Windows System events over seven days. It shows unexpected restarts, hardware warnings or errors, and selected display driver events. When local sensor history exists, it shows the closest earlier reading within one minute, or five minutes for a restart. Windows records event 41 at boot. Neither the timestamp nor a nearby reading proves why a machine stopped. No event data leaves the PC.
- **Performance → Cooling → Save baseline** saves average temperatures for 50 W ranges with 20 or more samples. Compare the same GPU model under similar loads and room conditions. This optional reference stays in your local profile. The fan guide identifies some running utilities and explains how to check airflow. Assign roles yourself in your controller software. KVO STAVA never changes fan curves.
- **Launch checks and reports** warn about active cooling alerts or sustained low memory before launch. Cancel to inspect the computer or continue. Activity includes peak CPU usage, available GPU temperature peaks, worst sampled 99th-percentile frame time and observed cooling warnings for managed sessions. With sensor logging on, it can also name a busy background app.
- **Hardware support** includes Windows memory checks and incident history without a dedicated GPU. NVIDIA readings use the first NVML device. When NVML is unavailable, an already running LibreHardwareMonitor or OpenHardwareMonitor WMI provider can supply a single unambiguous GPU Core temperature. Other readings appear under board sensors. NVIDIA fan alerts and power comparisons need compatible NVML readings. No administrator access is required for basic monitoring.
- **Performance → Cooling** shows available NVIDIA fan RPM channels and control modes. Hover over the widget temperature for fan readings. Expand the panel for ten minutes of temperature and fastest fan history, fan start and stop times, thermal events and averages grouped by 50 W of GPU power (at least ten samples per range). Compare similar workloads and room temperatures. Channel count may differ from physical fan count. The panel only reads sensors.
- **Widget and Overview** keep temperature and power visible beside a warning. Hover for the reason and click for cooling history or processes sorted by memory use. Amber indicates a recent thermal slowdown or sustained low memory. Red means a GPU fan reports zero RPM while hot. RAM and VRAM use separate checks when readings are available. Each requires less than 5% and less than 1 GiB free for 15 seconds, clearing at 8% or 2 GiB free. Memory notices stay in the app. No fan settings or controller group assignments are bundled.
- **Cooling alerts** use increases in NVIDIA thermal slowdown counters. A zero RPM reading also triggers a warning after nine seconds at or above 65 °C if the GPU rises by at least 3 °C or reaches 75 °C. These are diagnostic heuristics. Missing RPM readings never count as stopped fans. Notifications follow app preferences. Optional live board readings require an available LibreHardwareMonitor or OpenHardwareMonitor WMI provider. L-Connect startup snapshots are dated and excluded from live logs and alerts.
- **Local sensor logging** is optional. Right-click the tray icon and choose **Start local sensor logging** to save readings approximately every three seconds, including outside games. **Stop sensor logging** turns it off. **Open sensor logs** opens the two rolling JSON Lines files in `%LOCALAPPDATA%\KvoStava\SensorLog` (about 8 MiB total). The choice persists across restarts. Logs include game names and up to three background app names. Keep them private. Each row is flushed to disk, though a freeze can interrupt the final write. NVIDIA thermal and power brake counters are cumulative nanoseconds. Compare readings within a boot. Missing metrics are unavailable, and the separate Fans array contains RPM and control mode where available.
- **Frame samples** are off by default, including for profiles from 0.2.0. Enable **Performance → Sample frame rate** and save per game to allow periodic external measurements. The app can use an existing compatible NVIDIA FrameView SDK test client. Alternatively connect a trusted [PresentMon console](https://github.com/GameTechDev/PresentMon/releases) in Widget & app. The adapter uses [v1 CSV metrics](https://github.com/GameTechDev/PresentMon/blob/main/README-ConsoleApplication.md) and checks the chosen binary's hash before use. Reconnect after updates. ETW permissions may be required. Missing data, focus changes and timing gaps reduce confidence. Samples describe application presents and may differ from displayed FPS. The new adapter has fixture coverage and still needs live hardware validation.

## Data and removal

Settings, game paths, optional tool details, session history, recovery data and local configuration backups stay in `%LOCALAPPDATA%\KvoStava`. Do not share that folder. To remove the app, finish sessions, disable launch at sign-in, choose Restore displays and exit, then delete the extracted folder. Remove the local data folder separately if you want to erase history. Share the original release ZIP with friends.

## Development

Use Windows x64, PowerShell 7, Git and the .NET 10 SDK. Run `./tools/verify.ps1` from the repository root, followed by `./tools/package.ps1`. Build output goes to artifacts. The app targets a Windows desktop session. Linux is outside this preview.

See the [implementation plan](docs/PLAN.md), [engineering guide](CONTRIBUTING.md) and [third-party notices](NOTICE.md). Hardware adapters and artwork have separate considerations described there.
