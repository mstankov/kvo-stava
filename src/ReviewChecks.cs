using System;
using System.Linq;

namespace KvoStava;

internal static partial class Desktop
{
    static void CheckReview(Action<bool, string> check)
    {
        var now = DateTime.UtcNow;
        var load = new LoadReview();
        var sample = new Meter
        {
            CPU = 94,
            CpuAvailable = true,
            Valid = true,
            GPU = 99,
            Ram = .5,
            TotalRam = 32,
            Free = .3,
            Capacity = 12,
        };
        for (int i = -30; i <= 0; i += 3)
        {
            var when = now.AddSeconds(i);
            sample.Detail.Processes = new ProcessSnapshot(
                [
                    new("Game", 1, 35, 89, 7600, 2400),
                    new("chrome", 2, 12, 8, 650, 3000),
                    new("chrome", 3, 6, 2, 130, 600),
                    new("Unity", 4, 30, 24, 2900, 7800),
                    new("node", 5, 15, 0, 0, 1200),
                    new("dwm", 6, 40, 44, 300, 300),
                    new("Discord", 7, null, null, null, 420),
                ],
                ["Game"],
                when
            );
            load.Record(when, sample);
            if (i == -18)
                check(load.Count == 0, "ignore 12 second burst");
        }
        check(load.Count == 4, "combined stress");
        var ranked = load.Rank(now);
        check(
            ranked.Length == 4 && ranked[0].App.Name == "Unity",
            "rank unique background apps only"
        );
        check(
            ranked[1].Usage[0] == 18 && ranked[1].Duration.TotalSeconds == 30,
            "multiple workers and duration"
        );
        check(ranked[3].Usage[0] == null, "unknown app CPU");
        check(load.Rank(now.AddSeconds(15)).Length == 0, "ignore old measurements");
        check(
            AppClose.Allowed("Chrome")
                && !new[]
                {
                    "System",
                    "node",
                    "Unity",
                    "explorer",
                    "KvoStava",
                    "Blender",
                    "Game",
                }.Any(AppClose.Allowed),
            "no worker or editor close"
        );
        check(AppClose.Identify(ranked[0].App, now) == null, "no editor handle opened");
        var expected = new AppClose(42, "chrome", now, (IntPtr)12);
        int requests = 0;
        bool Send()
        {
            requests++;
            return true;
        }
        check(
            expected.ConfirmAndRequest(false, () => expected, Send) != null && requests == 0,
            "cancel without sending"
        );
        check(
            expected.ConfirmAndRequest(
                true,
                () => expected with { Start = now.AddSeconds(1) },
                Send
            ) != null
                && requests == 0,
            "PID reused"
        );
        check(
            expected.ConfirmAndRequest(true, () => expected with { Window = (IntPtr)13 }, Send)
                != null
                && requests == 0,
            "changed window"
        );
        check(
            expected.ConfirmAndRequest(true, () => null, Send) != null && requests == 0,
            "app exited"
        );
        check(
            expected.ConfirmAndRequest(true, () => expected, () => false) != null,
            "window refuses close"
        );
        check(
            expected.ConfirmAndRequest(true, () => expected, Send) == null && requests == 1,
            "one confirmed close request"
        );
        var panel = new ReviewPanel(dashboard, load, _ => { }, () => { }, true);
        panel.Capture();
        sample.CPU = 86;
        sample.GPU = 90;
        load.Record(now.AddSeconds(3), sample);
        check(load.Count == 4, "recovery margin");
        sample.CPU = 18;
        sample.GPU = 45;
        load.Record(now.AddSeconds(6), sample);
        check(load.Count == 2 && load.Summary == "RAM · VRAM", "memory-only pressure");
        panel.Update();
        panel.Close();
        load.Record(now.AddSeconds(8), new Meter());
        check(
            load.Count == 0 && load.Resources.All(r => r.Fraction == null),
            "unknown sensors clear pressure"
        );
    }
}
