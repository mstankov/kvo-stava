using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace KvoStava;

internal static partial class Desktop
{
    static void CheckHardwareV1(Action<bool, string> check)
    {
        var discreteId = new VideoAdapterId(0, 0x2a);
        var sharedId = new VideoAdapterId(1, 0x31);
        var discrete = new VideoAdapter(discreteId, "Fixture Radeon", 0x1002, 8UL << 30, false);
        var shared = new VideoAdapter(sharedId, "Fixture Intel", 0x8086, 1UL << 30, true);
        VideoAdapter[] adapters = [shared, discrete];
        check(
            VideoAdapters.TryParseInstance(
                "pid_123_luid_0x00000000_0x0000002a_phys_1_eng_7_engtype_3D",
                out var adapter,
                out var node,
                out var pid,
                out var engine
            )
                && adapter == discreteId
                && node == 1
                && pid == 123
                && engine == 7,
            "Windows GPU engine binds process, adapter and engine"
        );
        check(
            VideoAdapters.TryParseInstance(
                "luid_0x00000001_0x00000031_phys_0",
                out adapter,
                out node,
                out pid,
                out engine
            )
                && adapter == sharedId
                && node == 0
                && pid == -1
                && engine == -1,
            "Windows GPU adapter memory binds adapter"
        );
        check(
            !VideoAdapters.TryParseInstance("luid_0x0_unknown_phys_0", out _, out _, out _, out _),
            "malformed adapter counters remain unknown"
        );
        check(
            VideoAdapters.Select(adapters, new Dictionary<VideoAdapterId, double>()) == discrete,
            "discrete adapter is the preferred fallback"
        );
        check(
            VideoAdapters.Select(
                adapters,
                new Dictionary<VideoAdapterId, double> { [sharedId] = 45 }
            ) == shared,
            "game GPU activity selects the adapter doing the work"
        );
        check(
            Workload.BusiestEngine([
                new(discreteId, 0, 0, 45, 28),
                new(discreteId, 0, 0, 46, 22),
                new(discreteId, 0, 1, 48, 31),
                new(sharedId, 0, 0, 45, 13),
            ]) == 50,
            "GPU engine load combines processes per engine"
        );
        check(
            Workload.BusiestEngine([]) == null
                && Workload.BusiestEngine([new(discreteId, 0, 0, 1, 0)]) == 0,
            "GPU engine idle is distinct from absent"
        );
        check(
            VideoAdapters.Headroom(shared, 0) == null
                && VideoAdapters.Headroom(discrete, null) == null
                && VideoAdapters.Headroom(discrete, 2L << 30) == 6
                && VideoAdapters.Headroom(discrete, 8L << 30) == 0,
            "dedicated VRAM excludes shared and unavailable memory"
        );
        var a = new Meter
        {
            Valid = true,
            GPU = 90,
            Adapter = discrete,
            Capacity = 8,
            Free = 3,
        };
        var b = new Meter
        {
            Valid = true,
            GPU = 15,
            Adapter = shared,
        };
        var mixed = Meter.Average([a, b]);
        check(
            mixed.GPU == 15
                && !mixed.VramAvailable
                && HardwareSummary
                    .Describe(mixed)
                    .Contains("Shared system memory", StringComparison.Ordinal),
            "hybrid switching keeps adapter load, memory and context separate"
        );
        check(
            SystemContext.DecodeBattery(1, 128, 255, 0) == null
                && SystemContext.DecodeBattery(255, 255, 255, 0) == null
                && SystemContext.DecodeBattery(0, 4, 0, 1) == new BatteryContext(0, false, true),
            "battery absence, unknown and critical charge are distinct"
        );

        var redacted = DiagnosticsLog.Redact(
            """{"Time":"2026-03-09T15:15:12+02:00","GpuPercent":0,"FreeVramGiB":null,"Game":"Private title","Background":[{"Summary":"Personal app"}],"Board":{"Source":"Sensor name"},"CpuPercent":"bad payload"}"""
        );
        using var export = JsonDocument.Parse(redacted ?? "{}");
        var row = export.RootElement;
        check(
            row.TryGetProperty("GpuPercent", out var usage)
                && usage.GetInt32() == 0
                && row.TryGetProperty("FreeVramGiB", out var free)
                && free.ValueKind == JsonValueKind.Null
                && row.TryGetProperty("TimeUtc", out _)
                && !row.TryGetProperty("CpuPercent", out _)
                && !row.TryGetProperty("Game", out _)
                && !row.TryGetProperty("Background", out _)
                && !row.TryGetProperty("Board", out _)
                && DiagnosticsLog.Redact("{") == null,
            "sensor export keeps safe numeric signals and drops private fields"
        );
        CheckDiagnosticsV1(check);
        CheckAdapterMatrix(check);
    }

