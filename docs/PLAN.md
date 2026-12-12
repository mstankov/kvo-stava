# KVO STAVA action plan

## 0.1 · Public Windows preview

1. Separate user data from the executable. Detect active displays, refresh rates, libraries and supported games. Offer rescan, manual additions and normal launch. Keep brightness writes and extra frame tools opt-in.
2. Keep launch policy, measurement, recovery and UI independent of the creator's machine. Preserve local settings during upgrade. Check the no-game path and unsupported hardware behavior.
3. Add pressure-based expressions, process memory estimates, optional PresentMon, session summaries and a low-power preference. Make timing gaps visible. Keep unreliable readings out of learned caps.
4. Gate releases with formatter, analyzers, fixture checks, Windows UI rendering, privacy checks and a portable self-contained package. Publish source and checksums. Collect feedback on hardware outside the development machine.

## Next milestones

| Stage | Work | Exit criteria |
| --- | --- | --- |
| 0.2 Measurement | Real-match tests across frame backends, frame-time plots, timestamped workload and stutter correlation, side-by-side sessions, repeatable benchmark mode | Compare the same scene with an independent trace. Report missing frames and scene changes separately. Measure overhead with dashboard hidden, open and with widget. |
| 0.3 Gaming Focus | Opt-in Unity and Blender adapters for compilation, renders and idle repaint reduction. Per-title energy, quality and latency goals. Invalidate learned data on hardware or driver changes. | Demonstrate rollback after a normal exit, process crash and adapter disconnect. No interrupted projects or suspended builds. Validate recommendations over multiple sessions. |
| 0.4 Picture | Monitor capability and VRR checks, Studio, Everyday, Vivid, Competitive, Cinematic, Midnight and Reading presets, idle dimming and OLED reminders | Compare before and after on SDR, HDR and mixed setups. Back up values and test unplug, sleep and resume. Leave unsupported controls unavailable. |
| 0.5 Desktop | Per-monitor widget instances, horizontal strip, metric ordering, shortcuts, adjustable fonts, per-game audio and window layout restore | Test keyboard access, mixed DPI, recovery from lost screens and click-through. Respect reduced motion. |
| 1.0 Distribution | Verify AMD, Intel, hybrid laptops, clean Windows accounts and non-English Windows. Signed release and rollback strategy. | Publish hardware matrix, performance budget, migration notes and tested recovery procedures. |

Target idle CPU below 0.5%, monitoring CPU below 1% and memory below 150 MB. These are goals to measure. Investigate optional network and driver history separately. Defer mobile access until consent, pairing and threat model are designed. A Linux port needs new UI and system adapters.
