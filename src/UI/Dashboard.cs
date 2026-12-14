using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace KvoStava;

internal static partial class Desktop
{
    static Window dashboard;
    static DispatcherTimer timer;
    static DateTime deadline,
        noticeTill,
        missingSince;
    static bool seen,
        testing,
        busy;
    static int countSamples,
        powerSamples,
        sumPower,
        sumGpu;
    static double lowestFree = double.PositiveInfinity;

    static void Track()
    {
        report.Add(data, FreshCooling());
        if (data.GpuPower is int watts)
        {
            powerSamples++;
            sumPower += watts;
        }
        if (data.Valid)
        {
            countSamples++;
            sumGpu += data.GPU;
        }
        if (data.VramAvailable)
            lowestFree = Math.Min(lowestFree, data.Free);
    }

    static void ResetTrack()
    {
        powerSamples = countSamples = sumPower = sumGpu = 0;
        lowestFree = double.PositiveInfinity;
    }

    static string history = Path.Combine(LocalData.Root, "Activity.txt");
    static int page,
        slot,
        overrideMode = -1,
        sessionTier,
        ticks;
    static Meter data = new Meter();
    static Queue<Meter> samples = new Queue<Meter>();
    static Title selected = Title.All[0],
        running,
        tracked;
    static string[] tabs =
        {
            "PlayTab",
            "ScreenTab",
            "MoreTab",
            "Configure",
            "LibraryTab",
            "SettingsTab",
            "HealthTab",
            "MonitorTab",
        },
        modes =  { "Auto", "Max", "Shared", "Heavy" };

    static T Control<T>(string id)
        where T : class
    {
        return (T)dashboard.FindName(id);
    }

    static void Text(string id, string v)
    {
        Control<TextBlock>(id).Text = id == "GameName" ? v : Translate(v);
    }

    static Button ButtonNamed(string id)
    {
        return Control<Button>(id);
    }

    static void Wire(string id, Action a)
    {
        ButtonNamed(id).Click += (s, e) => Safe(a);
    }

    static void Safe(Action a)
    {
        try
        {
            a();
        }
        catch (Exception e)
        {
            var message =
                e is UnauthorizedAccessException
                    ? L(
                        "Windows denied access. Check permissions and try again.",
                        "Windows отказа достъп. Проверете разрешенията и опитайте отново."
                    )
                    : e.Message;
            Notify(message);
            Log(e.Message);
            if (widget != null && widget.IsVisible)
                Write("WNote", message);
        }
    }

    static void Notify(string msg)
    {
        noticeTill = DateTime.UtcNow.AddSeconds(9);
        Text("Note", msg);
        Fade(Control<TextBlock>("Note"));
    }

    static void Log(string msg)
    {
        try
        {
            var rows = File.Exists(history) ? File.ReadAllLines(history) : new string[0];
            SafeSave.Lines(
                history,
                new[] { DateTime.Now.ToString("MM/dd  HH:mm") + "   " + msg }.Concat(rows.Take(99))
            );
            if (
                dashboard != null
                && dashboard.IsVisible
                && page == 2
                && !showSessions
                && !showIssues
            )
            {
                Control<TextBox>("History").Height = 220;
                Control<TextBox>("History").Text = File.ReadAllText(history);
            }
        }
        catch (Exception error)
        {
            System.Diagnostics.Trace.WriteLine(error.Message);
        }
    }

    static void Highlight(string id, bool active)
    {
        ButtonNamed(id).Background = active ? Theme.Brush("SelectedFill") : Brushes.Transparent;
        if (SystemParameters.HighContrast)
        {
            ButtonNamed(id).BorderBrush = SystemColors.WindowTextBrush;
            ButtonNamed(id).BorderThickness = active ? new Thickness(2) : new Thickness(0);
        }
    }

