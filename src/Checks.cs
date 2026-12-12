using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace KvoStava;

internal static partial class Desktop
{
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
        dashboard.Width = 910;
        dashboard.Height = 620;
        dashboard.Show();
        foreach (int p in new[] { 0, 1, 2, 3, 4, 5 })
        {
            click(ButtonNamed(tabs[p]));
            dashboard.UpdateLayout();
            check(page == p, "navigation");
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
        check(page == 0 && selected.ID == "2694490", "selection");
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
        click(ButtonNamed("PerfTab"));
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
        check(WidgetControl<TextBlock>("Work").Text == "Ready to play", "game mode");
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
        var csv = Path.Combine(LocalData.Root, "present.csv");
        using (var writer = new StreamWriter(csv))
        {
            writer.WriteLine("ProcessID,SwapChainAddress,TimeInSeconds,MsBetweenPresents");
            for (int i = 1; i <= 1000; i++)
                writer.WriteLine(FormattableString.Invariant($"42,main,{i * .01},10"));
        }
        check(PresentMon.Parse(csv, 42)?.Fps == 100, "frame parse");
        check(PresentMon.Parse(csv, 43) == null, "frame PID filter");
        File.WriteAllText(
            Path.Combine(LocalData.Root, "Test-result.txt"),
            count + " checks passed"
        );
    }
}
