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
        report.Add(data);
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
        ButtonNamed(id).Background = new SolidColorBrush(
            active ? Color.FromRgb(87, 75, 147) : Color.FromRgb(35, 41, 57)
        );
    }

    static void Tab(int p)
    {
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
        if (p == 1)
            Fill();
        if (p == 3)
            FillPerformance();
        if (p == 2)
            Text("Summary", report.Latest());
        if (p == 5 || p == 2)
        {
            ButtonNamed("Startup").Content = Startup()
                ? "Disable launch at sign-in"
                : "Launch at sign-in";
            Control<TextBox>("History").Text = File.Exists(history)
                ? File.ReadAllText(history)
                : "Smart Launch sessions will appear here.";
        }
        Refresh();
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
        RefreshPerformance();
        var m = data;
        int tier = overrideMode < 0 ? settings[selected.ID].Tier(m, selected) : overrideMode;
        Text("VRAM", m.Valid ? m.Free.ToString("0.0") + " GiB" : "—");
        Text("GPU", m.Valid ? m.GPU + "%" : "—");
        Text("CPU", samples.Count < 2 ? "…" : m.CPU + "%");
        Text(
            "Editors",
            "Unity   "
                + m.Unity
                + "      ·      Blender   "
                + m.Blender
                + "      ·      Shader workers   "
                + m.Builds
        );
        Text(
            "Live",
            tracked != null ? "●  Session"
                : running != null ? "●  In game"
                : "●  Monitoring"
        );
        ButtonNamed("Pick").IsEnabled = tracked == null;
        UpdateShell();
        for (int i = 0; i < 4; i++)
            Highlight(modes[i], overrideMode == i - 1);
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
            ButtonNamed(modes[j]).IsEnabled = tracked == null;
        ButtonNamed("Launch").Content =
            tracked != null ? (seen ? "Session active" : "Waiting for game…")
            : running != null ? "Game already open"
            : Session.Active ? "Recovery needed"
            : selected.Preview ? "Open launcher  ↗"
            : "Smart Launch  ↗";
        ButtonNamed("Launch").IsEnabled =
            selected.Installed && tracked == null && running == null && !Session.Active && !busy;
        if (!selected.Installed)
        {
            Text("Initial", "+");
            Text("GameName", "Choose your first game");
            Text("Cap", "—");
            Text("Why", "Open Games to add a game or scan your libraries.");
            Text("Method", "Monitoring works without a linked game.");
            ButtonNamed("Launch").Content = "No game selected";
            Text("Mode", "");
            Text("CapLabel", "");
        }
        ButtonNamed("Recover").IsEnabled =
            Session.Active && (tracked == null || !tracked.Running());
        Text(
            "Details",
            string.Format(
                "RAM free   {0:0.0} GiB     ·     GPU power   {1} W\n{2}",
                m.Ram,
                m.Watts,
                status
            )
        );
        if (DateTime.UtcNow > noticeTill)
            Text(
                "Note",
                page == 0 && m.Valid && m.Free < 3 && tracked == null && running == null
                        ? "Low VRAM. A frame cap cannot free memory used by other apps. Consider waiting for builds to finish."
                    : tracked != null
                        ? tracked.Name
                            + (
                                seen
                                    ? "  ·  Restores on exit"
                                    : "  ·  Launch within 5 minutes or cancel in Activity"
                            )
                    : running != null ? running.Name + "  ·  External launch, no game changes"
                    : Session.Active ? "Restore pending settings in Activity."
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
                EditPeriod(j);
            });
        }
        Wire("Save", SaveLevels);
        Wire("Schedule", () =>
        {
            manual = "";
            paused = false;
            Tick(true);
            Fill();
            Refresh();
        });
        Wire("Pause", () =>
        {
            paused = true;
            Fill();
            Notify("Brightness paused at the current levels.");
        });
        Wire("Hold", () =>
        {
            manual = Row(slot)[1];
            paused = false;
            Tick(true);
            Fill();
            Refresh();
        });
        BindShell();
        Wire("Pick", () => Tab(4));
        Wire("Configure", () => Tab(3));
        Wire("Launch", Launch);
        Wire("Startup", () =>
        {
            Toggle();
            Tab(5);
        });
        Wire("Recover", () =>
            Confirm(
                "Restore the temporary settings now? This does not close the launcher.",
                EndSession
            )
        );
        Wire("Guide", () =>
            Process.Start(
                "notepad.exe",
                "\"" + Path.Combine(AppContext.BaseDirectory, "README.md") + "\""
            )
        );
        Wire("Exit", () =>
        {
            if (Session.Active)
            {
                Notify("Finish or restore the active game session first.");
                return;
            }
            Restore();
        });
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
