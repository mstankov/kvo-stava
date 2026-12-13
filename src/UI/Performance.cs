using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace KvoStava;

internal static partial class Desktop
{
    static Dictionary<string, Policy> settings = Title.All.ToDictionary(
        t => t.ID,
        t => Policy.Load(t)
    );
    static readonly Dictionary<
        (string Title, int Tier, string Context, string Source),
        FrameEvidence
    > learned = new();
    static readonly Dictionary<
        string,
        (DateTime Time, FrameEnvironment Environment)
    > frameContexts = new();
    static GameIntent draftIntent;

    static string FrameSource =>
        PresentMon.Enabled ? "PresentMon"
        : File.Exists(Timing.Client) ? "FrameView"
        : null;

    static FrameEvidence Learned(Title title, Policy policy, int tier)
    {
        if (
            !policy.Learn
            || !policy.Measure
            || LauncherOnly(title)
            || FrameSource is not string source
        )
            return null;
        var now = DateTime.UtcNow;
        if (
            !frameContexts.TryGetValue(title.ID, out var cached)
            || now - cached.Time >= TimeSpan.FromSeconds(10)
        )
            frameContexts[title.ID] = cached = (now, FrameEnvironment.Observe(title, data));
        if (cached.Environment == null)
            return null;
        string key = cached.Environment.LearningKey(policy);
        var id = (title.ID, tier, key, source);
        if (!learned.TryGetValue(id, out var found) || found?.Through < now)
        {
            if (learned.Count >= 60)
                learned.Clear();
            learned[id] = found = History.Suggest(title, tier, key, source);
        }
        return found;
    }

    static int Limit(Title t, int tier)
    {
        var cfg = settings[t.ID];
        return cfg.Cap(t, tier, overrideMode < 0 ? Learned(t, cfg, tier)?.Cap ?? 0 : 0);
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
        FillProfile(cfg);
    }