    static void Tab(int p)
    {
        if (page != p && !ResolveEdits())
            return;
        Control<StackPanel>("SetupPage").Visibility = Visibility.Collapsed;
        bool changed = page != p;
        if (changed && page is >= 0 and < 8)
            pagePositions[page] = Control<ScrollViewer>("Scroll").VerticalOffset;
        if (changed && page == 4)
        {
            tiles.Clear();
            Control<System.Windows.Controls.Primitives.UniformGrid>("Tiles").Children.Clear();
        }
        page = p;
        var names = new[]
        {
            "Play",
            "Screens",
            "More",
            "Perf",
            "Library",
            "Settings",
            "Health",
            "Monitor",
        };
        for (int i = 0; i < tabs.Length; i++)
        {
            Control<FrameworkElement>(names[i]).Visibility =
                p == i ? Visibility.Visible : Visibility.Collapsed;
            if (i != 3)
            {
                bool active = (p == 3 ? 4 : p) == i;
                Highlight(tabs[i], active);
                var nav = ButtonNamed(tabs[i]);
                nav.Foreground = active ? Theme.Brush("Accent") : Theme.Brush("Muted");
                System.Windows.Automation.AutomationProperties.SetItemStatus(
                    nav,
                    active ? L("Current page", "Текуща страница") : ""
                );
            }
        }
        SetPageContext(p);
        Text(
            "Heading",
            new[]
            {
                L("Home", "Начало"),
                L("Displays", "Екрани"),
                L("History", "История"),
                L("Game profile", "Профил за игра"),
                L("Games", "Игри"),
                L("Settings", "Настройки"),
                L("Health", "Диагностика"),
                L("Monitor", "Натоварване"),
            }[p]
        );
        if (changed)
        {
            Control<ScrollViewer>("Scroll").ScrollToVerticalOffset(pagePositions[p]);
            EnterPage(Control<FrameworkElement>(names[p]));
        }
        if (p == 4)
        {
            Library();
            Text("LibrarySelection", selected.Installed ? selected.Name : "Choose a game");
            ButtonNamed("OpenProfile").IsEnabled = selected.Installed;
        }
        if (p == 1 && changed)
        {
            nextModeCheck = DateTime.MinValue;
            Text(
                "ModeNotice",
                File.Exists(DisplayFile)
                    ? "Comparing resolution, refresh rate and HDR with your saved modes."
                    : "Save a reference to spot unexpected changes in refresh rate, resolution or HDR."
            );
            CheckModes();
            if (displayNotice != null)
                Text("ModeNotice", displayNotice);
            Fill();
        }
        if (p == 3)
        {
            FillPerformance();
            ShowPrimary();
        }
        if (p == 6)
            ScanIncidents();
        if (p == 2)
        {
            Text("Summary", "Session summary unavailable.");
            Safe(() => Text("Summary", report.Latest()));
            var summary = Control<TextBlock>("Summary");
            Control<TextBlock>("RecentTitle").Visibility = summary.Visibility =
                string.IsNullOrWhiteSpace(summary.Text) ? Visibility.Collapsed : Visibility.Visible;
            Safe(LoadComparisons);
            if (showSessions)
                ShowSessions();
            else
                ShowLog(showIssues);
        }
        if (p == 5)
        {
            EnsureAvatars();
            RefreshStartup(Startup);
        }
        Refresh();
    }

    static void RefreshStartup(Func<bool> read)
    {
        var start = ButtonNamed("Startup");
        start.IsEnabled = false;
        start.ToolTip = "Access to Windows sign-in settings is unavailable.";
        start.Tag = "Unavailable";
        start.Content = "Sign-in unavailable";
        Safe(() =>
        {
            SwitchState("Startup", read());
            start.ToolTip = "Launch automatically at Windows sign-in";
            start.IsEnabled = true;
        });
    }

    static string LocalReason(Title title)
    {
        string reason = CurrentReading.Reason(title);
        if (!bulgarian)
            return reason;
        if (reason.StartsWith("GPU temperature is ", StringComparison.Ordinal))
            return $"Температура на GPU {data.Temp} °C";
        if (reason.StartsWith("GPU load is already", StringComparison.Ordinal))
            return $"Натоварването на GPU вече е {CurrentReading.GPU}%";
        if (reason.StartsWith("CPU load is already", StringComparison.Ordinal))
            return $"Натоварването на CPU вече е {CurrentReading.CPU}%";
        if (reason.StartsWith("Only ", StringComparison.Ordinal))
            return $"Само {CurrentReading.Free:0.0} GiB свободна видеопамет";
        return Translate(reason);
    }

