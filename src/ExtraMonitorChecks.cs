using System;
using System.Linq;
using System.Net;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace KvoStava;

internal static partial class Desktop
{
    static void CheckExtraMonitor(Action<bool, string> check)
    {
        var commit = CommitReading.FromPages(262144, 524288, 4096);
        check(
            commit is { UsedGiB: 1, LimitGiB: 2 } && CommitReading.FromPages(1024, 0, 4096) == null,
            "memory commit differentiates actual pages from unavailable capacity"
        );
        var adapter = new VideoAdapterId(0, 1);
        var engines = GpuEngineReading.Summarize([
            new(adapter, 0, 0, 10, 25, "3D"),
            new(adapter, 0, 0, 11, 38, "3D"),
            new(adapter, 1, 0, 10, 18, "3D"),
            new(adapter, 0, 1, 11, 14, "VideoDecode"),
        ]);
        check(
            engines.SequenceEqual(
                new GpuEngineReading[] { new("3D", 63, 2), new("VideoDecode", 14, 1) }
            )
                && GpuEngineReading.ReadKind("pid_11_phys_0_eng_1_engtype_VideoDecode")
                    == "VideoDecode",
            "GPU engine grouping sums one engine and reports the busiest of each type"
        );
        var disks = WindowsDiskHealth.Parse(
            """[{"Name":"Fixture disk","Health":"Warning","Operational":"Degraded"}]"""
        );
        check(
            disks.Length == 1
                && disks[0].Health == "Warning"
                && disks[0].Operational == "Degraded"
                && WindowsDiskHealth.Parse("provider missing").Length == 0,
            "Windows disk status handles provider readings and unavailable output"
        );
        check(
            MonitorLatency.TryNormalize("  localhost  ", out string host)
                && host == "localhost"
                && MonitorLatency.TryNormalize("::1", out _)
                && !MonitorLatency.TryNormalize("https://example.test/path", out _)
                && !MonitorLatency.TryNormalize("example.test other.test", out _)
                && !MonitorLatency.TryNormalize("224.0.0.1", out _),
            "latency accepts one hostname or address"
        );
        var latency = MonitorLatency.Summarize(IPAddress.Loopback, [10, 16, null, 24, 20]);
        var noReplies = MonitorLatency.Summarize(IPAddress.Loopback, [null, null]);
        check(
            latency is { Replies: 4, Sent: 5, MedianMs: 18, JitterMs: 5 }
                && noReplies is { Replies: 0, MedianMs: null, JitterMs: null }
                && MonitorLatency.Summarize(IPAddress.Loopback, [4, null, 20]).JitterMs == null,
            "latency measures median and changes between consecutive replies"
        );
        var previous = data.Detail;
        try
        {
            data.Detail = new Workload
            {
                ReadAt = DateTime.UtcNow,
                Peak = 87,
                PeakProcessor = "3",
                Commit = commit,
                EngineReadings = engines,
            };
            PaintExtraMonitor();
            var cards = (UniformGrid)Control<StackPanel>("ExtraMonitor").Children[0];
            check(
                cards.Children.Count == 4
                    && extraCpu.Text.Contains("87%")
                    && extraGpu.Text.Contains("3D 63%")
                    && extraCommit.Text.Contains("GiB"),
                "Monitor shows live CPU, commit, GPU engines and on-demand diagnostics"
            );
            data.Detail.ReadAt = DateTime.UtcNow.AddMinutes(-1);
            PaintExtraMonitor();
            check(
                !extraCpu.Text.Contains("87%") && !extraGpu.Text.Contains("3D 63%"),
                "Monitor discards stale detail readings"
            );
        }
        finally
        {
            data.Detail = previous;
            PaintExtraMonitor();
        }
    }
}
