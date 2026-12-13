using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace KvoStava;

internal record FanChannel(int Channel, uint? Rpm, string Policy);

internal record CoolingReading(
    DateTimeOffset Time,
    int? Celsius,
    int? Watts,
    FanChannel[] Fans,
    ulong? HardwareNs,
    ulong? SoftwareNs,
    string Adapter = null,
    VideoAdapterId? AdapterId = null
);

internal record CoolingView(
    CoolingReading Current,
    CoolingReading[] History,
    string[] Events,
    string Warning,
    int AlertId,
    bool StoppedFan = false
);

partial class Meter
{
    [StructLayout(LayoutKind.Sequential)]
    struct FanSpeed
    {
        public uint Version,
            Index,
            Rpm;
    }

    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetNumFans(IntPtr device, out uint count);

    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetFanSpeedRPM(IntPtr device, ref FanSpeed speed);

    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetFanControlPolicy_v2(IntPtr device, uint index, out uint policy);

    internal static FanChannel[] ReadFans(IntPtr device)
    {
        if (device == IntPtr.Zero)
            return [];
        var fans = new List<FanChannel>();
        try
        {
            if (nvmlDeviceGetNumFans(device, out uint count) != 0)
                return [];
            for (uint index = 0; index < Math.Min(count, 16u); index++)
            {
                var speed = new FanSpeed { Version = 0x100000c, Index = index };
                uint? rpm = null;
                string mode = "Unknown";
                try
                {
                    if (nvmlDeviceGetFanSpeedRPM(device, ref speed) == 0)
                        rpm = speed.Rpm;
                }
                catch (EntryPointNotFoundException)
                { /* Older drivers may only report policy. */
                }
                try
                {
                    if (nvmlDeviceGetFanControlPolicy_v2(device, index, out uint policy) == 0)
                        mode = policy switch
                        {
                            0 => "Auto",
                            1 => "Manual",
                            _ => "Unknown",
                        };
                }
                catch (EntryPointNotFoundException)
                { /* RPM still works on some drivers. */
                }
                fans.Add(new FanChannel((int)index + 1, rpm, mode));
            }
        }
        catch (Exception e) when (e is EntryPointNotFoundException or DllNotFoundException)
        {
            return [];
        }
        return fans.ToArray();
    }
}

// Updated by the single sensor worker. Only immutable snapshots cross to the dispatcher.
internal sealed class CoolingHistory
{
    readonly Queue<CoolingReading> history = new();
    readonly Queue<string> events = new();
    readonly Dictionary<int, (DateTimeOffset Since, int StartC)> stopped = new();
    CoolingReading last;
    DateTimeOffset thermalUntil;
    bool lastHardware;
    string warning;
    int alertId;

    // Compare cooling at similar power. Avoid ratios that would need ambient temperature.
    internal static string PowerBands(CoolingReading[] rows)
    {
        var bands = rows.Where(r => r.Watts is > 0 && r.Celsius.HasValue)
            .GroupBy(r => r.Watts.Value / 50)
            .Where(g => g.Count() >= 10)
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var rpm = g.Average(r => (double?)r.Fans.Max(f => f.Rpm));
                return $"{50 * g.Key}–{50 * g.Key + 49} W    ·    {g.Average(r => r.Celsius):0.0} °C    ·    {rpm?.ToString("0") ?? "—"} RPM    ·    {g.Count()} samples";
            })
            .ToArray();
        return bands.Length == 0
            ? "Collecting samples at similar power levels…"
            : string.Join("\n", bands);
    }

    static bool Increased(ulong? before, ulong? after) => before.HasValue && after > before;

    internal CoolingView Add(CoolingReading now)
    {
        void Note(string message)
        {
            events.Enqueue($"{now.Time:HH:mm:ss}   {message}");
            while (events.Count > 5)
                events.Dequeue();
        }
        bool continuous =
            last != null && now.Time >= last.Time && (now.Time - last.Time).TotalSeconds <= 12;
        if (last != null && (last.Adapter != now.Adapter || last.AdapterId != now.AdapterId))
        {
            continuous = false;
            history.Clear();
            events.Clear();
            thermalUntil = default;
        }
        if (!continuous)
        {
            stopped.Clear();
            thermalUntil = default;
        }
        bool hardware = continuous && Increased(last.HardwareNs, now.HardwareNs);
        bool software = continuous && Increased(last.SoftwareNs, now.SoftwareNs);
        if (hardware || software)
        {
            if (now.Time >= thermalUntil || hardware && !lastHardware)
                Note((hardware ? "Hardware" : "Software") + " thermal slowdown");
            lastHardware = hardware;
            thermalUntil = now.Time.AddSeconds(30);
        }
        string problem = null;
        foreach (var fan in now.Fans)
        {
            var previous = continuous
                ? last.Fans.FirstOrDefault(x => x.Channel == fan.Channel)?.Rpm
                : null;
            if (previous.HasValue && fan.Rpm.HasValue && (previous == 0) != (fan.Rpm == 0))
                Note(
                    $"Fan {fan.Channel} {(fan.Rpm == 0 ? "stopped" : "started")} · {now.Celsius?.ToString() ?? "—"} °C"
                );

            // Zero-RPM idle is expected. Require sustained heat plus a rise or high temperature.
            if (fan.Rpm != 0 || now.Celsius is not >= 65)
            {
                stopped.Remove(fan.Channel);
                continue;
            }
            stopped.TryAdd(fan.Channel, (now.Time, now.Celsius.Value));
            var state = stopped[fan.Channel];
            if (
                (now.Time - state.Since).TotalSeconds >= 9
                && (now.Celsius >= 75 || now.Celsius >= state.StartC + 3)
            )
                problem ??= $"Fan {fan.Channel} reads 0 RPM while hot";
        }
        foreach (var key in stopped.Keys.ToArray())
            if (!now.Fans.Any(f => f.Channel == key))
                stopped.Remove(key);
        if (problem != null && problem != warning)
            Note(problem);
        bool stoppedFan = problem != null;
        if (problem == null && now.Time < thermalUntil)
            problem = "GPU thermal slowdown detected";
        if (problem != null && problem != warning)
            alertId++;
        warning = problem;
        history.Enqueue(now);
        while (history.Count > 240 || now.Time - history.Peek().Time > TimeSpan.FromMinutes(10))
            history.Dequeue();
        last = now;
        return new CoolingView(
            now,
            history.ToArray(),
            events.Reverse().ToArray(),
            warning,
            alertId,
            stoppedFan
        );
    }
}