    static string ExplainCap(bool locked, int tier)
    {
        if (locked)
        {
            if (!seen)
                return "Waiting for the game to start";
            return frameLine.Contains("Timing gaps")
                ? "Frame timing unreliable · waiting for a clearer sample"
                : frameLine;
        }
        var policy = settings[selected.ID];
        if (policy.Eco)
            return "Energy saver enabled";
        if (overrideMode >= 0)
            return "Manual selection for the next launch";
        if (Limit(selected, tier) < policy.Cap(selected, tier, 0))
            return "Adjusted from recent frame samples";
        if (!policy.Protect && tier == 0)
            return "Work protection disabled";
        return LocalReason(selected);
    }

    static void Refresh()
    {
        PaintAdvisor();
        PaintSignal();
        PaintCooling();
        RefreshPerformance();
        if (page == 0)
        {
            mainRanks.Paint(data.Detail);
            PaintReadings();
        }
        if (page == 1 && DateTime.UtcNow >= nextMonitorRead)
            ReadDisplays();
        bool playing = CurrentState is PlayState.Playing or PlayState.External;
        foreach (string row in new[] { "Overrides", "LaunchRow", "Method" })
            Control<FrameworkElement>(row).Visibility = playing
                ? Visibility.Collapsed
                : Visibility.Visible;
        var m = data;
        int tier = overrideMode < 0 ? settings[selected.ID].Tier(m, selected) : overrideMode;
        var state = CurrentState;
        Text(
            "Live",
            "●  "
                + (
                    state switch
                    {
                        PlayState.Empty or PlayState.Ready => L("Monitoring", "Наблюдение"),
                        PlayState.External => L("External game", "Външна игра"),
                        PlayState.Closing => L("Game closed", "Играта е затворена"),
                        _ => L(state.ToString(), WidgetStateAction(state, selected)),
                    }
                )
        );
        ButtonNamed("Pick").IsEnabled = state is PlayState.Ready or PlayState.Empty;
        ButtonNamed("Configure").IsEnabled =
            selected.Installed && state is not (PlayState.Recovery or PlayState.External);
        UpdateShell();
        for (int i = 0; i < 4; i++)
            Highlight(modes[i], overrideMode == i - 1);
        ButtonNamed("Normal").Visibility =
            state == PlayState.Ready && !LauncherOnly(selected)
                ? Visibility.Visible
                : Visibility.Collapsed;
        bool locked = tracked == selected && Session.Active;
        if (locked)
            tier = sessionTier;
        Text("Cap", (locked ? sessionCap : Limit(selected, tier)) + " FPS");
        Text("Mode", Meter.Names[tier]);
        Text("Why", ExplainCap(locked, tier));
        Text(
            "Method",
            LauncherOnly(selected) && !selected.Preview
                    ? "NVIDIA profile unavailable. Opens without changing settings."
                : LauncherOnly(selected)
                    ? "Suggested cap only. This launcher opens without changing settings."
                : selected.FileMode
                    ? "Temporary game settings. Your graphics preset and HDR preferences stay in place."
                : "Temporary NVIDIA limit · 30 FPS in background. Your graphics preset stays in place."
        );
        for (int j = 0; j < 4; j++)
            ButtonNamed(modes[j]).IsEnabled = state == PlayState.Ready;
        Control<Expander>("Overrides").Visibility =
            state == PlayState.Ready && !LauncherOnly(selected)
                ? Visibility.Visible
                : Visibility.Collapsed;
        ButtonNamed("Launch").Content = WidgetStateAction(state, selected);
        ButtonNamed("Launch").IsEnabled =
            state is PlayState.Ready or PlayState.Empty or PlayState.Recovery;
        if (state is PlayState.Closing or PlayState.Waiting or PlayState.Recovery)
            Text("Why", WidgetSessionDetails(state));
        if (state == PlayState.External)
        {
            Text("GameName", running.Name);
            Text("Cap", "—");
            Text("Mode", "Monitoring only");
            Text("CapLabel", "EXTERNAL GAME");
            Text("Why", "No launch limit applied by WHAT NOW.");
            Text("Method", "Your selected profile will be available after this game closes.");
        }
        if (state == PlayState.Recovery)
        {
            Text("Cap", "—");
            Text("CapLabel", "RESTORE PENDING");
            Text("Mode", "Open History");
            Text("Method", "Your recovery file is preserved until the settings are restored.");
        }
        if (state == PlayState.Empty)
        {
            Text("Initial", "+");
            Text("GameName", "Choose your first game");
            Text("Cap", "—");
            Text("Why", "Open Games to add a game or scan your libraries.");
            Text("Method", "Monitoring works without a linked game.");

            Text("Mode", "");
            Text("CapLabel", "");
        }
        ButtonNamed("Pick").Visibility =
            playing || state == PlayState.Empty ? Visibility.Collapsed : Visibility.Visible;
        var recover = ButtonNamed("Recover");
        recover.Visibility = Session.Active ? Visibility.Visible : Visibility.Collapsed;
        recover.IsEnabled = state is PlayState.Recovery or PlayState.Waiting or PlayState.Closing;
        recover.Content = state switch
        {
            PlayState.Recovery => "Retry restore",
            PlayState.Closing => "Restore now",
            PlayState.Playing => "Settings will restore when the game closes",
            _ => "Cancel pending launch and restore",
        };
        if (page == 0)
            PaintLaunchDetails(state);
        Text("Details", recoveryError ?? "");
        Control<TextBlock>("Details").Visibility =
            recoveryError == null ? Visibility.Collapsed : Visibility.Visible;
        if (DateTime.UtcNow > noticeTill)
            Text(
                "Note",
                SessionMessage(state) != "" ? WidgetSessionDetails(state)
                    : page == 1 ? status
                    : "WHAT NOW   ·   "
                        + (
                            !brightness.Profiles.Any(p => p.Enabled) ? "Displays unmanaged"
                            : paused ? "Display schedule paused"
                            : manual == "" ? "Automatic brightness"
                            : manual + " held"
                        )
            );
    }

