using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace KvoStava;

internal static partial class Desktop
{
    static void CheckCooling(Action<bool, string> check)
    {
        var memory = new SustainedLoad("RAM");
        var time = DateTime.UtcNow;
        memory.Update(time, 0.2, 16);
        memory.Update(time.AddSeconds(10), 0.2, 16);
        check(!memory.Active, "ignore short pressure");
        memory.Update(time.AddSeconds(15), 0.2, 16);
        check(memory.Active, "sustained pressure");
        memory.Update(time.AddSeconds(18), 0.9, 16);
        check(memory.Active, "memory recovery margin");
        memory.Update(time.AddSeconds(21), 0, 0);
        check(!memory.Active, "unknown memory clears");
        var history = new CoolingHistory();
        var now = DateTimeOffset.Now;
        CoolingView Add(
            int seconds,
            int temperature,
            uint? rpm,
            ulong hardware = 5,
            ulong software = 0
        ) =>
            history.Add(
                new(
                    now.AddSeconds(seconds),
                    temperature,
                    150,
                    [new(1, rpm, "Auto"), new(2, 1200, "Auto")],
                    hardware,
                    software
                )
            );
        check(Add(0, 43, 0).Warning == null, "idle and counter baseline");
        check(Add(3, 55, 1200).Events[0].Contains("started"), "fan start");
        check(Add(6, 66, 0).Events[0].Contains("stopped"), "fan stop");
        check(Add(9, 72, 0).Warning == null, "spin up grace");
        check(Add(15, 74, 0).StoppedFan, "rising heat with stopped fan");
        check(Add(18, 76, null).Warning == null, "unknown RPM");
        check(Add(21, 70, 1300, 0).Warning == null, "counter reset");
        var hot = Add(24, 70, 1300, 1);
        check(hot.Warning != null && hot.Events[0].Contains("Hardware"), "hardware slowdown");
        check(Add(27, 70, 1350, 1).AlertId == hot.AlertId, "suppress repeat alerts");
        check(Add(65, 70, 1350, 1).Warning == null, "warning clears");
        check(Add(68, 70, 1350, 1, 1).Events[0].Contains("Software"), "software slowdown");
        check(Add(700, 42, 0).History.Length == 1, "discard stale readings");
        using var sample = System.Text.Json.JsonDocument.Parse(
            """[{"SensorValues":{"READING_TEMP":[{"ReadingLocationName":"CPU Package","Value":55,"IsValid":1}],"READING_FAN":[{"ReadingLocationName":"CPU_OPT","Value":2870,"IsValid":1}]}}]"""
        );
        BoardSensors.Latest = BoardSensors.ParseReport(sample.RootElement, now.AddHours(-2));
        check(
            BoardSensors.Latest is { Live: false, Values.Length: 2 },
            "board snapshot is historical"
        );
        var plot = new CoolingHistory();
        for (int i = 0; i <= 200; i++)
        {
            int c = 48 + (int)(14 * Math.Sin(i / 25d));
            uint rpm = c < 38 ? 0u : (uint)(1000 + c * 10);
            DiagnosticsLog.Latest = plot.Add(
                new(
                    now.AddSeconds(3 * i - 600),
                    c,
                    125,
                    [new(1, rpm, "Auto"), new(2, rpm, "Auto")],
                    0,
                    0
                )
            );
        }
        Tab(6);
        Control<Expander>("CoolDetails").IsExpanded = true;
        dashboard.UpdateLayout();
        PaintCooling();
        check(Control<TextBlock>("BoardSource").Text.Contains("Snapshot"), "snapshot label");
        check(
            Control<System.Windows.Shapes.Polyline>("CoolSpeed").Points.Count == 201,
            "fan history"
        );
        check(Control<TextBlock>("CoolBands").Text.Contains("100–149 W"), "compare similar loads");
        check(CoolingHistory.PowerBands([]).Contains("Collecting"), "wait for power data");
        Capture("Cooling");
        widget.Width = 318;
        widget.Height = 192;
        DiagnosticsLog.Latest = hot with
        {
            Current = hot.Current with { Time = DateTimeOffset.Now },
        };
        WidgetPreview("Heat.png");
        check(WidgetControl<TextBlock>("ThermalBadge").Text.Contains("Heat"), "thermal badge");
        check(WidgetControl<TextBlock>("Thermal").Text == "70 °C · 150 W", "retain readings");
        DiagnosticsLog.Latest = DiagnosticsLog.Latest with
        {
            Current = hot.Current with { Time = DateTimeOffset.Now.AddMinutes(-1) },
        };
        WidgetPreview("Stale.png");
        check(
            WidgetControl<TextBlock>("ThermalBadge").Visibility == Visibility.Collapsed,
            "stale warning clears"
        );

        Control<Expander>("CoolDetails").IsExpanded = false;
        DiagnosticsLog.Latest = null;
        BoardSensors.Latest = null;
    }

