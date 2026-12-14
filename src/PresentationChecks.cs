using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace KvoStava;

internal static partial class Desktop
{
    static void AddTestSample(int index, int? cpu, int? gpu)
    {
        historySamples.Enqueue(
            new(
                index * 3000L,
                DateTime.Today.AddSeconds(index * 3),
                null,
                null,
                MeterReading.Create(0, gpu),
                MeterReading.Create(1, cpu),
                ReadMeter(2),
                ReadMeter(3)
            )
        );
    }

    static void RunPresentationChecks(Action<bool, string> check)
    {
        var meter = new Meter
        {
            Capacity = 8,
            Free = 1,
            TotalRam = 32,
            Ram = 8,
            GPU = 0,
            Valid = true,
            CpuAvailable = true,
            CPU = 52,
        };
        var snapshot = new LoadReview();
        snapshot.Record(DateTime.UtcNow, meter);
        for (int i = 0; i < 4; i++)
            check(
                MeterReading.From(meter, i) == MeterReading.From(snapshot.LatestReading, i),
                "review and dashboard reading " + i
            );
        var reading = MeterReading.From(meter, 2);
        check(reading.Fraction == .875 && reading.Used == 7, "memory visual always means used");
        check(
            MeterReading.Create(3, 8, 8).Fraction == 0
                && MeterReading.Create(2, 0, 8).Fraction == 1,
            "full and empty capacities"
        );
        check(
            MeterReading.From(meter, 0).Fraction == 0 && MeterReading.Create(0, null).Fraction < 0,
            "idle is not missing"
        );
        foreach (
            double n in new[]
            {
                double.NaN,
                double.NegativeInfinity,
                double.PositiveInfinity,
                -1,
                9,
            }
        )
            check(MeterReading.Create(2, n, 8).Used == null, "invalid capacity reading " + n);
        check(
            MeterReading.Create(2, 1, double.NaN).Used == null
                && MeterReading.Create(3, 0, 0).Used == null,
            "unknown memory requires valid total"
        );
        check(
            reading.AtAge(5).DelaySeconds == 0
                && reading.AtAge(6).DelaySeconds == 6
                && reading.AtAge(12).Used == null,
            "delayed and expired readings"
        );
        var previous = historySamples;
        historySamples = new();
        try
        {
            AddTestSample(0, 13, 22);
            AddTestSample(1, 13, null);
            AddTestSample(2, 18, 55);
            var pair = historySamples.ToArray();
            check(
                !pair[1].Connects(pair[0], 0) && pair[1].Connects(pair[0], 1),
                "missing reading only interrupts one trace"
            );
            check(
                !pair[2].Connects(pair[0] with { Tick = -9000 }, 1)
                    && !pair[2].Connects(pair[0] with { Source = "other" }, 0),
                "gap and adapter change"
            );
            var changed = pair[2] with { GpuProvider = "Windows" };
            check(
                !changed.Connects(pair[2], 0) && changed.Connects(pair[2], 2),
                "GPU provider change isolates affected series"
            );
            var chart = new LoadHistory(new Grid(), true);
            chart.Draw();
            check(
                chart.Move(Key.Home) && chart.Move(Key.Enter) && chart.Pinned,
                "pin historical sample"
            );
            historySamples.Clear();
            chart.Draw();
            check(
                chart.Pinned && chart.Move(Key.End) && chart.Selected == 2,
                "pin survives sample eviction"
            );
            check(
                chart.Move(Key.Escape) && !chart.Pinned && chart.Selected == -1,
                "unpin back to empty view"
            );
            for (int i = 0; i < 46; i++)
                AddTestSample(i, 15, 20);
            chart.Draw();
            check(
                chart.Move(Key.End) && chart.Selected == 30,
                "ninety second history by timestamp"
            );
        }
        finally
        {
            historySamples = previous;
        }
    }
}