    static void Confirm(string question, Action yes)
    {
        try
        {
            if (
                MessageBox.Show(
                    dashboard,
                    question,
                    "WHAT NOW",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question
                ) == MessageBoxResult.Yes
            )
                yes();
        }
        finally
        {
            if (dashboard.IsVisible)
                dashboard.Activate();
        }
    }

    static void Bind()
    {
        Text(
            "BuildVersion",
            $"v{typeof(Desktop).Assembly.GetName().Version.ToString(3)} · Martin Stankov"
        );
        Text("AboutBuild", Control<TextBlock>("BuildVersion").Text);
        Wire("ReadDisplays", () =>
        {
            if (!PeriodDirty() || ResolveEdits())
                RenderScreens();
        });
        BindPerformance();
        for (int i = 0; i < tabs.Length; i++)
        {
            int j = i;
            Wire(tabs[i], () =>
            {
                if (page != j || Control<StackPanel>("SetupPage").IsVisible)
                    Tab(j);
            });
        }
        for (int i = 0; i < 4; i++)
        {
            int j = i;
            Wire(modes[i], () =>
            {
                overrideMode = j - 1;
                Refresh();
            });
            Wire("Slot" + i, () =>
            {
                if (j != slot && ResolveEdits())
                    EditPeriod(j);
            });
        }
        Wire("Save", SaveLevels);
        Wire("Schedule", () =>
        {
            if (!ResolveEdits())
                return;
            manual = "";
            paused = false;
            Tick(true);
            Fill();
            Refresh();
        });
        Wire("Pause", () =>
        {
            if (!ResolveEdits())
                return;
            paused = true;
            Refresh();
            Notify("Brightness paused at the current levels.");
        });
        Wire("Hold", () =>
        {
            if (!ResolveEdits())
                return;
            manual = Row(slot)[1];
            paused = false;
            Tick(true);
            Fill();
            Refresh();
        });
        BindShell();
        Wire("Pick", () => Tab(4));
        Wire("ReviewLoad", () => OpenReview(dashboard));
        Wire("PowerAction", () => OpenHealth(ButtonNamed("PowerAction")));

        Wire("Normal", () => LaunchUnchanged(selected));
        Wire("Launch", PrimaryAction);
        Wire("Startup", () =>
        {
            Toggle();
            Tab(5);
        });
        Wire("Recover", () =>
            Confirm("Restore the temporary settings now? This does not close the launcher.", () =>
            {
                if (recoveryError != null)
                    ResumeSession();
                else
                    EndSession();
                Refresh();
                PaintWidget();
            })
        );
        Wire("Guide", () =>
            Process.Start(
                "notepad.exe",
                "\"" + Path.Combine(AppContext.BaseDirectory, "README.md") + "\""
            )
        );
        Wire("Exit", RequestExit);
        dashboard.Closing += (s, e) =>
        {
            if (!quitting)
            {
                e.Cancel = true;
                Hide();
            }
        };
    }
}