    static void CheckAdapterMatrix(Action<bool, string> check)
    {
        var intel = new VideoAdapter(new(0, 0x51), "Fixture Intel Arc", 0x8086, 12UL << 30, false);
        var nvidia = new VideoAdapter(new(0, 0x52), "Fixture NVIDIA", 0x10DE, 8UL << 30, false);
        var amd = new VideoAdapter(new(0, 0x53), "Fixture AMD integrated", 0x1002, 2UL << 30, true);
        var unknown = new VideoAdapter(new(0, 0x54), "Fixture GPU", 0, 4UL << 30, null);
        check(
            VideoAdapters.Select([], new Dictionary<VideoAdapterId, double>()) == null
                && VideoAdapters.Headroom(unknown, 0) == null,
            "missing adapter and unidentified GPU memory remain unknown"
        );
        check(
            VideoAdapters.Select(
                [amd, intel, nvidia],
                new Dictionary<VideoAdapterId, double>
                {
                    [nvidia.Luid.Value] = 15,
                    [intel.Luid.Value] = 65,
                    [amd.Luid.Value] = 30,
                }
            ) == intel
                && VideoAdapters.Headroom(intel, 10L << 30) == 2,
            "Intel discrete GPU selection preserves dedicated memory on a mixed-vendor system"
        );
        check(
            VideoAdapters.Select(
                [intel, amd],
                new Dictionary<VideoAdapterId, double>
                {
                    [amd.Luid.Value] = 50,
                    [new(0, 0x55)] = 100,
                }
            ) == amd
                && VideoAdapters.Headroom(amd, 0) == null,
            "an unmatched GPU counter neither selects an adapter nor turns shared memory into VRAM"
        );
        check(
            WindowsGpuSensors.Decode(0, 1500000000, uint.MaxValue, true)
                == new WindowsGpuReading(null, 1500, null)
                && WindowsProcessMetrics.ShortName(@"C:\Games\Example.EXE") == "Example",
            "partial hardware sensor and native executable name normalization"
        );
    }

    static void CheckDiagnosticsV1(Action<bool, string> check)
    {
        var boot = DateTimeOffset.Parse(
            "2026-03-09T15:00:00+02:00",
            System.Globalization.CultureInfo.InvariantCulture
        );
        var issue = new SystemIncident(boot.AddSeconds(22), "Unexpected restart", true, 317, boot);
        var previousBoot = new IncidentReading(boot.AddSeconds(-4), 81, null, null, 2.1, null, 10);
        var newBoot = previousBoot with { Time = boot.AddSeconds(8), UptimeSeconds = 8 };
        check(
            IncidentHistory.FindBoot(issue.Time, [boot.AddHours(-2), boot, boot.AddHours(1)])
                == boot
                && IncidentHistory
                    .Before(issue, [newBoot, previousBoot])
                    .SequenceEqual([previousBoot]),
            "restart evidence excludes new boot but accepts a short preceding session"
        );
        check(
            IncidentHistory.NeedsReview(issue, null)
                && !IncidentHistory.NeedsReview(issue, IncidentHistory.Key(issue))
                && IncidentHistory.NeedsReview(
                    issue with
                    {
                        RecordId = 318,
                    },
                    IncidentHistory.Key(issue)
                ),
            "review acknowledgement is scoped to the exact Windows restart"
        );
        check(
            VideoAdapters.DecodeDriverVersion(0x00200000001017CA) == "32.0.16.6090"
                && VideoAdapters.DecodeDriverVersion(0) == null,
            "Windows driver version decodes four words"
        );
        check(
            WindowsGpuSensors.Decode(437, 1500000000, 0, true) == new WindowsGpuReading(44, 1500, 0)
                && WindowsGpuSensors.Decode(0, 0, 0, false) == null,
            "Windows thermal units and unsupported fan sensor stay distinct"
        );
        var today = new DateOnly(2026, 3, 9);
        TrendDay Daily(int offset, string driver, double average, int count = 20) =>
            new(
                today.AddDays(offset),
                TrendMetric.GpuTemperature,
                "Fixture GPU",
                driver,
                100,
                count,
                average * count,
                average
            );
        var changes = DiagnosticsTrends.Compare(
            today,
            [
                Daily(-12, "1.0", 40),
                Daily(-8, "1.0", 60, 200),
                Daily(-6, "1.0", 70),
                Daily(-4, "1.0", 74),
                Daily(-3, "2.0", 99),
                Daily(-1, "1.0", 98, 1),
                Daily(0, "1.0", 95),
            ]
        );
        check(
            changes is [{ Before: 50, After: 72, BeforeDays: 2, AfterDays: 2 }],
            "historical comparisons use equally weighted complete days and a matching driver"
        );
        check(
            IncidentSampleDetails(
                    previousBoot with
                    {
                        AdapterName = "Fixture GPU",
                        DriverVersion = "1.0",
                        Sensors = new GpuSensors(1950, 1200, null, 0x41, null, null, null),
                    }
                )
                .Contains("Graphics clock 1950 MHz", StringComparison.Ordinal)
                && ClockReason(0x41)
                    .Contains("idle, hardware thermal limit", StringComparison.Ordinal),
            "incident details expose recorded driver and clock context"
        );
    }
}
