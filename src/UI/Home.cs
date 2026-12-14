using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;

namespace KvoStava;

internal static partial class Desktop
{
    static bool LauncherOnly(Title title) =>
        title.Preview || (!title.FileMode && data.Adapter?.VendorId != VideoAdapters.Nvidia);

    enum Destination
    {
        Health,
        Activity,
        Review,
        Library,
        VideoMemory,
    }

    sealed record SignalInfo(string Title, string Detail, Destination Target, bool Warning = false);

    static SignalInfo Decide(
        PlayState state,
        string warning,
        LoadReview load,
        Meter meter,
        Title game
    )
    {
        if (state == PlayState.Recovery)
            return new(
                "Restore pending",
                "Check the recovery record before starting another game.",
                Destination.Activity,
                true
            );
        if (!string.IsNullOrEmpty(warning))
            return new("Check cooling", warning, Destination.Health, true);
        if (load.Resources.Skip(2).Any(r => r.Active))
            return new(
                "Memory is running low",
                string.Join(
                    "   ·   ",
                    load.Resources.Where(r => r.Active).Select(r => $"{r.Name} {r.Reading}")
                ),
                Destination.Review,
                true
            );
        if (state is PlayState.Waiting or PlayState.Closing)
            return new(
                state == PlayState.Waiting ? "Waiting for the game" : "Restoring after exit",
                "Track the session or manage temporary settings in History.",
                Destination.Activity
            );
        bool playing = state is PlayState.Playing or PlayState.External;
        if (load.Resources[0].Active || (!playing && load.Resources[1].Active))
            return new(
                $"{load.Summary} under sustained load",
                "Check which apps are competing for resources before adding work.",
                Destination.Review,
                true
            );
        if (playing)
            return new(
                state == PlayState.External ? "Monitoring only" : "Session in progress",
                load.Resources[1].Active
                    ? "High GPU use can be normal in a game. Review apps if frames stutter."
                    : "Check cooling and resource use without interrupting play.",
                load.Resources[1].Active ? Destination.Review : Destination.Health
            );
        if (state == PlayState.Empty)
            return new(
                "Monitoring your PC",
                "Link a game for launch recommendations. Monitoring works on its own.",
                Destination.Library
            );
        if (meter.VramAvailable && game.Need > 0 && meter.Free < game.Need)
            return new(
                L("Limited VRAM for this game", "Ограничена видеопамет"),
                Readiness(game, meter)
                    + VideoMemoryContext(meter.Detail.Processes, DateTime.UtcNow, meter.Capacity),
                Destination.VideoMemory
            );
        if (!meter.Valid || !meter.VramAvailable)
            return new("Partial GPU readings", Readiness(game, meter), Destination.Health);
        return new("Before you play", Readiness(game, meter), Destination.Health);
    }

    static string VideoMemoryContext(ProcessSnapshot snapshot, DateTime now, double capacityGiB)
    {
        if (snapshot == null || (now - snapshot.Time).TotalSeconds is < 0 or > 12)
            return "";
        var top = snapshot.Background.Where(g => g.Vram >= 256).MaxBy(g => g.Vram);
        if (top == null)
            return "";
        // Grouped allocations may overlap or span adapters. Never equate them to freeable capacity.
        if (top.Vram > capacityGiB * 1024)
            return L(
                $" Check {top.Label} · Allocations across GPUs can overlap.",
                $" Проверете {top.Label} · Заделената памет за всички GPU може да се припокрива."
            );
        return L(
            $" Largest background allocation · {top.Label} {top.Vram / 1024:0.0} GiB across GPUs.",
            $" Най-много заделена памет във фонов режим · {top.Label} {top.Vram / 1024:0.0} GiB общо за всички GPU."
        );
    }

    static string Readiness(Title game, Meter meter) =>
        !meter.VramAvailable
            ? L(
                "Dedicated VRAM headroom is unknown. Check available sensors.",
                "Няма данни за свободната видеопамет. Проверете сензорите."
            )
        : game.Need > 0 && meter.Free < game.Need
            ? L(
                $"{meter.Free:0.0} GiB free · About {game.Need} GiB estimated · {game.Need - meter.Free:0.0} GiB short.",
                $"Свободни {meter.Free:0.0} GiB · Приблизително {game.Need} GiB нужни · Недостиг {game.Need - meter.Free:0.0} GiB."
            )
        : !meter.Valid
            ? L(
                "GPU use is unavailable. The launch estimate has limited data.",
                "Липсват данни за натоварването на GPU. Прогнозата е ограничена."
            )
        : game.Need <= 0
            ? L(
                $"{meter.Free:0.0} GiB VRAM free · No game estimate available.",
                $"Свободни {meter.Free:0.0} GiB VRAM · Няма прогноза за играта."
            )
        : L(
            $"{meter.Free:0.0} GiB free · {game.Name} may need {game.Need} GiB.",
            $"Свободни {meter.Free:0.0} GiB · {game.Name} може да изисква {game.Need} GiB."
        );