    static void CheckHardwareHealth(Action<bool, string> check)
    {
        var time = DateTimeOffset.Now;
        var item = new SystemIncident(time, "Restart", true);
        IncidentReading Prior(int seconds) =>
            new(time.AddSeconds(-seconds), 60, 120, null, 4, "Game");
        check(
            IncidentHistory.Parse("{") == null && IncidentHistory.Parse("null") == null,
            "incomplete sample"
        );
        check(
            IncidentHistory.Describe(item, [Prior(-1), Prior(301)]).Contains("No nearby"),
            "ignore stale and future readings"
        );
        check(
            IncidentHistory.Describe(item, [Prior(26), Prior(14)]).Contains("14 s earlier"),
            "nearest prior reading"
        );
        check(
            IncidentHistory
                .Describe(item, [Prior(4) with { UptimeSeconds = 9 }])
                .Contains("No nearby"),
            "exclude boot readings"
        );
        check(
            IncidentHistory.Scan(() => throw new UnauthorizedAccessException()).Contains("denied"),
            "system log access denied"
        );
        check(IncidentHistory.Scan(() => []).Contains("No matching"), "empty event log");
        check(IncidentHistory.Scan(() => [item]).Contains("Restart"), "incident list");
        var rows = new CoolingReading[20];
        for (int i = 0; i < rows.Length; i++)
            rows[i] = new(time.AddSeconds(i - 20), 65, 151, [], null, null, "Example");
        var baseline = new ThermalReference("Example", time, ThermalReference.Group(rows));
        check(
            baseline.Bands.Length == 1 && ThermalReference.Group(rows[..19]).Length == 0,
            "baseline coverage"
        );
        check(baseline.Compare("Other", baseline.Bands).Contains("different"), "GPU changed");
        check(
            baseline.Compare("Example", [new(150, 70, 25)]).Contains("+5"),
            "temperature comparison"
        );
        check(
            LaunchConcern(null, false, false) == null
                && LaunchConcern(null, true, true).Contains("RAM and VRAM"),
            "launch advice"
        );
        var wmi = new BoardSnapshot(time, "Example", [], true, 58);
        check(BoardSensors.SingleGpuTemperature(wmi, time) == 58, "single provider GPU");
        check(
            BoardSensors.SingleGpuTemperature(wmi with { Live = false }, time) == null
                && BoardSensors.SingleGpuTemperature(wmi, time.AddSeconds(31)) == null,
            "skip stale or snapshot GPU"
        );
        Tab(6);
        var unavailable = new CoolingHistory().Add(new(time, null, null, [], null, null));
        DiagnosticsLog.Latest = unavailable;
        Control<Expander>("CoolDetails").IsExpanded = true;
        Control<Expander>("FanGuide").IsExpanded = true;
        PaintCooling();
        check(!ButtonNamed("SaveReference").IsEnabled && unavailable.Warning == null, "no NVML");
        File.WriteAllText(ThermalReference.FileName, "{");
        check(ThermalReference.Load() == null, "corrupt baseline ignored");
        File.WriteAllText(
            ThermalReference.FileName,
            System.Text.Json.JsonSerializer.Serialize(baseline)
        );
        check(ThermalReference.Load()?.Bands[0].Count == 20, "baseline persistence");
        FanAdvice("gpu");
        check(Control<TextBlock>("FanAdvice").Text.Contains("GPU intake"), "role suggestion");
        check(
            Control<StackPanel>("LiveGraph").Visibility == Visibility.Collapsed
                && Control<StackPanel>("PowerComparison").Visibility == Visibility.Collapsed,
            "unsupported charts hidden"
        );
        Capture("FanGuide");
        DiagnosticsLog.Latest = null;
        var reportFixture = new Report();
        reportFixture.Start();
        reportFixture.Add(
            new Meter
            {
                CPU = 76,
                Valid = true,
                Capacity = 16,
                Free = 3,
                Temp = 67,
            }
        );
        reportFixture.Frame(new Timing { P99 = 33 });
        reportFixture.Finish("Test", "Done");
        check(
            reportFixture.Latest().Contains("67 °C") && reportFixture.Latest().Contains("p99"),
            "session report"
        );
        Tab(6);
        Text("IncidentList", IncidentHistory.Describe(item, [Prior(30)]));
        Control<Expander>("CoolDetails").IsExpanded = false;
        dashboard.UpdateLayout();
        Control<TextBlock>("IncidentList").BringIntoView();
        Capture("Incidents");
    }

