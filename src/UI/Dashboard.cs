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
        sumPower,
        sumGpu;
    static double lowestFree;

    static void Track()
    {
        report.Add(data, FreshCooling());
        if (!data.Valid)
            return;
        countSamples++;
        sumPower += data.Watts;
        sumGpu += data.GPU;
        lowestFree = Math.Min(lowestFree, data.Free);
    }

    static void ResetTrack()
    {
        countSamples = sumPower = sumGpu = 0;
        lowestFree = 100;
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
            "PerfTab",
            "LibraryTab",
            "SettingsTab",
        },
        modes =  { "Auto", "Max", "Shared", "Heavy" };

    static T Control<T>(string id)
        where T : class
    {
        return (T)dashboard.FindName(id);
    }

    static void Text(string id, string v)
    {
        Control<TextBlock>(id).Text = v;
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
            Notify(e.Message);
            Log(e.Message);
            if (widget != null && widget.IsVisible)
                Write("WNote", e.Message);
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
            File.WriteAllLines(
                history,
                new[] { DateTime.Now.ToString("MM/dd  HH:mm") + "   " + msg }.Concat(rows.Take(99))
            );
            if (dashboard != null && dashboard.IsVisible && page == 2)
                Control<TextBox>("History").Text = File.ReadAllText(history);
        }
        catch (Exception error)
        {
            System.Diagnostics.Trace.WriteLine(error.Message);
        }
    }

    static void Highlight(string id, bool active)
    {
        ButtonNamed(id).Background = active ? Theme.Brush("SelectedFill") : Brushes.Transparent;
    }

    static void Tab(int p)
    {
        if (page != p && !ResolveEdits())
            return;
        bool changed = page != p;
        page = p;
        var names = new[] { "Play", "Screens", "More", "Perf", "Library", "Settings" };
        for (int i = 0; i < tabs.Length; i++)
        {
            Control<FrameworkElement>(names[i]).Visibility =
                p == i ? Visibility.Visible : Visibility.Collapsed;
            Highlight(tabs[i], p == i);
            if (p != i)
                ButtonNamed(tabs[i]).Background = Brushes.Transparent;
        }
        Text(
            "Heading",
            new[] { "Overview", "Displays", "Activity", "Performance", "Games", "Widget & app" }[p]
        );
        if (changed)
        {
            Control<ScrollViewer>("Scroll").ScrollToTop();
            Fade(Control<FrameworkElement>(names[p]));
        }
        if (p == 4)
            Library();
        if (p == 1 && changed)
            Fill();
        if (p == 3)
        {
            FillPerformance();
            ShowPrimary();
        }
        if (p == 2)
        {
            ScanIncidents();
            Text("Summary", "Session summary unavailable.");
            Safe(() => Text("Summary", report.Latest()));
            var box = Control<TextBox>("History");
            box.Text = "Activity unavailable.";
            Safe(() =>
                box.Text = File.Exists(history)
                    ? File.ReadAllText(history)
                    : "Smart Launch sessions will appear here."
            );
        }
        if (p == 5)
            RefreshStartup(Startup);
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
        return data.Reason(selected);
    }

    static void Refresh()
    {
        PaintCooling();
        RefreshPerformance();
        mainRanks.Paint(data.Detail);
        PaintDials(overviewDials);
        if (page == 1 && DateTime.UtcNow >= nextMonitorRead)
            ReadDisplays();
        bool playing = CurrentState is PlayState.Playing or PlayState.External;
        foreach (string row in new[] { "AutoRow", "LaunchRow", "Method" })
            Control<FrameworkElement>(row).Visibility = playing
                ? Visibility.Collapsed
                : Visibility.Visible;
        Control<Border>("Poster").Height = playing ? 155 : 262;
        var m = data;
        int tier = overrideMode < 0 ? settings[selected.ID].Tier(m, selected) : overrideMode;
        Text("VRAM", m.Valid ? m.Free.ToString("0.0") + " GiB" : "—");
        Text("GPU", m.Valid ? m.GPU + "%" : "—");
        Text("CPU", samples.Count < 2 ? "…" : m.CPU + "%");
        Text("Editors", m.Detail.Processes.Summary(3));
        var state = CurrentState;
        Text(
            "Live",
            "●  "
                + (
                    state switch
                    {
                        PlayState.Empty or PlayState.Ready => "Monitoring",
                        PlayState.External => "External game",
                        PlayState.Closing => "Game closed",
                        _ => state.ToString(),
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
            state == PlayState.Ready && !selected.Preview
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
            selected.Preview ? "Suggested cap only. This launcher opens without changing settings."
                : selected.FileMode
                    ? "Temporary game settings. Your graphics preset and HDR preferences stay in place."
                : "Temporary NVIDIA limit · 30 FPS in background. Your graphics preset stays in place."
        );
        for (int j = 0; j < 4; j++)
            ButtonNamed(modes[j]).IsEnabled = state == PlayState.Ready;
        ButtonNamed("Launch").Content = StateAction(state, selected);
        ButtonNamed("Launch").IsEnabled =
            state is PlayState.Ready or PlayState.Empty or PlayState.Recovery;
        if (state is PlayState.Closing or PlayState.Waiting or PlayState.Recovery)
            Text("Why", SessionMessage(state));
        if (state == PlayState.External)
        {
            Text("GameName", running.Name);
            Text("Cap", "—");
            Text("Mode", "Monitoring only");
            Text("CapLabel", "EXTERNAL GAME");
            Text("Why", "No launch limit applied by KVO STAVA.");
            Text("Method", "Your selected profile will be available after this game closes.");
        }
        if (state == PlayState.Recovery)
        {
            Text("Cap", "—");
            Text("CapLabel", "RESTORE PENDING");
            Text("Mode", "Open Activity");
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
        Text(
            "Details",
            $"RAM free   {m.Ram:0.0} GiB     ·     {GpuDetails(m)}\n" + (recoveryError ?? status)
        );
        if (DateTime.UtcNow > noticeTill)
            Text(
                "Note",
                SessionMessage(state) != "" ? SessionMessage(state)
                    : page == 0 && m.Valid && m.Free < 3
                        ? "Low VRAM. A frame cap cannot free memory used by other apps."
                    : page == 1 ? status
                    : "KVO STAVA   ·   "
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
                    "KVO STAVA",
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
                if (page != j)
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
        Wire("Configure", () => Tab(3));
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