    static void PaintSignal()
    {
        if (page == 6)
        {
            PaintIssues();
            PaintReadings();
            Text("Support", HardwareSummary.Describe(samples.LastOrDefault() ?? data));
        }
        if (page != 0)
            return;
        var info = Decide(
            CurrentState,
            FreshCooling()?.Warning,
            review,
            CurrentReading,
            tracked ?? running ?? selected
        );
        var issue = ActiveIssue();
        if (issue.Count > 0)
            info = new(
                L(issue.Title, WidgetIssueLabel(issue))
                    + (
                        issue.Count > 1
                            ? L($"   +{issue.Count - 1} more", $"   + още {issue.Count - 1}")
                            : ""
                    ),
                IssueExplanation(issue),
                Destination.Health,
                issue.Severity >= 2
            );
        else if (info.Warning)
            info = new(
                "Monitoring",
                "Suggestions are paused. Open Health to resume them.",
                Destination.Health
            );
        bool changed = Control<TextBlock>("SignalTitle").Text != Translate(info.Title);
        Text(
            "SignalLevel",
            issue.Count == 0
                ? L("SYSTEM ADVISOR", "СИСТЕМЕН СЪВЕТНИК")
                : IssueLabel(issue.Severity).ToUpperInvariant()
        );
        var level = Control<TextBlock>("SignalLevel");
        level.Visibility = issue.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        var isFitWarning = info.Target == Destination.VideoMemory;
        var accent = isFitWarning ? Theme.Brush("Advisory") : IssueBrush(issue.Severity);
        level.Foreground = accent;
        Control<TextBlock>("SignalTitle").Foreground = accent;
        Text("SignalTitle", info.Title);
        if (changed)
        {
            var headline = Control<TextBlock>("SignalTitle");
            AutomationProperties.SetLiveSetting(
                headline,
                issue.Severity >= 3 ? AutomationLiveSetting.Assertive : AutomationLiveSetting.Polite
            );
            UIElementAutomationPeer
                .FromElement(headline)
                ?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
        Text("SignalDetail", info.Detail);
        var icon = Control<TextBlock>("SignalIcon");
        icon.Text = info.Warning || isFitWarning ? "\uE7BA" : "\uE9D9";
        icon.Foreground = accent;
        var action = ButtonNamed("SignalAction");
        action.Foreground = accent;
        action.CommandParameter = info.Target;
        action.Content =
            issue.Count > 0
                ? (
                    issue.Count > 1
                        ? L("View issues", "Проблеми")
                        : issue.Key switch
                        {
                            "restore" => L("History", "История"),
                            "display" => L("Displays", "Екрани"),
                            "CPU" or "RAM" or "GPU" or "VRAM" => L("Review apps", "Приложения"),
                            _ => L("Inspect", "Преглед"),
                        }
                )
                : info.Target switch
                {
                    Destination.VideoMemory => L("View VRAM usage", "Заета видеопамет"),
                    Destination.Review => L("Review apps", "Приложения"),
                    Destination.Library => L("Find games", "Игри"),
                    Destination.Activity => L("History", "История"),
                    _ => L("Health", "Диагностика"),
                };
        var signal = Control<Border>("Signal");
        signal.BorderBrush = accent;
        signal.Background =
            isFitWarning && !SystemParameters.HighContrast ? fitBackground : Theme.Brush("Rail");
        if (issue.Severity >= 3)
            Control<Border>("Signal")
                .BeginAnimation(System.Windows.UIElement.OpacityProperty, null);
        else if (changed)
            Fade(Control<Border>("Signal"));
    }

    static readonly SolidColorBrush fitBackground = new(Color.FromRgb(40, 35, 30));

    static void PaintLaunchDetails(PlayState state)
    {
        Text("AppsTitle", L("Background apps", "Фонови приложения"));
        Text(
            "LaunchHeading",
            state switch
            {
                PlayState.Empty => L("Games", "Игри"),
                PlayState.Ready => L("Next launch", "Следващо стартиране"),
                PlayState.Recovery => L("Restore pending", "Предстои възстановяване"),
                _ => L("Current session", "Текуща сесия"),
            }
        );
        var policy = settings[selected.ID];
        if (state == PlayState.Ready)
        {
            Text(
                "CapLabel",
                LauncherOnly(selected)
                    ? L("Suggested only", "Само предложение")
                    : L("Proposed cap", "Предложен лимит")
            );
            Text(
                "Mode",
                overrideMode < 0
                    ? L(
                        $"{Policy.Name(policy.Intent)} profile",
                        $"Профил „{Translate(Policy.Name(policy.Intent))}“"
                    )
                    : L(
                        $"One launch · {Meter.Names[overrideMode]}",
                        $"Еднократно · {Translate(Meter.Names[overrideMode])}"
                    )
            );
            if (!LauncherOnly(selected))
                Text(
                    "Method",
                    selected.FileMode
                        ? L(
                            "Temporary game settings · Restores after exit",
                            "Временни настройки на играта · Възстановяване след изход"
                        )
                        : L(
                            "Temporary NVIDIA limit · 30 FPS in background · Restores after exit",
                            "Временен лимит на NVIDIA · 30 FPS на заден план · Възстановяване след изход"
                        )
                );
        }
        if (state == PlayState.Playing)
        {
            Text("CapLabel", L("Active cap", "Активен лимит"));
            Text("Mode", L("Restores after exit", "Възстановяване след изход"));
            if (widgetTiming != null)
                Text("Why", L("Measured · ", "Измерени · ") + frameLine);
        }
        Control<TextBlock>("Why").Visibility =
            state == PlayState.Ready
            && overrideMode < 0
            && !policy.Eco
            && !LauncherOnly(selected)
            && data.Valid
            && CurrentReading.VramAvailable
            && CurrentReading.Free < selected.Need
                ? Visibility.Collapsed
                : Visibility.Visible;
        ButtonNamed("Configure").IsEnabled = selected.Installed && state == PlayState.Ready;
        Control<TextBlock>("GameName").ToolTip = Control<TextBlock>("GameName").Text;
    }

    static void FitLaunchPanel()
    {
        var width = Control<StackPanel>("Play").ActualWidth;
        var compact = dashboard.ActualHeight < 700;
        bool showArt = width >= (bulgarian ? 885 : 790) && !SystemParameters.HighContrast;
        var details = Control<StackPanel>("LaunchDetails");
        details.Margin = compact ? new Thickness(14, 8, 14, 6) : new Thickness(22, 16, 22, 12);
        details.MaxWidth = Math.Max(1, width * (showArt ? .65 : 1) - 2 * details.Margin.Left - 2);
        Control<Border>("Poster").Visibility = showArt ? Visibility.Visible : Visibility.Collapsed;
        Control<Border>("Signal").Padding = compact
            ? new Thickness(14, 7, 14, 7)
            : new Thickness(20, 12, 20, 12);
        Control<TextBlock>("GameName").FontSize = compact ? 21 : 25;
    }

    static void BindHome()
    {
        Control<StackPanel>("Play").SizeChanged += (_, _) => FitLaunchPanel();
        dashboard.SizeChanged += (_, _) => FitLaunchPanel();
        var tilesPanel = Control<System.Windows.Controls.Primitives.UniformGrid>("Tiles");
        tilesPanel.SizeChanged += (_, _) =>
            tilesPanel.Columns = Math.Clamp((int)(tilesPanel.ActualWidth / 248), 1, 4);
        var presets = Control<System.Windows.Controls.Primitives.UniformGrid>("Presets");
        presets.SizeChanged += (_, _) =>
            presets.Columns = Math.Clamp((int)(presets.ActualWidth / 192), 1, 3);
        Wire("HealthReview", () => OpenReview(dashboard));
        Wire("SignalAction", () =>
        {
            if (ActiveIssue().Count > 0)
            {
                OpenIssue();
                return;
            }
            switch (ButtonNamed("SignalAction").CommandParameter)
            {
                case Destination.VideoMemory:
                    OpenProcesses(dashboard, 2, true);
                    break;
                case Destination.Review:
                    OpenReview(dashboard);
                    break;
                case Destination.Activity:
                    Tab(2);
                    break;
                case Destination.Library:
                    Tab(4);
                    break;
                default:
                    Tab(6);
                    break;
            }
        });
        BindDiagnostics();
        BindPreferences();
        Wire("Updates", CheckUpdates);
        Wire("SizeChoice", () => EditWidgetSize(dashboard));
        Wire("Modules", () => EditWidgetModules(dashboard));
        Wire("AllIssues", () => Tab(6));
        Wire("GoMonitor", () => Tab(7));
        Wire("MonitorReview", () => OpenReview(dashboard));
        Wire("PlayProfile", () => Tab(0));
        Wire("BackGames", () => Tab(4));
        Wire("OpenProfile", () => Tab(3));
        Wire("ShowEvents", () => Tab(6));
        Wire("ExportIncidents", () => OpenExports(ExportKind.Incidents));
        Wire("ExportSensors", () => OpenExports(ExportKind.Csv));
        Wire("ExportHistory", () => OpenExports(ExportKind.Incidents));
        Wire("FastPreset", () => DraftProfile(false, false));
        Wire("WorkPreset", () => DraftProfile(true, false));
        Wire("QuietPreset", () => DraftProfile(true, true));
    }

    static void CheckHome(Action<bool, string> check)
    {
        bool blocked = false;
        try
        {
            ValidateExportPath(System.IO.Path.Combine(LocalData.Root, "Pending.txt"));
        }
        catch (System.IO.IOException)
        {
            blocked = true;
        }
        check(blocked, "protect local profiles from diagnostic exports");
        var m = new Meter();
        var load = new LoadReview();
        check(
            Decide(PlayState.Recovery, "heat", load, m, selected).Target == Destination.Activity,
            "recovery takes priority"
        );
        check(
            Decide(PlayState.Playing, "heat", load, m, selected).Warning,
            "cooling during session"
        );
        check(
            Decide(PlayState.Ready, null, load, m, selected).Title == "Partial GPU readings",
            "missing GPU guidance"
        );
        var now = DateTime.UtcNow;
        for (int i = 0; i < 60; i++)
            load.Resources[1].Usage(now.AddSeconds(i), 100, 90);
        check(
            load.Resources[1].Active && !Decide(PlayState.Playing, null, load, m, selected).Warning,
            "GPU alone during play"
        );
        for (int i = 0; i < 60; i++)
            load.Resources[2].Update(now.AddSeconds(i), .1, 16);
        check(
            Decide(PlayState.Playing, null, load, m, selected).Warning,
            "pressure overrides normal play"
        );
        var processData = new ProcessSnapshot(
            [new("Unity", 4, 0, 0, 1536, 256), new("dwm", 2, 4, 0, 5000, 350)],
            [],
            now
        );
        check(
            VideoMemoryContext(processData, now, 8).Contains("Unity")
                && VideoMemoryContext(processData, now.AddSeconds(14), 8) == "",
            "exclude system processes and stale VRAM context"
        );
        var overlap = VideoMemoryContext(processData, now, .1);
        check(
            overlap.Contains("Unity") && !overlap.Contains("GiB"),
            "cross-adapter totals above capacity do not imply recoverable VRAM"
        );
        var low = new Meter
        {
            Valid = true,
            Free = .4,
            Capacity = 8,
        };
        var profiled = Title.All.First(t => t.Need > 0);
        check(
            Decide(PlayState.Ready, null, new LoadReview(), low, profiled).Target
                == Destination.VideoMemory,
            "estimated shortfall leads to VRAM ranking without pressure"
        );
        var shortfall = Readiness(profiled, low);
        check(
            shortfall.Contains($"{profiled.Need - low.Free:0.0}")
                && !TileReadiness(profiled, low).Contains($"{low.Free:0.0}"),
            "fit warning states deficit and cards do not repeat system free memory"
        );
        var scan = Catalog.ScanDetached();
        check(
            !ReferenceEquals(scan[0], Title.Known[0]) && scan[0].ID == Title.Known[0].ID,
            "background game scan uses isolated definitions"
        );
        scan[0].Installed = Title.Known[0].Installed;
        var reconciled = ReconcileKnown([scan[0]]);
        check(
            ReferenceEquals(reconciled[0], Title.Known[0]),
            "rescanning preserves recovery identity"
        );
        var fileGame = Title.Known.Single(t => t.ID == "2694490");
        var policy = new Policy(fileGame) { Dynamic = true, Min = 45 };
        var preview = LimitSummary(fileGame, policy, 90);
        check(
            preview.Contains("90 FPS") && preview.Contains("30 FPS") && preview.Contains("45 FPS"),
            "confirmation includes foreground background and dynamic limits"
        );
        var consent = BuildLaunchConfirmation(fileGame, policy, 90);
        consent.ShowActivated = false;
        consent.WindowStartupLocation = WindowStartupLocation.Manual;
        consent.Left = consent.Top = -9000;
        try
        {
            consent.Show();
            CaptureWindow(consent, "LaunchConsent");
            var actions = (WrapPanel)((DockPanel)((Border)consent.Content).Child).Children[0];
            check(
                ((Button)actions.Children[0]).IsDefault
                    && ((Button)actions.Children[0]).IsCancel
                    && !((Button)actions.Children[1]).IsDefault,
                "launch consent defaults to cancellation"
            );
        }
        finally
        {
            consent.Close();
        }
        var incident = new SystemIncident(DateTimeOffset.Now, "Driver error", false);
        var row = new IncidentReading(
            incident.Time.AddSeconds(-5),
            68,
            100,
            "secret",
            1,
            "private"
        );
        var text = IncidentHistory.Describe(
            incident,
            [row, row with { Time = incident.Time.AddSeconds(-20), GpuC = 74 }]
        );
        check(
            !text.Contains("secret") && !text.Contains("private") && text.Contains("74"),
            "redacted incident history"
        );
    }
}
