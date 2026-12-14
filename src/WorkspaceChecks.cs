using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace KvoStava;

internal static partial class Desktop
{
    static double RelativeLuminance(string brush)
    {
        static double Linear(double channel)
        {
            var n = channel / 255;
            return n <= .04045 ? n / 12.92 : Math.Pow((n + .055) / 1.055, 2.4);
        }
        var c = Theme.Brush(brush).Color;
        return Linear(c.R) * .2126 + Linear(c.G) * .7152 + Linear(c.B) * .0722;
    }

    // Last step of the isolated /test process. No changes to the live profile.
    static void CheckRedesign(Action<bool, string> check)
    {
        if (!testing)
            throw new InvalidOperationException();
        var run = new SessionFrames(
            "test",
            "Example",
            DateTime.UtcNow,
            "same",
            "provider",
            GameIntent.Work,
            120,
            4,
            10,
            118,
            97,
            9.5
        );
        var second = run with { Time = run.Time.AddDays(-2), Fps = 100 };
        check(Mismatch(run, second) == null, "matching game samples");
        foreach (
            var invalid in new[]
            {
                run,
                second with
                {
                    Title = "other",
                },
                second with
                {
                    Source = "",
                },
                second with
                {
                    Context = "changed",
                },
                second with
                {
                    Windows = 1,
                },
                second with
                {
                    Time = run.Time.AddDays(-31),
                },
            }
        )
            check(Mismatch(run, invalid) != null, "comparison eligibility");
        check(
            ChangedMode(new(1920, 1080, 59, false), new(1920, 1080, 60, false)) == "",
            "fractional refresh tolerance"
        );
        check(
            ChangedMode(new(1920, 1080, 60, false), new(3840, 2160, 144, true)).Split('·').Length
                == 3,
            "display reference differences"
        );
        check(
            ValidSchedule(["00:00 A", "08:00 B", "12:00 C", "23:59 D"])
                && !ValidSchedule(["00:00 A", "00:00 B", "12:00 C", "23:59 D"]),
            "schedule boundaries and duplicate starts"
        );

        var original = (motion, alerts, layout);
        try
        {
            ChangeInterface(!motion, !alerts, (layout + 1) % 3, () =>
                throw new System.IO.IOException("test profile read only")
            );
            check(false, "expected preference failure");
        }
        catch (System.IO.IOException)
        {
            check(
                original == (motion, alerts, layout),
                "failed preference write restores visible state"
            );
        }
        dashboard.ShowActivated = false;
        dashboard.Show();
        dashboard.Width = 1120;
        dashboard.Height = 800;
        Array.Clear(pagePositions);
        bulgarian = false;
        LocalizeChrome();
        Mascot.Selected = 0;
        Theme.Apply(0, false);
        ApplyMood(1);
        DismissWelcome();
        tracked = running = null;
        recoveryError = null;
        busy = false;
        selected = Title.All[0];
        selected.Installed = true;
        selected.Preview = false;
        data = SampleWorkspace(3.9);
        samples.Clear();
        samples.Enqueue(data);
        review.Record(DateTime.UtcNow, data);
        Text("LoadReason", "Sample data");
        noticeTill = DateTime.UtcNow.AddMinutes(1);
        Text("Note", "Sample readings · Local preview");
        Tab(0);
        var scroll = Control<ScrollViewer>("Scroll");
        scroll.ScrollToTop();
        dashboard.UpdateLayout();
        Capture("OverviewSample");
        var readings = (UniformGrid)((Border)Control<ContentControl>("HomeReadings").Content).Child;
        check(
            readings.Children.Count == 4
                && readings
                    .Children.Cast<Button>()
                    .All(b => AutomationProperties.GetName(b).Length > 2),
            "accessible overview readings"
        );
        foreach (bool bg in new[] { false, true })
        {
            bulgarian = bg;
            LocalizeChrome();
            Text("Note", Translate("Sample readings · Local preview"));
            check(
                Translate("Show / unlock widget")
                    .StartsWith(bg ? "Покажи" : "Show", StringComparison.Ordinal),
                "tray recovery language"
            );
            Tab(0);
            dashboard.Width = 910;
            dashboard.Height = 620;
            scroll.ScrollToTop();
            dashboard.UpdateLayout();
            foreach (string id in new[] { "HomeReadings", "Launch", "SignalAction" })
            {
                var control = Control<FrameworkElement>(id);
                var edge = control.TranslatePoint(
                    new Point(control.ActualWidth, control.ActualHeight),
                    scroll
                );
                check(
                    control.IsVisible
                        && edge.X <= scroll.ActualWidth + 1
                        && edge.Y <= scroll.ActualHeight + 1,
                    "compact visible " + id + " " + bg
                );
            }
            Capture(bg ? "OverviewMinimumBG" : "OverviewMinimum");
            dashboard.Width = 1120;
            dashboard.Height = 800;
            dashboard.UpdateLayout();
            foreach (
                var id in new[]
                {
                    "WidgetTab",
                    "ReviewTab",
                    "HealthTab",
                    "ScreenTab",
                    "MonitorTab",
                    "SettingsTab",
                }
            )
            {
                var nav = ButtonNamed(id);
                check(
                    AutomationProperties.GetName(nav).Length > 2 && nav.IsVisible,
                    "visible named route " + id
                );
            }
            for (int i = 0; i < 5; i++)
            {
                Theme.Apply(i, false);
                if (!bg && !SystemParameters.HighContrast)
                {
                    foreach (
                        var background in new[]
                        {
                            "Surface",
                            "SelectedFill",
                            "ControlFill",
                            "Rail",
                            "CanvasBrush",
                        }
                    )
                    {
                        var fg = new[]
                        {
                            "Gpu",
                            "Cpu",
                            "Vram",
                            "Ram",
                            "TextBrush",
                            "Accent",
                            "Secondary",
                            "Muted",
                            "Advisory",
                            "Critical",
                        };
                        check(
                            fg.All(key =>
                                (RelativeLuminance(key) + .05)
                                    / (RelativeLuminance(background) + .05)
                                >= 4.5
                            ),
                            "text contrast " + i + " " + background
                        );
                    }
                    check(
                        (RelativeLuminance("Accent") + .05) / (RelativeLuminance("Ink") + .05)
                            >= 4.5,
                        "action contrast " + i
                    );
                }
                check(
                    SystemParameters.HighContrast || Theme.Brush("Gpu").Color.R == 0x60,
                    "stable resource palette"
                );
            }
            Theme.Apply(0, false);
            Tab(2);
            ShowSessions();
            check(
                showSessions && !showIssues && !Control<TextBox>("History").IsVisible,
                "sessions hides logs"
            );
            ShowLog(true);
            check(
                !showSessions && showIssues && Control<TextBox>("History").IsVisible,
                "issues separate from sessions"
            );
            ShowLog(false);
        }
        bulgarian = false;
        LocalizeChrome();
        Tab(0);
        for (int i = 0; i < 4; i++)
        {
            ((Button)readings.Children[i]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check(page == 7 && performanceRanks.Index == i, "resource deep link " + i);
            Tab(0);
        }
        Tab(7);
        mainHistory.Select(0);
        scroll.ScrollToTop();
        dashboard.UpdateLayout();
        Control<Grid>("Plot").Focus();
        scroll.ScrollToTop();
        Capture("PerformanceSample");
        check(
            mainHistory.Move(Key.End) && mainHistory.Move(Key.Enter) && mainHistory.Pinned,
            "pin dashboard sample"
        );
        var chartHost = Control<Grid>("Plot");
        var pinnedValue = AutomationProperties.GetItemStatus(chartHost);
        for (int i = 1; i <= 2; i++)
        {
            var latest = historySamples.Last();
            historySamples.Enqueue(
                latest with
                {
                    Tick = latest.Tick + 3000,
                    Time = latest.Time.AddSeconds(3),
                    Gpu = MeterReading.Create(0, 90 + i),
                }
            );
            mainHistory.Draw();
            check(
                pinnedValue.Length > 0
                    && AutomationProperties.GetItemStatus(chartHost) == pinnedValue,
                "historical reading stays fixed " + i
            );
        }
        mainHistory.Move(Key.Escape);
        check(!mainHistory.Pinned, "resume live chart");
        var range = Control<WrapPanel>("ChartToolbar").Children.OfType<ComboBox>().Single();
        foreach (int index in new[] { 1, 2, 0 })
        {
            mainHistory.Move(Key.Enter);
            range.SelectedIndex = index;
            check(
                !mainHistory.Pinned && range.SelectedIndex == index,
                "range resumes live " + index
            );
        }
        dashboard.MinWidth = 840;
        dashboard.MinHeight = 540;
        dashboard.Width = 840;
        dashboard.Height = 540;
        foreach (int route in new[] { 0, 7, 5, 6, 2 })
        {
            Tab(route);
            dashboard.UpdateLayout();
            check(
                page == route && scroll.ActualHeight > 300 && Control<TextBlock>("Note").IsVisible,
                "short desktop has scrollable content " + route
            );
        }
        dashboard.Hide();
    }
}
