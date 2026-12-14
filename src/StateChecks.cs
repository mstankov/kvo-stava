using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace KvoStava;

internal static partial class Desktop
{
    static void StateChecks(Action<bool, string> check)
    {
        if (!testing)
            throw new InvalidOperationException("Run the isolated checks with /test.");
        void Click(string name) =>
            ButtonNamed(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(ValidSchedule(defaults), "valid schedule");
        check(!ValidSchedule([]), "empty schedule");
        check(!ValidSchedule(["07:00 A", "08:00 B", "12:00 C", "24:00 D"]), "invalid hour");
        check(!ValidSchedule(["08:00 A", "07:00 B", "12:00 C", "23:00 D"]), "unordered periods");
        check(!ValidSchedule(["07:00 A", "08:00 A", "12:00 C", "23:00 D"]), "duplicate period");
        File.WriteAllText(schedule, "broken");
        SetupDisplays();
        check(
            paused
                && ValidSchedule(File.ReadAllLines(schedule))
                && Directory.GetFiles(LocalData.Root, "*.bak").Length == 1,
            "backup broken settings"
        );
        paused = false;
        foreach (double span in new[] { 4402.5, 1237.5, 711.25, 0 })
        {
            int start = ToPixels(span, 869),
                pixel = start;
            for (int i = 0; i < 100; i++)
                pixel = ToPixels(span, ToOffset(span, pixel));
            check(pixel == start, "repeat widget positioning");
        }
        var profile = new DisplayProfile();
        int level = 42,
            writes = 0;
        void Set(int n)
        {
            writes++;
            level = n;
        }
        BrightnessService.SetLevel(profile, 30, false, () => level, Set);
        check(profile.Original == 42 && level == 30, "capture before changing");
        BrightnessService.SetLevel(profile, 30, false, () => level, Set);
        check(writes == 1, "skip repeated level");
        level = 55;
        BrightnessService.SetLevel(profile, 42, true, () => level, Set);
        check(level == 55, "keep user level");
        level = 30;
        bool rejected = false;
        try
        {
            BrightnessService.SetLevel(profile, 60, false, () => level, _ => { });
        }
        catch (IOException)
        {
            rejected = true;
        }
        check(rejected && profile.Last == 30 && profile.Recheck, "failed readback not cached");
        BrightnessService.SetLevel(profile, 60, false, () => level, Set);
        check(
            level == 60 && profile.Last == 60 && profile.Original == 42,
            "retry without replacing original"
        );
        BrightnessService.SetLevel(profile, 42, true, () => level, Set);
        check(level == 42, "restored initial");
        Tab(4);
        Click("ClearFilters");
        check(!starOnly && !recentOnly && Control<TextBox>("Search").Text == "", "reset filters");
        Click("Dismiss");
        check(Control<Border>("Welcome").Visibility == Visibility.Collapsed, "dismiss");
        selected = Title.All[0];
        selected.Installed = false;
        Tab(0);
        check(
            CurrentState == PlayState.Empty && !ButtonNamed("Configure").IsEnabled,
            "empty library"
        );
        check(
            ButtonNamed("Launch").IsEnabled
                && ButtonNamed("Launch").Content.ToString() == "Add game",
            "empty action"
        );
        selected.Installed = true;
        // A driver-managed game has different launch choices on a clean Windows runner.
        data = new Meter { Adapter = null };
        Refresh();
        check(
            CurrentState == PlayState.Ready
                && ButtonNamed("Normal").Visibility == Visibility.Collapsed
                && ButtonNamed("Launch").IsEnabled,
            "no adapter keeps launcher available without redundant direct action"
        );
        data.Adapter = new VideoAdapter(
            new(0, 0x52),
            "Fixture NVIDIA",
            VideoAdapters.Nvidia,
            8UL << 30,
            false
        );
        Refresh();
        check(
            CurrentState == PlayState.Ready
                && ButtonNamed("Normal").Visibility == Visibility.Visible,
            "direct launch available"
        );
        running = Title.All[1];
        Refresh();
        check(
            CurrentState == PlayState.External
                && Control<TextBlock>("GameName").Text == running.Name
                && Control<TextBlock>("Cap").Text == "—",
            "external launch"
        );
        noticeTill = DateTime.MinValue;
        WidgetPreview("External.png");
        check(
            WidgetButton("Go").Visibility == Visibility.Collapsed
                && WidgetControl<Border>("Chart").Visibility == Visibility.Visible,
            "external monitoring layout"
        );
        widget.Width = 318;
        widget.Height = 192;
        var homeSort = mainRanks.Index;
        var tabs = WidgetControl<System.Windows.Controls.Primitives.UniformGrid>("RankTabs");
        ((Button)tabs.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        WidgetPreview("Compact.png");
        check(widgetRanks.Index == 1 && mainRanks.Index == homeSort, "independent CPU tab");
        widget.Width = 368;
        widget.Height = 432;
        running = null;
        WidgetPreview("Ready.png");
        widget.Width = 505;
        widget.Height = 567;
        widget.Topmost = true;
        WidgetPreview("Philips.png");
        widget.Topmost = false;
        widget.Width = 318;
        widget.Height = 388;
        WidgetPreview("Minimum.png");
        widget.Width = 368;
        widget.Height = 432;
        tracked = selected;
        seen = false;
        deadline = DateTime.UtcNow.AddMinutes(2);
        check(
            CurrentState == PlayState.Waiting && SessionMessage(CurrentState).Contains("History"),
            "waiting for game"
        );
        seen = true;
        missingSince = DateTime.MinValue;
        check(CurrentState == PlayState.Playing, "game detected");
        widget.Show();
        widget.Height = 201;
        LayoutHud();
        PaintWidget();
        check(WidgetButton("Go").Content.ToString() == "Playing", "playing action");
        missingSince = DateTime.UtcNow;
        Refresh();
        check(
            CurrentState == PlayState.Closing
                && Control<TextBlock>("Why").Text.Contains("restoring"),
            "restore grace"
        );
        check(StateAction(CurrentState, selected) == "Restoring soon", "widget grace action");
        PaintWidget();
        check(WidgetControl<TextBlock>("Work").Text == "Restoring soon", "compact restore");
        widget.Hide();
        tracked = null;
        seen = false;
        missingSince = DateTime.MinValue;
        File.WriteAllText(Session.Pending, "bad header");
        ResumeSession();
        Refresh();
        check(
            CurrentState == PlayState.Recovery && Session.Active && recoveryError != null,
            "corrupt recovery"
        );
        check(
            ButtonNamed("Launch").IsEnabled
                && ButtonNamed("Launch").Content.ToString() == "Review recovery",
            "review recovery"
        );
        File.WriteAllText(Session.Pending, "570|8|180");
        ResumeSession();
        check(Session.Active && tracked == null, "invalid tier retained");
        File.Delete(Session.Pending);
        recoveryError = null;
        Tab(3);
        check(!ProfileDirty(), "clean preferences");
        Control<CheckBox>("Eco").IsChecked = !settings[selected.ID].Eco;
        check(ProfileDirty(), "dirty preferences");
        FillPerformance();
        check(!ProfileDirty(), "discard changes");
        data = new Meter { Ram = 16, CPU = 15 };
        Refresh();
        check(Control<TextBlock>("Core").Text.Contains("GPU —"), "GPU unavailable");
        RecordChart();
        check(historySamples.Last().Gpu.Used == null, "no fake GPU line");
        historySamples.Clear();
        AddTestSample(0, 27, null);
        AddTestSample(1, 64, null);
        Plot();
        check(
            mainHistory.Move(System.Windows.Input.Key.Home)
                && mainHistory.Selected == 0
                && System
                    .Windows.Automation.AutomationProperties.GetItemStatus(Control<Grid>("Plot"))
                    .Contains("CPU 27%   GPU —"),
            "inspect first real sample with unavailable GPU"
        );
        check(
            mainHistory.Move(System.Windows.Input.Key.Right)
                && mainHistory.Selected == 1
                && mainHistory.Move(System.Windows.Input.Key.Right)
                && mainHistory.Selected == 1,
            "chart keyboard inspection stops at latest sample"
        );
        historySamples.Clear();
        Plot();
        check(
            !mainHistory.Move(System.Windows.Input.Key.End) && mainHistory.Selected == -1,
            "empty chart hides inspection"
        );
        check(!CanAnimate, "static QA captures respect reduced motion");
        Tab(0);
        check(ReadMeter(2).Description.Contains("unavailable"), "no invented VRAM capacity");
        Tab(3);
        previous = -1;
        UpdateMood();
        check(previous == 0, "initial mood");
        data.CPU = 98;
        UpdateMood();
        check(previous == 0, "ignore single spike");
        UpdateMood();
        check(
            previous == 3 && Control<TextBlock>("LoadReason").Text.Contains("CPU"),
            "explain sustained load"
        );
        data = new Meter
        {
            Valid = true,
            Ram = 20,
            Capacity = 16,
            Free = 4,
            GPU = 86,
        };
        check(Pressure.Level(data) == 2, "GPU stress");
        data.GPU = 50;
        check(Pressure.Level(data) == 1, "curious");
        check(ReadAvatar() == 0, "default gamer");
        check(
            Panel.Percentage(128, 255) == 50 && Panel.HardwareLevel(50, 255) == 128,
            "native DDC scale"
        );
        check(Panel.Percentage(30, 100) == 30, "standard DDC scale");
        int coarse = 25;
        BrightnessService.SetLevel(
            new DisplayProfile(),
            32,
            false,
            () => coarse,
            n => coarse = 30,
            n => Panel.Percentage(Panel.HardwareLevel(n, 20), 20)
        );
        check(coarse == 30, "coarse DDC readback");
        var accent = Theme.Brush("Accent").Color;
        Theme.Apply(1, true);
        Theme.Apply(2, false);
        check(Theme.Brush("Accent").Color != accent, "switch during transition");
        Theme.Apply(0, false);
        for (int i = 0; i < Mascot.Names.Length; i++)
        {
            SelectAvatar(i);
            check(dashboard.Icon == Mascot.ImageFor(1, 0), "stable app icon");
            check(
                ReadAvatar() == i
                    && WidgetControl<Image>("TinyMascot").Source == Mascot.ImageFor(previous, i),
                "mascot persisted and applied"
            );
            for (int j = 0; j < 4; j++)
                check(
                    Mascot.IconFor(j).Width == 32 && Mascot.ImageFor(j).PixelWidth == 256,
                    "portrait and tray icon"
                );
        }
        File.WriteAllText(AvatarFile, "unrecognized");
        check(ReadAvatar() == 0, "invalid avatar fallback");
        var snapshot = ProcessSnapshot.Create(
            new()
            {
                [3] = "Game",
                [4] = "node",
                [2] = "NODE",
            },
            new()
            {
                [6] = 0,
                [1] = 9,
                [2] = 8,
                [3] = 11,
                [4] = 9,
                [5] = double.NaN,
            },
            new() { [2] = 6, [4] = 10 },
            new() { [2] = 128, [4] = 512 },
            new(),
            ["game"]
        );
        OpenProcesses(dashboard, 0);
        processWindow?.Update(snapshot);
        check(processWindow != null && processWindow.Check(), "process popup search and reset");
        var ranked = Ranking.Build(snapshot.Groups, g => g.Cpu, "Idle");
        check(
            ranked.Rows.Length == 3
                && ranked.Rows[0].App.Summary == "Node.js ×2"
                && ranked.Rows[0].Usage == 17,
            "group worker CPU"
        );
        check(
            snapshot.Rows.Length == 6
                && snapshot.Background.Length == 1
                && snapshot.Background[0].Gpu == 10
                && snapshot.Background[0].Vram == 640,
            "exclude game and aggregate workers"
        );
        check(
            Ranking.Failed(new UnauthorizedAccessException()).Status == "Access denied",
            "restricted counters"
        );
        RefreshStartup(() => throw new UnauthorizedAccessException());
        check(!ButtonNamed("Startup").IsEnabled, "restricted registry");
        RefreshStartup(() => false);
        check(ButtonNamed("Startup").IsEnabled, "registry retry");
        bool blocked = false;
        try
        {
            LocalData.CheckFolder(AvatarFile);
        }
        catch (IOException)
        {
            blocked = true;
        }
        check(blocked, "unusable settings location");
        selected = Title.All[^1];
        Tab(0);
        Tab(3);
        check(
            !ButtonNamed("SavePerf").IsEnabled && ButtonNamed("Vanilla").IsEnabled,
            "launcher only"
        );
    }
}
