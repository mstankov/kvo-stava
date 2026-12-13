using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace KvoStava;

internal sealed record BatteryContext(int? Percent, bool? OnAc, bool? BatterySaver);

internal sealed record SystemContext(
    BatteryContext Battery = null,
    double? DiskMiBPerSecond = null,
    double? NetworkMiBPerSecond = null
)
{
    [StructLayout(LayoutKind.Sequential)]
    struct PowerStatus
    {
        public byte Ac,
            Flags,
            Percent,
            Saver;
        public uint Lifetime,
            FullLifetime;
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetSystemPowerStatus(out PowerStatus status);

    internal static BatteryContext ReadBattery() =>
        GetSystemPowerStatus(out var s) ? DecodeBattery(s.Ac, s.Flags, s.Percent, s.Saver) : null;

    internal static BatteryContext DecodeBattery(byte ac, byte flags, byte percent, byte saver)
    {
        if (flags == 128 || flags == 255 && percent > 100)
            return null;
        return new BatteryContext(
            percent <= 100 ? percent : null,
            ac <= 1 ? ac == 1 : null,
            saver <= 1 ? saver == 1 : null
        );
    }

    static CounterSample? previousDisk;
    static Dictionary<string, (long Received, long Sent)> previousNetwork = new();
    static long previousTick;

    internal static SystemContext ReadActivity() =>
        new(DiskMiBPerSecond: ReadDisk(), NetworkMiBPerSecond: ReadNetwork());

    static double? ReadDisk()
    {
        try
        {
            var items = Workload.Get("PhysicalDisk", "Disk Bytes/sec");
            var sample = items["_Total"]?.Sample;
            var previous = previousDisk;
            previousDisk = sample;
            if (
                sample is not { } current
                || previous is not { } before
                || current.RawValue < before.RawValue
                || current.TimeStamp <= before.TimeStamp
            )
                return null;
            double value = CounterSample.Calculate(before, current);
            return double.IsFinite(value) && value >= 0 ? value / 1048576d : null;
        }
        catch (Exception e)
        {
            previousDisk = null;
            Trace.WriteLine(e.Message);
            return null;
        }
    }

    static double? ReadNetwork()
    {
        long tick = Stopwatch.GetTimestamp();
        double elapsed = (tick - previousTick) / (double)Stopwatch.Frequency;
        previousTick = tick;
        var current = new Dictionary<string, (long, long)>();
        double? busiest = null;
        try
        {
            foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (
                    adapter.OperationalStatus != OperationalStatus.Up
                    || adapter.NetworkInterfaceType
                        is NetworkInterfaceType.Loopback
                            or NetworkInterfaceType.Tunnel
                )
                    continue;
                IPInterfaceStatistics statistics;
                try
                {
                    statistics = adapter.GetIPStatistics();
                }
                catch (NetworkInformationException)
                {
                    continue;
                }
                long received = statistics.BytesReceived;
                long sent = statistics.BytesSent;
                current[adapter.Id] = (received, sent);
                if (
                    elapsed is >= .1 and <= 18
                    && previousNetwork.TryGetValue(adapter.Id, out var before)
                    && received >= before.Received
                    && sent >= before.Sent
                )
                    busiest = Math.Max(
                        busiest ?? 0,
                        (received - before.Received + (double)(sent - before.Sent))
                            / (elapsed * 1048576d)
                    );
            }
        }
        catch (NetworkInformationException e)
        {
            Trace.WriteLine(e.Message);
        }
        previousNetwork = current;
        return busiest;
    }
}

internal static class HardwareSummary
{
    internal static string Describe(Meter m)
    {
        var gpu = new List<string> { m.Adapter?.Name ?? "Graphics adapter unavailable" };
        if (m.AdapterCount > 1)
            gpu.Add(
                m.Detail.GameAdapter
                    ? $"Game activity on this adapter · {m.AdapterCount} detected"
                    : $"Monitoring this adapter · {m.AdapterCount} detected"
            );
        gpu.Add(m.Valid ? $"GPU load via {m.GpuSource ?? "driver"}" : "GPU load unavailable");
        if (m.Adapter?.DriverVersion is { } driver)
            gpu.Add($"Driver {driver}");
        gpu.Add(
            m.Adapter?.Integrated == true ? "Shared system memory"
            : m.VramAvailable ? $"{m.Free:0.0} GiB dedicated VRAM free"
            : "Dedicated VRAM headroom unavailable"
        );
        var cooling = new List<string>();
        if (m.GpuTemperature is int temperature)
            cooling.Add(
                m.GpuTemperatureSource is { } source
                    ? $"{temperature} °C ({source})"
                    : $"{temperature} °C"
            );
        if (m.GpuPower is int watts)
            cooling.Add($"{watts} W");
        if (
            m.SensorDevice == IntPtr.Zero
            && WindowsGpuSensors.Current(m.Adapter?.Luid, DateTimeOffset.Now)?.MainFanRpm
                is uint speed
        )
            cooling.Add($"Main fan {speed} RPM");
        if (cooling.Count == 0)
            cooling.Add("GPU cooling telemetry unavailable");
        var activity = new List<string>();
        if (m.SystemContext.Battery is { } battery)
            activity.Add(
                string.Join(
                    " · ",
                    new[]
                    {
                        battery.Percent is int percent
                            ? $"Battery {percent}%"
                            : "Battery level unavailable",
                        battery.OnAc is true ? "Plugged in"
                        : battery.OnAc is false ? "On battery"
                        : null,
                        battery.BatterySaver is true ? "Battery saver on" : null,
                    }.Where(s => s != null)
                )
            );
        if (m.SystemContext.DiskMiBPerSecond is double disk)
            activity.Add($"Disk activity {disk:0.0} MiB/s");
        if (m.SystemContext.NetworkMiBPerSecond is double network)
            activity.Add($"Busiest network link {network:0.0} MiB/s");
        return string.Join(
            "\n",
            new[]
            {
                string.Join(" · ", gpu),
                string.Join(" · ", cooling),
                string.Join(" · ", activity),
            }.Where(s => s.Length > 0)
        );
    }
}
