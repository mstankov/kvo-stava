using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace KvoStava;

internal static partial class Desktop
{
    static Dictionary<string, Policy> settings = Title.All.ToDictionary(
        t => t.ID,
        t => Policy.Load(t)
    );
    static Dictionary<string, int> learned = new Dictionary<string, int>();

    static int Learned(Title t, int tier)
    {
        string id = t.ID + "." + tier;
        if (!learned.ContainsKey(id))
            learned[id] = History.Suggest(t, tier);
        return learned[id];
    }

    static int Limit(Title t, int tier)
    {
        var cfg = settings[t.ID];
        return cfg.Cap(t, tier, overrideMode < 0 ? Learned(t, tier) : 0);
    }

    static void Levels()
    {
        var a = Control<Slider>("Ceiling");
        var b = Control<Slider>("Floor");
        b.Maximum = a.Value;
        Text("CeilingVal", a.Value + " FPS");
        Text("FloorVal", b.Value + " FPS");
    }

    static bool Check(string name)
    {
        return Control<CheckBox>(name).IsChecked == true;
    }

    static void FillPerformance()
    {
        editTitle = tracked ?? selected;
        var cfg = settings[editTitle.ID];
        Control<Slider>("Ceiling").Value = cfg.Top;
        Control<Slider>("Floor").Value = cfg.Min;
        Control<CheckBox>("Eco").IsChecked = cfg.Eco;
        Control<CheckBox>("Protect").IsChecked = cfg.Protect;
        Control<CheckBox>("Learn").IsChecked = cfg.Learn;
        Control<CheckBox>("Measure").IsChecked = cfg.Measure;
        Control<CheckBox>("Dynamic").IsChecked = cfg.Dynamic;
        Control<CheckBox>("Dynamic").Visibility =
            editTitle.ID == "2694490" ? Visibility.Visible : Visibility.Collapsed;
        Levels();
        RefreshPerformance();
    }

    static void RefreshPerformance()
    {
        if (page != 3 || editTitle == null)
            return;
        var d = data.Detail;
        var t = editTitle;
        var cfg = settings[t.ID];
        ButtonNamed("SavePerf").Content = ProfileDirty() ? "Save changes" : "Save preferences";
        Text("PerfName", t.Installed ? t.Name : "Select a game in Games");
        Text("Temp", GpuDetails(data));
        ButtonNamed("Vanilla").ToolTip =
            "Launch without changing frame limits or saving temporary game settings.";
        Text(
            "Core",
            "CPU "
                + data.CPU
                + "%   ·   Busiest thread "
                + (d.Peak < 0 ? "—" : d.Peak + "%")
                + "   ·   GPU "
                + (data.Valid ? data.GPU + "%" : "—")
        );
        Text(
            "Creative",
            "Background peaks   "
                + d.BackgroundCPU
                + "% CPU   /   "
                + (d.BackgroundGPU < 0 ? "—" : d.BackgroundGPU + "%")
                + " GPU   ·   "
                + d.Processes.Summary(2)
        );
        int suggestion = Learned(t, cfg.Tier(data, t));
        Text(
            "Timing",
            owner == t
                    ? (
                        frameLine.Contains("Timing gaps")
                            ? "Unreliable sample · gaps in frame timing"
                            : frameLine
                    )
                : suggestion > 0 && cfg.Learn && cfg.Measure
                    ? "History suggests " + suggestion + " FPS"
                : "Next launch   ·   " + cfg.Cap(t, cfg.Tier(data, t), suggestion) + " FPS in Auto"
        );
        Text(
            "Advice",
            owner == t
                    ? (
                        advice == ""
                            ? "Sampling needs focused play. Settings restore after exit."
                            : advice
                    )
                : t.Preview ? "Recommendation only. No settings are written for this title."
                : "Auto adjusts the launch cap. A minimum is a preference, not guaranteed performance."
        );
        bool free = t.Installed && tracked == null && !Session.Active;
        if (!t.Installed)
        {
            Text("Timing", "No game selected");
            Text("Advice", "You can monitor system load and background work without a game.");
        }
        else if (t.Preview)
        {
            Text("Timing", "Launcher only · no frame limit will be applied");
        }
        if (owner == t && CurrentState != PlayState.Playing)
            Text("Timing", SessionMessage(CurrentState));
        if (
            t.Installed
            && !t.Preview
            && owner == null
            && cfg.Measure
            && !File.Exists(Timing.Client)
            && !PresentMon.Enabled
        )
            Text(
                "Advice",
                "No sampling tool detected. Connect PresentMon in Widget & app for FPS samples."
            );
        ButtonNamed("Vanilla").IsEnabled = t.Installed && free && running == null;
        ButtonNamed("QueueShot").IsEnabled =
            (PresentMon.Enabled || File.Exists(Timing.Client))
            && owner == t
            && CurrentState == PlayState.Playing
            && cfg.Measure
            && capture == null;
        ButtonNamed("QueueShot").Content =
            queued ? "Cancel sample"
            : capture != null ? "Sampling…"
            : "Sample on return";
        free &= !t.Preview;
        ButtonNamed("SavePerf").IsEnabled = ButtonNamed("Defaults").IsEnabled = free;
        foreach (
            string id in new[]
            {
                "Ceiling",
                "Floor",
                "Eco",
                "Protect",
                "Learn",
                "Measure",
                "Dynamic",
            }
        )
            Control<FrameworkElement>(id).IsEnabled = free;
        Control<CheckBox>("Learn").IsEnabled = free && Check("Measure");
        ButtonNamed("QueueShot").Visibility =
            owner == t ? Visibility.Visible : Visibility.Collapsed;
        ButtonNamed("Vanilla").Content = t.Preview ? "Open launcher" : "Launch unchanged";
    }