    static void FillProfile(Policy cfg)
    {
        draftIntent = cfg.Intent;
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
        if (page == 4)
            RefreshGameTiles();
        if (page != 3 || editTitle == null)
            return;
        var d = data.Detail;
        var t = editTitle;
        var dirty = ProfileDirty();
        var cfg = dirty ? Draft() : settings[t.ID];
        ButtonNamed("SavePerf").Content = ProfileDirty() ? "Save changes" : "Save preferences";
        Text("PerfName", t.Installed ? t.Name : "Select a game in Games");
        Text("Temp", GpuDetails(data));
        ButtonNamed("Vanilla").ToolTip =
            "Launch without changing frame limits or saving temporary game settings.";
        Text(
            "Core",
            "CPU "
                + (data.CpuAvailable ? data.CPU + "%" : "—")
                + "   ·   Busiest thread "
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
        int tier = cfg.Tier(data, t);
        var evidence = Learned(t, cfg, tier);
        int cap = cfg.Cap(t, tier, evidence?.Cap ?? 0);
        Text(
            "Timing",
            owner == t
                    ? (
                        frameLine.Contains("Timing gaps")
                            ? "Unreliable sample · gaps in frame timing"
                            : frameLine
                    )
                : dirty ? $"Unsaved · {Policy.Name(cfg.Intent)} · {cap} FPS launch cap"
                : evidence != null && cap < cfg.Cap(t, tier, 0)
                    ? $"{cap} FPS suggested cap · {evidence.Sessions} {FrameSource} sessions · {evidence.Latest.ToLocalTime():MMM d}"
                : $"{Policy.Name(cfg.Intent)} · {cap} FPS launch cap"
        );
        Text(
            "Advice",
            owner == t
                    ? (
                        advice == ""
                            ? "Sampling needs focused play. Settings restore after exit."
                            : advice
                    )
                : LauncherOnly(t) ? "Open this title in its launcher. " + GameRequirement(t, data)
                : cfg.IntentAdvice
                    + " "
                    + GameRequirement(t, data)
                    + LearningAdvice(t, cfg, evidence)
        );
        bool free = t.Installed && tracked == null && !Session.Active;
        if (!t.Installed)
        {
            Text("Timing", "No game selected");
            Text("Advice", "You can monitor system load and background work without a game.");
        }
        else if (LauncherOnly(t))
        {
            Text("Timing", "Launcher only · no frame limit will be applied");
        }
        if (owner == t && CurrentState != PlayState.Playing)
            Text("Timing", SessionMessage(CurrentState));
        if (
            t.Installed
            && !LauncherOnly(t)
            && owner == null
            && cfg.Measure
            && !File.Exists(Timing.Client)
            && !PresentMon.Enabled
        )
            Text(
                "Advice",
                "No sampling tool detected. Connect PresentMon in Settings for FPS samples."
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
        free &= !LauncherOnly(t);
        Control<System.Windows.Controls.Primitives.UniformGrid>("Presets").IsEnabled = free;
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
        ButtonNamed("Vanilla").Content = LauncherOnly(t) ? "Open launcher" : "Launch unchanged";
        foreach (
            var (name, intent) in new (string, GameIntent)[]
            {
                ("AutoPreset", GameIntent.Auto),
                ("FastPreset", GameIntent.Fast),
                ("WorkPreset", GameIntent.Work),
                ("QuietPreset", GameIntent.Quiet),
                ("PicturePreset", GameIntent.Picture),
                ("BalancedPreset", GameIntent.Balanced),
            }
        )
        {
            var button = ButtonNamed(name);
            button.Content = Policy.Name(intent);
            button.ToolTip = new Policy(t) { Intent = intent }.IntentAdvice;
            Highlight(name, draftIntent == intent);
        }
    }

    static string GameRequirement(Title t, Meter meter)
    {
        if (meter.Adapter?.Integrated == true)
            return "Shared graphics memory varies with system RAM use.";
        if (t.Need <= 0)
            return "VRAM requirement unknown for this title.";
        string available = meter.VramAvailable ? $" {meter.Free:0.0} GiB currently free." : "";
        return $"Bundled estimate {t.Need} GiB dedicated VRAM · low confidence, settings unknown.{available}";
    }

    static string LearningAdvice(Title title, Policy preferences, FrameEvidence evidence)
    {
        if (!preferences.Measure || !preferences.Learn || evidence != null || FrameSource == null)
            return "";
        return frameContexts.TryGetValue(title.ID, out var cached) && cached.Environment != null
            ? " A learned cap needs three recent matching sessions."
            : " Learned caps need a readable game configuration, driver version and display mode.";
    }

    static Policy Draft() =>
        new Policy(editTitle)
        {
            Top = (int)Control<Slider>("Ceiling").Value,
            Min = (int)Control<Slider>("Floor").Value,
            Eco = Check("Eco"),
            Protect = Check("Protect"),
            Learn = Check("Learn"),
            Measure = Check("Measure"),
            Dynamic = Check("Dynamic"),
            Intent = draftIntent,
        };

    static void DraftProfile(bool reserve, bool eco) =>
        DraftProfile(
            eco ? GameIntent.Quiet
            : reserve ? GameIntent.Work
            : GameIntent.Fast
        );

    static void DraftProfile(GameIntent intent)
    {
        if (editTitle == null || Session.Active || LauncherOnly(editTitle))
            return;
        FillProfile(Draft().ForIntent(editTitle, intent));
        Notify("Save the preferences to use this profile on the next launch.");
    }

    static void ApplyIntent(string name)
    {
        if (
            selected == null
            || !selected.Installed
            || Session.Active
            || LauncherOnly(selected)
            || !Enum.TryParse<GameIntent>(name, true, out var intent)
            || !Enum.IsDefined(intent)
        )
            throw new InvalidOperationException(
                "The selected game or profile is no longer available."
            );
        var preferences = settings[selected.ID].ForIntent(selected, intent);
        preferences.Save(selected);
        settings[selected.ID] = preferences;
        learned.Clear();
        if (page == 3)
            FillPerformance();
    }

    static void SavePreferences()
    {
        if (editTitle == null || Session.Active)
            return;
        var p = Draft();
        p.Save(editTitle);
        settings[editTitle.ID] = p;
        learned.Clear();
        overrideMode = -1;
        FillPerformance();
        Notify("Saved for " + editTitle.Name);
    }

    static void BindPerformance()
    {
        BindHome();
        Wire("AutoPreset", () => DraftProfile(GameIntent.Auto));
        Wire("PicturePreset", () => DraftProfile(GameIntent.Picture));
        Wire("BalancedPreset", () => DraftProfile(GameIntent.Balanced));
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
            Control<Slider>(id).ValueChanged += (s, e) =>
            {
                Levels();
                RefreshPerformance();
            };
        foreach (var key in new[] { "Eco", "Protect", "Learn", "Measure", "Dynamic" })
            Control<CheckBox>(key).Click += (s, e) => RefreshPerformance();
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