    static void RunChecks()
    {
        if (!testing)
            return;
        int count = 0;
        Action<bool, string> check = (ok, msg) =>
        {
            if (!ok)
                throw new Exception(msg);
            count++;
        };
        Action<Button> click = b => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(
            RunningTitles.Read().Contains("WhatNow"),
            "fresh launch snapshot includes current process"
        );
        dashboard.Width = 910;
        dashboard.Height = 620;
        dashboard.Show();
        foreach (int p in new[] { 0, 1, 2, 3, 4, 5, 6, 7 })
        {
            click(ButtonNamed(tabs[p]));
            dashboard.UpdateLayout();
            check(page == p, "navigation");
            if (p == 2)
                check(
                    Control<TextBlock>("RecentTitle").Visibility == Visibility.Collapsed
                        && !string.IsNullOrEmpty(Control<TextBox>("History").Text),
                    "one empty history message"
                );
            check(Control<ScrollViewer>("Scroll").ScrollableWidth == 0, "width");
        }
        click(ButtonNamed("LibraryTab"));
        var tiles = Control<System.Windows.Controls.Primitives.UniformGrid>("Tiles");
        check(tiles.Children.Count == Title.All.Length, "games");
        Control<TextBox>("Search").Text = "Exile";
        check(tiles.Children.Count == 1, "search");
        click((Button)((Grid)tiles.Children[0]).Children[1]);
        click(ButtonNamed("Stars"));
        check(tiles.Children.Count == 1, "star");
        click((Button)((Grid)tiles.Children[0]).Children[0]);
        check(page == 3 && selected.ID == "2694490", "selection opens game profile");
        click(ButtonNamed("PlayProfile"));
        check(page == 0 && selected.ID == "2694490", "selection retained at launch");
        dashboard.UpdateLayout();
        var scroller = Control<ScrollViewer>("Scroll");
        var primary = ButtonNamed("Launch");
        check(
            primary.IsVisible
                && primary.TranslatePoint(new Point(0, primary.ActualHeight), scroller).Y
                    <= scroller.ActualHeight + 1,
            "launch visible at minimum height"
        );
        foreach (int dpi in new[] { 96, 120, 144, 192 })
        {
            var frame = new System.Windows.Media.Imaging.RenderTargetBitmap(
                (int)Math.Ceiling(scroller.ActualWidth * dpi / 96),
                (int)Math.Ceiling(scroller.ActualHeight * dpi / 96),
                dpi,
                dpi,
                System.Windows.Media.PixelFormats.Pbgra32
            );
            frame.Render(scroller);
            check(
                frame.PixelHeight >= scroller.ActualHeight
                    && primary.Focusable
                    && primary.IsTabStop,
                "render and keyboard access at " + dpi
            );
        }
        Tab(3);
        var original = settings[selected.ID];
        click(ButtonNamed("QuietPreset"));
        check(
            Check("Eco")
                && Draft().Top <= 90
                && Check("Dynamic") == original.Dynamic
                && Check("Measure") == original.Measure,
            "preset leaves sampling and graphics untouched"
        );
        check(
            Control<TextBlock>("Timing").Text.Contains("Unsaved")
                && settings[selected.ID] == original,
            "preview before save"
        );
        click(ButtonNamed("FastPreset"));
        check(!Check("Eco") && !Check("Protect"), "high refresh draft");
        click(ButtonNamed("WorkPreset"));
        check(Check("Protect") && Draft().Top <= selected.Caps[1], "shared draft");
        FillPerformance();
        Tab(0);
        click(ButtonNamed("Shared"));
        check(overrideMode == 1, "manual");
        click(ButtonNamed("Auto"));
        check(overrideMode == -1, "auto");
        click(ButtonNamed("ScreenTab"));
        var originalText = File.ReadAllText(schedule);
        click(ButtonNamed("Slot3"));
        check(slot == 3 && manual == "", "period");
        Control<TextBox>("StartTime").Text = Row(1)[0];
        bool rejected = false;
        try
        {
            SaveLevels();
        }
        catch
        {
            rejected = true;
        }
        check(rejected && File.ReadAllText(schedule) == originalText, "invalid duplicate");
        click(ButtonNamed("Configure"));
        Control<Slider>("Ceiling").Value = 45;
        check(Control<Slider>("Floor").Value <= 45, "floor");
        tracked = selected;
        seen = true;
        sessionCap = 165;
        Tab(0);
        check(!ButtonNamed("Launch").IsEnabled, "duplicate launch");
        Tab(3);
        check(!ButtonNamed("SavePerf").IsEnabled, "session lock");
        tracked = null;
        seen = false;
        enabled = true;
        Tab(5);
        widget.Show();
        widget.UpdateLayout();
        click(ButtonNamed("Pass"));
        check(
            pass && (GetWindowLong(new WindowInteropHelper(widget).Handle, -20) & 32) != 0,
            "pass"
        );
        click(ButtonNamed("Pass"));
        check(
            !pass && GetWindowLong(new WindowInteropHelper(widget).Handle, -20) == savedStyle,
            "unlock"
        );
        click(ButtonNamed("WorkMode"));
        check(WidgetControl<TextBlock>("Predict").Text.StartsWith("Work"), "work mode");
        click(ButtonNamed("Gaming"));
        check(
            WidgetControl<TextBlock>("Work").Text.Contains(selected.Name)
                || WidgetControl<TextBlock>("Work").Text == "No game selected",
            "game mode"
        );
        widget.Height = 201;
        LayoutHud();
        check(WidgetControl<StackPanel>("Controls").Visibility == Visibility.Collapsed, "compact");
        widget.Height = 432;
        LayoutHud();
        check(WidgetControl<StackPanel>("Controls").Visibility == Visibility.Visible, "expand");
        click(ButtonNamed("Motion"));
        check(!motion, "animation switch");
        widget.Hide();
        dashboard.Close();
        check(!dashboard.IsVisible, "hide");
        StateChecks(check);
        CheckHardwareV1(check);
        CheckWidgetV1(check);
        CheckHome(check);
        CheckGameIntelligence(check);
        CheckRoadmap(check);
        CheckExtraMonitor(check);
        check(
            ResidentBudget.Eligible(204800, 0)
                && !ResidentBudget.Eligible(204800, 4)
                && !ResidentBudget.Eligible(ResidentBudget.TargetBytes, 0),
            "resident budget respects existing limits"
        );
        var memorySwitch = ButtonNamed("MemoryBudget");
        memorySwitch.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        check(
            !preferBudget
                && File.Exists(PrefFlag("windows-memory"))
                && MemoryHint().Contains("Restart"),
            "Windows memory policy preference saved for restart"
        );
        memorySwitch.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        check(
            preferBudget && !File.Exists(PrefFlag("windows-memory")),
            "memory budget preference restored"
        );
        CheckLanguage(check);
        CheckExports(check);
        check(
            DisplayInventory.SuggestedLimit(240) == 237
                && DisplayInventory.SuggestedLimit(60) == 60,
            "refresh"
        );
        check(BrightnessService.Blend([120, 140, 130, 80], 0, 15) == 100, "midnight");
        check(Catalog.ReadField("\"appid\" \"570\"", "appid") == "570", "manifest");
        check(
            new Policy(Title.All[0]) { Top = 180, Eco = true }.Cap(Title.All[0], 0, 0) == 90,
            "energy limit"
        );
        check(Pressure.Level(new Meter { Ram = 16, CPU = 95 }) == 3, "cpu pressure");
        check(Pressure.Level(new Meter { Ram = 16, CPU = 5 }) == 0, "missing adapter");
        check(
            Pressure.Level(
                new Meter
                {
                    Ram = 16,
                    Valid = true,
                    Capacity = 16,
                    Free = .3,
                }
            ) == 3,
            "low memory"
        );
        var testTitle = new Title(
            "Fixture",
            "2694490",
            "KvoStavaFixtureGame",
            180,
            120,
            60,
            4,
            "file"
        );
        check(
            ProcessIcons.ImagePath(Environment.ProcessId) == Environment.ProcessPath,
            "limited icon lookup"
        );
        check(ProcessIcons.ImagePath(0) == null, "unavailable icon path");
        var fixture = new Title("Sampling", "sampling-test", "Fixture", 180, 120, 60, 4);
        check(!new Policy(fixture).Measure, "sampling disabled by default");
        File.WriteAllText(Policy.FileName(fixture), "120|60|1|1|1|0|1");
        var legacy = Policy.Load(fixture);
        check(
            !legacy.Measure && legacy.Eco && legacy.Top == 120,
            "legacy sampling requires consent"
        );
        legacy.Measure = true;
        legacy.Save(fixture);
        check(Policy.Load(fixture).Measure, "sampling opt-in persists");
        var tmp = Path.Combine(LocalData.Root, "fixture.ini");
        var content =
            "framerate_limit=180\nframerate_limit_enabled=false\nbackground_framerate_limit=60\nbackground_framerate_limit_enabled=false\n";
        File.WriteAllText(tmp, content);
        Session.Apply(testTitle, 1, tmp, 120);
        check(File.ReadAllText(tmp).Contains("limit=120"), "apply");
        Session.Undo(tmp);
        check(File.ReadAllText(tmp) == content && !Session.Active, "restore");
        Session.Apply(testTitle, 1, tmp, 120);
        File.WriteAllText(tmp, File.ReadAllText(tmp).Replace("limit=120", "limit=100"));
        Session.Undo(tmp);
        check(File.ReadAllText(tmp).Contains("limit=100"), "preserve concurrent edit");
        for (int i = 0; i < 4; i++)
            check(
                Mascot.IconFor(i).Width > 0 && Mascot.ImageFor(i).PixelWidth == 256,
                "state image"
            );
        check(!DiagnosticsLog.Enabled, "sensor logging is opt-in");
        DiagnosticsLog.Enable(true);
        var sampleTime = DateTimeOffset.Now;
        DiagnosticsLog.Write(new Meter(), "Fixture", sampleTime, null, null);
        DiagnosticsLog.Write(new Meter { Valid = true, GPU = 87 }, null, sampleTime, null, null, 1);
        string previous = File.ReadAllText(Path.Combine(DiagnosticsLog.Folder, "previous.jsonl"));
        string latest = File.ReadAllText(Path.Combine(DiagnosticsLog.Folder, "current.jsonl"));
        check(
            previous.Contains("Fixture") && previous.Contains("\"GpuPercent\":null"),
            "missing GPU remains unknown"
        );
        check(
            latest.Contains("\"GpuPercent\":87") && !latest.Contains("Fixture"),
            "sensor rotation"
        );
        DiagnosticsLog.Enable(false);
        check(!DiagnosticsLog.Enabled, "stop sensor log");
        CheckCooling(check);
        RunPresentationChecks(check);
        CheckWorkspace(check);
        check(
            dashboard.Title.StartsWith("WHAT NOW", StringComparison.Ordinal)
                && widget.Title.StartsWith("WHAT NOW", StringComparison.Ordinal),
            "product title"
        );
        string[] oldThemes = ["Gamer", "Sweaty gamer", "Violet", "Silver fox", "Goth gamer"];
        int priorTheme = Mascot.Selected;
        for (int i = 0; i < 5; i++)
        {
            check(
                Mascot.ThemeIndex(oldThemes[i]) == i && Mascot.ThemeIndex(Mascot.Names[i]) == i,
                "theme preference compatibility"
            );
            Mascot.Selected = i;
            for (int j = 0; j < 4; j++)
                check(
                    Mascot.IconFor(j).Width == 32 && Mascot.ImageFor(j).PixelWidth == 256,
                    "avatar and tray resource"
                );
        }
        Mascot.Selected = priorTheme;
        CheckHardwareHealth(check);
        CheckReview(check);
        var csv = Path.Combine(LocalData.Root, "present.csv");
        using (var writer = new StreamWriter(csv))
        {
            writer.WriteLine("ProcessID,SwapChainAddress,TimeInSeconds,MsBetweenPresents");
            for (int i = 1; i <= 1000; i++)
                writer.WriteLine(FormattableString.Invariant($"42,main,{i * .01},10"));
        }
        check(PresentMon.Parse(csv, 42)?.Fps == 100, "frame parse");
        check(PresentMon.Parse(csv, 43) == null, "frame PID filter");
        CheckRedesign(check);
        File.WriteAllText(
            Path.Combine(LocalData.Root, "Test-result.txt"),
            count + " checks passed"
        );
    }
}
