using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;

namespace KvoStava;

internal static partial class Desktop
{
    static void CheckWidgetV1(Action<bool, string> check)
    {
        if (!testing)
            throw new InvalidOperationException("Run the isolated checks with /test.");

        var old = (
            data,
            cpus,
            gpus,
            layout,
            tracked,
            running,
            selected,
            seen,
            sessionCap,
            frameLine,
            advice,
            missingSince,
            enabled,
            widget.Width,
            widget.Height,
            compactHeight,
            fullHeight,
            widget.Left,
            widget.Top,
            saveAt,
            noticeTill
        );
        string note = Control<TextBlock>("Note").Text;
        var mascot = WidgetControl<Image>("TinyMascot").Source;
        var title = Title.All[0];
        bool installed = title.Installed;
        var oldModules = widgetModules;
        try
        {
            title.Installed = true;
            selected = title;
            tracked = running = null;
            layout = 1;
            enabled = false;
            noticeTill = DateTime.MinValue;
            Theme.Apply(0, false);
            WidgetControl<Image>("TinyMascot").Source = Mascot.ImageFor(1, 0);
            var apps = ProcessSnapshot.Create(
                new()
                {
                    [41001] = "Visual Studio Code",
                    [41002] = "Blender",
                    [41003] = "Firefox",
                },
                new()
                {
                    [41001] = 18,
                    [41002] = 41,
                    [41003] = 4,
                },
                new()
                {
                    [41001] = 4,
                    [41002] = 25,
                    [41003] = 2,
                },
                new()
                {
                    [41001] = 308,
                    [41002] = 2048,
                    [41003] = 178,
                },
                new()
                {
                    [41001] = 1100,
                    [41002] = 5520,
                    [41003] = 850,
                },
                []
            );
            data = new Meter
            {
                Valid = true,
                CpuAvailable = true,
                GPU = 36,
                CPU = 45,
                Capacity = 12,
                Free = 6.4,
                TotalRam = 32,
                Ram = 12.5,
                Temp = 55,
                Detail = new Workload
                {
                    BackgroundCPU = 41,
                    BackgroundGPU = 25,
                    Processes = apps,
                    Top =
                    [
                        Ranking.Build(apps.Groups, g => g.Gpu, "Idle"),
                        Ranking.Build(apps.Groups, g => g.Cpu, "Idle"),
                        Ranking.Build(apps.Groups, g => g.Vram, "Idle"),
                    ],
                },
                SystemContext = new(Battery: new(68, false, false)),
            };
            cpus = new();
            gpus = new();
            for (int i = 0; i < 31; i++)
            {
                cpus.Enqueue(27 + (int)(15 * Math.Sin(i / 2.8)) + i % 8);
                gpus.Enqueue(45 + (int)(19 * Math.Cos(i / 3.2)) + i % 5);
            }

            widget.Width = widget.MinWidth;
            SetWidgetView(WidgetPresentation.Thin);
            WidgetPreview("Widget-Thin.png");
            string[] readings = ["WG", "WC", "WM", "WR"];
            check(
                WidgetView == WidgetPresentation.Thin
                    && WidgetControl<Border>("MonitorPanel").Visibility == Visibility.Collapsed
                    && readings.All(id => WidgetControl<TextBlock>(id).ActualHeight > 0),
                "thin widget lays out all four readings"
            );
            check(
                WidgetControl<TextBlock>("WR").Text == $"{data.Ram:0.0} GiB"
                    && AutomationProperties.GetName(WidgetControl<TextBlock>("WR")).Contains("RAM"),
                "widget memory readings have units and accessible names"
            );

            widget.Show();
            var menuButton = WidgetButton("WidgetMenu");
            menuButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var menu = menuButton.ContextMenu;
            var items = menu.Items.OfType<MenuItem>().ToArray();
            check(
                menu.IsOpen && items.Any(item => Equals(item.Tag, "content")) && items[0].IsChecked,
                "widget menu opens and identifies the current view"
            );
            menu.IsOpen = false;
            items
                .Single(item => Equals(item.Tag, "click-through"))
                .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            check(
                pass && (GetWindowLong(new WindowInteropHelper(widget).Handle, -20) & 32) != 0,
                "widget menu enables click-through"
            );
            Unlock();
            check(
                !pass && GetWindowLong(new WindowInteropHelper(widget).Handle, -20) == savedStyle,
                "widget click-through can be recovered"
            );
            noticeTill = DateTime.MinValue;
            items[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            check(WidgetView == WidgetPresentation.Compact, "widget menu changes presentation");
            widget.Hide();

            widget.Height = CompactWidgetMinimum;
            WidgetPreview("Widget-Compact-v1.png");
            check(
                WidgetControl<ContentControl>("WidgetRanks").ActualHeight >= 21
                    && WidgetControl<StackPanel>("Controls").Visibility == Visibility.Collapsed,
                "minimum compact widget fits a process row"
            );
            data.Valid = false;
            data.CpuAvailable = false;
            PaintWidgetFixture();
            check(
                WidgetControl<TextBlock>("WG").Text == "—"
                    && WidgetControl<TextBlock>("WC").Text == "—"
                    && WidgetControl<TextBlock>("WM").Text != "—",
                "widget handles unavailable utilization independently of memory"
            );
            data.Valid = data.CpuAvailable = true;

            widget.Width = 368;
            widget.Height = 432;
            layout = 2;
            WidgetPreview("Widget-Work.png");
            check(
                WidgetControl<TextBlock>("PlayingTitle").Text == "System activity"
                    && WidgetControl<Border>("Chart").Visibility == Visibility.Visible
                    && WidgetButton("Go").Visibility == Visibility.Collapsed,
                "expanded work widget shows activity and trend"
            );

            tracked = title;
            seen = true;
            missingSince = DateTime.MinValue;
            sessionCap = 120;
            data.GPU = 83;
            advice = "";
            frameLine = "118.6 FPS  ·  1% low 101.9  ·  P99 9.8 ms";
            WidgetPreview("Widget-Play.png");
            check(
                WidgetControl<TextBlock>("Predict").Text == "120 FPS cap"
                    && WidgetControl<TextBlock>("WNote").Text == frameLine
                    && WidgetControl<TextBlock>("PlayingTitle").Text == title.Name,
                "expanded gaming widget shows the launch cap and measured result"
            );
            check(File.Exists(Path.Combine(LocalData.Root, "Widget-Play.png")), "widget capture");
            CheckWidgetContent(check);
            CheckWidgetDensityAndLanguage(check);
            CheckWidgetWarnings(check);
        }
        finally
        {
            Unlock();
            widget.Hide();
            (
                data,
                cpus,
                gpus,
                layout,
                tracked,
                running,
                selected,
                seen,
                sessionCap,
                frameLine,
                advice,
                missingSince,
                enabled,
                widget.Width,
                widget.Height,
                compactHeight,
                fullHeight,
                widget.Left,
                widget.Top,
                saveAt,
                noticeTill
            ) = old;
            Control<TextBlock>("Note").Text = note;
            Theme.Apply(Mascot.Selected, false);
            WidgetControl<Image>("TinyMascot").Source = mascot;
            title.Installed = installed;
            widgetModules = oldModules;
            ArrangeWidgetModules();
        }
    }

    static void PaintWidgetFixture()
    {
        widget.Show();
        PaintWidget();
        widget.Hide();
    }

    static void CheckWidgetContent(Action<bool, string> check)
    {
        var sample = new CoolingReading(
            DateTimeOffset.Now,
            null,
            null,
            [new FanChannel(0, null, ""), new FanChannel(1, 0, ""), new FanChannel(2, 1500, "")],
            null,
            null
        );
        var reading = new CoolingView(sample, [], [], null, 0);
        check(
            SlowestFan(reading) == 0
                && SlowestFan(null) == null
                && SlowestFan(reading with { Current = sample with { Fans = [] } }) == null,
            "missing fan readings differ from a stopped fan"
        );
        WidgetModuleOption[] customized = ReadWidgetModules([
            "Battery=1",
            "Gpu=0",
            "Disk=1",
            "Gpu=1",
            "Missing=1",
            "Context=1",
            "Monitor=1",
        ]);
        check(
            customized.Length == DefaultWidgetModules().Length
                && customized[0].Id == WidgetModule.Battery
                && !customized.Single(m => m.Id == WidgetModule.Gpu).Visible
                && customized[^2].Id == WidgetModule.Context,
            "widget content restores saved order and hidden modules with defaults for missing fields"
        );
        check(
            WriteWidgetModules(ReadWidgetModules(WriteWidgetModules(customized)))
                .SequenceEqual(WriteWidgetModules(customized)),
            "widget content settings round-trip"
        );
        widget.Width = widget.MinWidth;
        SetWidgetView(WidgetPresentation.Thin);
        SaveWidgetModules(customized);
        WidgetPreview("Widget-Custom.png");
        var readings = WidgetControl<Grid>("Readings");
        check(
            WidgetView == WidgetPresentation.Thin
                && widget.Height > ThinWidgetHeight
                && Grid.GetRow(readings.Children[3]) == 1
                && Grid.GetColumnSpan(readings.Children[4]) == 3
                && readings.Children[0] == WidgetControl<Border>("Metric4")
                && !readings.Children.Contains(WidgetControl<Border>("Metric0"))
                && WidgetControl<TextBlock>("WB").Text == "68%"
                && WidgetControl<TextBlock>("WD").Text == "—",
            "minimum width widget reflows selected modules and preserves unavailable values"
        );
        SetWidgetView(WidgetPresentation.Expanded);
        check(
            Grid.GetRow(WidgetControl<Border>("ContextCard"))
                < Grid.GetRow(WidgetControl<Border>("MonitorPanel")),
            "widget panels follow user-defined order"
        );
    }

    static void CheckWidgetWarnings(Action<bool, string> check)
    {
        var previousCooling = DiagnosticsLog.Latest;
        string previousError = recoveryError;
        var time = DateTime.UtcNow;
        var status = WidgetButton("WidgetIssue");
        string WarningText() => WidgetControl<TextBlock>("IssueShort").Text;
        try
        {
            var cooling = new CoolingReading(DateTimeOffset.Now, 77, 160, [], null, null);
            DiagnosticsLog.Latest = new CoolingView(
                cooling,
                [cooling],
                [],
                "Fixture thermal slowdown",
                1,
                true
            );
            for (int i = 0; i <= 3; i++)
            {
                ramPressure.Update(time.AddSeconds(i * 5), .1, 16);
                vramPressure.Update(time.AddSeconds(i * 5), .1, 8);
            }
            foreach (var size in Enum.GetValues<WidgetPresentation>())
            {
                SetWidgetView(size);
                WidgetPreview($"Widget-{size}-Warning.png");
                check(
                    status.Visibility == Visibility.Visible
                        && WarningText() == ActiveIssue().Short
                        && WidgetControl<TextBlock>("IssueCount").Text.TrimStart().StartsWith("+")
                        && WidgetButton("WidgetMenu").Visibility == Visibility.Visible
                        && AutomationProperties.GetHelpText(status).Contains("slowdown"),
                    $"widget {size} displays cooling before battery and counts other warnings"
                );
            }
            DiagnosticsLog.Latest = null;
            ramPressure.Update(time.AddSeconds(16), 0, 0);
            vramPressure.Update(time.AddSeconds(16), 0, 0);
            data.GPU = 100;
            for (int i = 0; i <= 3; i++)
                review.Resources[1].Usage(time.AddSeconds(i * 5), 100, 95);
            PaintWidgetFixture();
            check(
                ActiveIssue().Key != "GPU",
                "healthy GPU saturation while playing has no GPU warning"
            );
            tracked = null;
            review.Resources[1].Usage(time.AddSeconds(16), null, 95);
            recoveryError = "Fixture pending restoration.";
            SetWidgetView(WidgetPresentation.Thin);
            PaintWidgetFixture();
            check(
                status.Visibility == Visibility.Visible
                    && WarningText() == ActiveIssue().Short
                    && ActiveIssue().Key == "restore",
                "thin widget keeps restoration actionable"
            );
        }
        finally
        {
            DiagnosticsLog.Latest = previousCooling;
            recoveryError = previousError;
            ramPressure.Update(time.AddSeconds(16), 0, 0);
            vramPressure.Update(time.AddSeconds(16), 0, 0);
            review.Resources[1].Usage(time.AddSeconds(16), null, 95);
        }
    }

    static void CheckWidgetDensityAndLanguage(Action<bool, string> check)
    {
        var oldModules = widgetModules;
        bool oldLanguage = bulgarian;
        double oldRam = data.Ram,
            oldTotal = data.TotalRam;
        try
        {
            bulgarian = true;
            LocalizeWidgetChrome();
            widget.Width = widget.MinWidth;
            data.Ram = 4096;
            data.TotalRam = 8192;
            SaveWidgetModules(
                Enum.GetValues<WidgetModule>()
                    .Select(id => new WidgetModuleOption(id, true))
                    .ToArray()
            );
            foreach (var size in Enum.GetValues<WidgetPresentation>())
            {
                SetWidgetView(size);
                WidgetPreview($"Widget-Dense-{size}-BG.png");
                var readings = WidgetControl<Grid>("Readings");
                var cards = readings.Children.OfType<Border>().ToArray();
                var root = (Visual)widget.Content;
                var ram = WidgetControl<TextBlock>("WR");
                var ramContainer = WidgetControl<Border>("Metric3");
                var ramBounds = ram.TransformToAncestor(ramContainer)
                    .TransformBounds(new Rect(ram.RenderSize));
                check(
                    WidgetView == size
                        && cards.Length == 10
                        && readings.RowDefinitions.Count == 3
                        && cards.All(card =>
                            card.ActualWidth > 0
                            && card.ActualHeight > 0
                            && card.TransformToAncestor(root)
                                .TransformBounds(new Rect(card.RenderSize))
                                .Bottom <= widget.Height
                        )
                        && ramBounds.Right <= ramContainer.ActualWidth,
                    $"all ten localized metrics fit in the minimum-width {size} view"
                );
            }
            check(
                AutomationProperties.GetName(WidgetButton("WidgetMenu")) == "Меню на уиджета"
                    && AutomationProperties.GetAcceleratorKey(WidgetButton("WidgetMenu"))
                        == "Shift+F10"
                    && AutomationProperties
                        .GetName(WidgetControl<TextBlock>("WR"))
                        .Contains("налична RAM")
                    && WidgetControl<TextBlock>("Predict").Text == "Лимит 120 FPS",
                "Bulgarian readings, session evidence, and keyboard menu have accessible labels"
            );
        }
        finally
        {
            data.Ram = oldRam;
            data.TotalRam = oldTotal;
            bulgarian = oldLanguage;
            LocalizeWidgetChrome();
            SaveWidgetModules(oldModules);
        }
    }
}