    static void SavePreferences()
    {
        if (editTitle == null || Session.Active)
            return;
        var p = new Policy(editTitle)
        {
            Top = (int)Control<Slider>("Ceiling").Value,
            Min = (int)Control<Slider>("Floor").Value,
            Eco = Check("Eco"),
            Protect = Check("Protect"),
            Learn = Check("Learn"),
            Measure = Check("Measure"),
            Dynamic = Check("Dynamic"),
        };
        p.Save(editTitle);
        settings[editTitle.ID] = p;
        overrideMode = -1;
        FillPerformance();
        Notify("Saved for " + editTitle.Name);
    }

    static void BindPerformance()
    {
        reference = ThermalReference.Load();
        Wire("SaveReference", SaveReference);
        Wire("ScanIncidents", ScanIncidents);
        Wire("GpuIntake", () => FanAdvice("gpu"));
        Wire("SharedFans", () => FanAdvice("shared"));
        Wire("Radiator", () => FanAdvice("cpu"));
        FanAdvice("shared");
        Control<Expander>("CoolDetails").Expanded += (_, _) => Safe(PaintCooling);
        Control<Grid>("CoolGraph").SizeChanged += (_, _) => Safe(PaintCooling);
        foreach (string id in new[] { "Ceiling", "Floor" })
            Control<Slider>(id).ValueChanged += (s, e) => Levels();
        Control<CheckBox>("Measure").Click += (s, e) => RefreshPerformance();
        Wire("SavePerf", SavePreferences);
        Wire("Defaults", () =>
            Confirm("Reset preferences and learned samples for " + editTitle.Name + "?", () =>
            {
                if (Session.Active)
                    return;
                File.Delete(History.PathFor(editTitle));
                File.Delete(Policy.FileName(editTitle));
                settings[editTitle.ID] = new Policy(editTitle);
                learned.Clear();
                FillPerformance();
                Notify("Game defaults restored.");
            })
        );
        Wire("QueueShot", () =>
        {
            queued = !queued;
            Notify(
                queued
                    ? "Return to the game and keep it focused for 15 seconds."
                    : "Sample request cancelled."
            );
            RefreshPerformance();
        });
        Wire("Vanilla", () => LaunchUnchanged(editTitle));
    }
}
