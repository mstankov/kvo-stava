using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace KvoStava;

internal static partial class Desktop
{
    static void CheckRoadmap(Action<bool, string> check)
    {
        var mode = new DisplayMode(3840, 2160, 240, true);
        check(ChangedMode(mode, mode with { Hz = 239 }) == "", "fractional refresh tolerance");
        check(
            ChangedMode(mode, mode with { Hz = 60, Hdr = false }).Contains("HDR disabled"),
            "display changes"
        );
        var empty = new LoadReview();
        var now = DateTime.UtcNow;
        foreach (var i in new[] { 0, 5, 10, 15 })
        {
            empty.Resources[0].Usage(now.AddSeconds(i), 97, 90);
            empty.Resources[1].Usage(now.AddSeconds(i), 99, 95);
            empty.Resources[2].Update(now.AddSeconds(i), .3, 16);
            empty.Resources[3].Update(now.AddSeconds(i), .1, 8);
        }
        check(
            DetectIssues(PlayState.Ready, null, empty, null).Count() == 4,
            "all simultaneous constraints"
        );
        check(
            DetectIssues(PlayState.Playing, null, empty, null).All(i => i.Key != "GPU"),
            "normal GPU use in game"
        );
        var cpu = DetectIssues(PlayState.Ready, null, empty, null).First(i => i.Key == "CPU");
        dismissedUntil[cpu.Key] = now.AddMinutes(1);
        check(Muted(cpu) && !Muted(cpu with { Severity = 3 }), "warning cannot be silenced");
        dismissedUntil.Clear();
        check(
            CompareRelease("{\"tag_name\":\"v1.1.0\"}", new Version(1, 0, 0)).Contains("available"),
            "version comparison"
        );
        check(
            !CompareRelease("{\"tag_name\":\"v0.3.0-preview\"}", new Version(1, 0, 0))
                .Contains("available"),
            "no downgrade prompt"
        );
        check(
            CompareRelease(
                    """[{"draft":true,"tag_name":"v3.0.0"},{"tag_name":"v1.0.0-preview"}]""",
                    new Version(1, 0, 0)
                )
                .Contains("preview"),
            "compare public previews, skip drafts"
        );
        check(
            ReleasesPage == "https://github.com/mstankov/what-now/releases"
                && ReleasesApi
                    == "https://api.github.com/repos/mstankov/what-now/releases?per_page=10",
            "release browser and update checker target WHAT NOW"
        );
        var oldLanguage = bulgarian;
        bulgarian = true;
        LocalizeChrome();
        Tab(7);
        check(
            Control<TextBlock>("Heading").Text == "Натоварване"
                && System.Windows.Automation.AutomationProperties.GetName(ButtonNamed(tabs[7]))
                    == "Натоварване",
            "translated navigation and accessible name"
        );
        bulgarian = oldLanguage;
        LocalizeChrome();
        StartSetup();
        for (int i = 0; i < 4; i++)
        {
            check(
                setupStep == i && Control<StackPanel>("SetupBody").Children.Count > 0,
                "guided setup step"
            );
            NextStep();
        }
        check(Control<StackPanel>("SetupPage").Visibility == Visibility.Collapsed, "exit setup");
        Tab(7);
        check(
            Control<System.Windows.Controls.Primitives.UniformGrid>("MonitorValues").Children.Count
                == 4,
            "monitor resource overview"
        );
        Tab(2);
        ShowLog(true);
        check(showIssues, "issue log");
        ShowLog(false);
        Tab(0);
    }
}
