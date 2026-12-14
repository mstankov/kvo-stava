using System;
using System.IO;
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
        check(ranked[0].ObservedLoad(load.Resources).Contains("RAM "), "resource evidence");
        check(
            ranked[1].Benefit(load.Resources).Contains("18 CPU percentage"),
            "estimated recovery tied to actual process use"
        );
        check(AppClose.Suggestion("node").Contains("builds"), "development task guidance");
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
                    "WhatNow",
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
        var path = Path.Combine(LocalData.Root, "AppProtection-check.json");
        var protection = new ReviewProtection(path);
        protection.Reload();
        check(
            protection.Readable && protection.Contains("UNITY") && protection.Contains("Blender"),
            "default creator protection"
        );
        check(protection.Save("Chrome.exe\n unity \nchrome") == null, "save app protection");
        check(protection.Save(@"C:\Chrome.exe") != null, "reject a path in app protection");
        var reopened = new ReviewProtection(path);
        reopened.Reload();
        check(
            reopened.Readable && reopened.Contains("cHrOmE") && reopened.Names.Count() == 2,
            "app protection persists"
        );
        File.WriteAllText(path, "{}");
        reopened.Reload();
        check(!reopened.Readable, "invalid preferences block close requests");
        File.Delete(path);
        var before = load.Measure(now.AddSeconds(-7), now);
        var recovery = new RecoveryAttempt(expected, "Chrome", now, before);
        check(
            recovery.Observe(now.AddSeconds(3), false, load) == null,
            "do not compare while window remains"
        );
        var unconfirmed = new RecoveryAttempt(expected, "Chrome", now, before);
        check(
            unconfirmed.Observe(now.AddSeconds(24), false, load).Complete,
            "close unconfirmed timeout"
        );
        check(
            !recovery.Observe(now.AddSeconds(3), true, load).Complete,
            "window closed before process exit"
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
        load.Record(now.AddSeconds(9), sample);
        var comparison = recovery.Observe(now.AddSeconds(9), true, load);
        check(
            comparison.Complete && comparison.Detail.Contains("CPU 94% → 18%"),
            "measure before and after the closed window"
        );
        ReviewOutcomeHistory.Record(now.AddSeconds(9), comparison);
        check(ReviewOutcomeHistory.Latest().Contains("CPU 94% → 18%"), "saved recovery outcome");
        var intermittent = new LoadReview();
        var delayed = new RecoveryAttempt(expected, "Chrome", now, before);
        delayed.Observe(now.AddSeconds(3), true, intermittent);
        intermittent.Record(now.AddSeconds(6), new Meter());
        intermittent.Record(now.AddSeconds(9), sample);
        check(
            !delayed.Observe(now.AddSeconds(9), true, intermittent).Complete,
            "wait through missing counters"
        );
        intermittent.Record(now.AddSeconds(12), sample);
        var recovered = delayed.Observe(now.AddSeconds(14), true, intermittent);
        check(
            recovered.Complete && recovered.Detail.Contains("CPU 94% → 18%"),
            "compare once the recent counters recover"
        );
        check(
            before
                .Compare(before with { Adapter = new VideoAdapterId(1, 2), Ram = null })
                .Single()
                .StartsWith("CPU ", StringComparison.Ordinal),
            "exclude changed adapters and missing counters"
        );
        load.Record(now.AddSeconds(12), new Meter());
        check(
            load.Count == 0 && load.Resources.All(r => r.Fraction == null),
            "unknown sensors clear pressure"
        );
    }
}
