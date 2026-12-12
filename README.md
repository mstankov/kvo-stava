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
- **Frame samples** are off by default, including for profiles from 0.2.0. Enable **Performance → Sample frame rate** and save per game to allow periodic external measurements. The app can use an existing compatible NVIDIA FrameView SDK test client. Alternatively connect a trusted [PresentMon console](https://github.com/GameTechDev/PresentMon/releases) in Widget & app. The adapter uses [v1 CSV metrics](https://github.com/GameTechDev/PresentMon/blob/main/README-ConsoleApplication.md) and checks the chosen binary's hash before use. Reconnect after updates. ETW permissions may be required. Missing data, focus changes and timing gaps reduce confidence. Samples describe application presents and may differ from displayed FPS. The new adapter has fixture coverage and still needs live hardware validation.

## Data and removal

Settings, game paths, optional tool details, session history, recovery data and local configuration backups stay in `%LOCALAPPDATA%\KvoStava`. Do not share that folder. To remove the app, finish sessions, disable launch at sign-in, choose Restore displays and exit, then delete the extracted folder. Remove the local data folder separately if you want to erase history. Share the original release ZIP with friends.

## Development

Use Windows x64, PowerShell 7, Git and the .NET 10 SDK. Run `./tools/verify.ps1` from the repository root, followed by `./tools/package.ps1`. Build output goes to artifacts. The app targets a Windows desktop session. Linux is outside this preview.

See the [implementation plan](docs/PLAN.md), [engineering guide](CONTRIBUTING.md) and [third-party notices](NOTICE.md). Hardware adapters and artwork have separate considerations described there.
