# Interface review and action plan · 1.0.1 preview

For the full dashboard and widget redesign, start with the [UI upgrade worker handoff](ui-upgrade/README.md). The table below records the earlier preview work.

Users need to decide whether to start a game, see what is competing for resources and check what changed afterward. The widget needs to answer the second question without taking focus.

| Surface | Friction observed | Design action |
| --- | --- | --- |
| Navigation and setup | Equal visual weight, little sense of progress | Separate destinations by task, mark the active page and show setup progress. Keep page purpose beside the title. |
| Home | Advice, game and readings compete | Give the selected game its own tonal background. Keep advice and the main action visible at minimum size. |
| Library and profile | Search and save shortcuts are hard to discover | Show a contextual shortcut. Distinguish artwork, profile choices and the main action. |
| Monitor and widget | Exact past values require guessing. Small layouts lose the graphic. | Add a shared chart with sample inspection, endpoint markers and area shading. Retain level indicators at compact widths. |
| Health and displays | Many controls and little context about what is current | Explain which data is live and which values are scheduled. Improve section boundaries. |
| History and exports | Empty log looks like an input. Export discoverability varies. | Present empty history as guidance, improve line spacing and expose the export shortcut. Preserve privacy notes. |
| Review, processes and dialogs | Inconsistent motion and feedback | Use common press feedback and brief window entrances. Retain immediate warnings and keyboard access. |
| Settings | Diverse preferences grouped under startup | Broaden the heading, make memory policy and switch state clear and show when restart is needed. |

Validate with offscreen WPF captures, keyboard and localization checks, minimum sizes and a separate motion-enabled resource measurement. Keep the 150 MB resident threshold and check private commit and update timings too. No continuous decorative animation.
