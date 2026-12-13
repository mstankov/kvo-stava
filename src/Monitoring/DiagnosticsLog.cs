using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace KvoStava;

internal record GpuSensors(
    uint? GraphicsMHz,
    uint? MemoryMHz,
    uint? FanPercent,
    ulong? ClockReasons,
    ulong? SoftwareThermalNs,
    ulong? HardwareThermalNs,
    ulong? PowerBrakeNs
);

partial class Meter
{
    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetClockInfo(IntPtr device, uint clock, out uint mhz);

    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetFanSpeed(IntPtr device, out uint percent);

    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetCurrentClocksThrottleReasons(IntPtr device, out ulong reasons);

    // NVML nvmlFieldValue_t. Only consume successful unsigned 64-bit counters.
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct Counter
    {
        [FieldOffset(0)]
        public uint Id;

        [FieldOffset(24)]
        public int Type;

        [FieldOffset(28)]
        public int Result;

        [FieldOffset(32)]
        public ulong Value;

        public ulong? Nanoseconds => Result == 0 && Type == 3 ? Value : null;
    }

    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetFieldValues(
        IntPtr device,
        int count,
        [In, Out] Counter[] fields
    );

    internal static GpuSensors ReadSensors(IntPtr device)
    {
        if (device == IntPtr.Zero)
            return null;
        Counter[] limits = [new() { Id = 269 }, new() { Id = 270 }, new() { Id = 271 }];
        try
        {
            bool counters = nvmlDeviceGetFieldValues(device, limits.Length, limits) == 0;
            return new GpuSensors(
                nvmlDeviceGetClockInfo(device, 0, out var g) == 0 ? (uint?)g : null,
                nvmlDeviceGetClockInfo(device, 2, out var m) == 0 ? (uint?)m : null,
                nvmlDeviceGetFanSpeed(device, out var fan) == 0 ? (uint?)fan : null,
                nvmlDeviceGetCurrentClocksThrottleReasons(device, out var r) == 0
                    ? (ulong?)r
                    : null,
                counters ? limits[0].Nanoseconds : null,
                counters ? limits[1].Nanoseconds : null,
                counters ? limits[2].Nanoseconds : null
            );
        }
        catch (Exception error) when (error is EntryPointNotFoundException or DllNotFoundException)
        {
            return null;
        }
    }

    internal IntPtr SensorDevice => Valid ? handle : IntPtr.Zero;
}

// Keep the last samples across reboots. Skip a tick rather than queueing work behind a stalled driver.
internal static class DiagnosticsLog
{
    internal static string Folder => Path.Combine(LocalData.Root, "SensorLog");
    static string Marker => Path.Combine(LocalData.Root, "record-sensors.enabled");
    internal static bool Enabled { get; private set; } = File.Exists(Marker);
    static int busy;
    static readonly CoolingHistory history = new();
    internal static volatile CoolingView Latest;
    internal static volatile string Error;

    internal static void Enable(bool value)
    {
        if (value)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Marker, "");
        }
        else
            File.Delete(Marker);
        Enabled = value;
        Error = null;
    }

    internal static void Queue(Meter sample, string game)
    {
        BoardSensors.Poll();
        if (Interlocked.Exchange(ref busy, 1) != 0)
            return;
        var time = DateTimeOffset.Now;
        var device = sample.SensorDevice;
        _ = Task.Run(() =>
        {
            try
            {
                var sensors = Meter.ReadSensors(device);
                var view = history.Add(
                    new CoolingReading(
                        time,
                        sample.Valid
                            ? (sample.Temp > 0 ? (int?)sample.Temp : null)
                            : BoardSensors.SingleGpuTemperature(BoardSensors.Latest, time),
                        sample.Valid && sample.Watts > 0 ? (int?)sample.Watts : null,
                        Meter.ReadFans(device),
                        sensors?.HardwareThermalNs,
                        sensors?.SoftwareThermalNs,
                        Meter.AdapterName(device)
                    )
                );
                Latest = view;
                if (Enabled)
                    Write(sample, game, time, sensors, view);
                Error = null;
            }
            catch (Exception e)
            {
                Error = e.Message;
                Trace.WriteLine(e);
            }
            finally
            {
                Volatile.Write(ref busy, 0);
            }
        });
    }

    internal static void Write(
        Meter sample,
        string game,
        DateTimeOffset time,
        GpuSensors sensors,
        CoolingView view,
        long limit = 4194304
    )
    {
        var row = new
        {
            Time = time,
            UptimeSeconds = Environment.TickCount64 / 1000,
            Game = game,
            CpuPercent = sample.CPU,
            FreeRamGiB = sample.Ram,
            GpuPercent = sample.Valid ? (int?)sample.GPU : null,
            GpuC = view?.Current.Celsius
                ?? (sample.Valid && sample.Temp > 0 ? (int?)sample.Temp : null),
            GpuWatts = sample.Valid && sample.Watts > 0 ? (int?)sample.Watts : null,
            FreeVramGiB = sample.Valid ? (double?)sample.Free : null,
            Background = sample
                .Detail.Processes.Background.Take(3)
                .Select(g => new
                {
                    g.Summary,
                    g.Cpu,
                    g.Gpu,
                    VramMiB = g.Vram,
                }),
            Sensors = sensors,
            Fans = view?.Current.Fans,
            CoolingAlert = view?.Warning,
            Board = BoardSensors.Latest is { Live: true } board
            && (time - board.Time).Duration().TotalSeconds < 30
                ? board
                : null,
        };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(row);
        Directory.CreateDirectory(Folder);
        var file = new FileInfo(Path.Combine(Folder, "current.jsonl"));
        if (file.Exists && file.Length >= limit)
            File.Move(file.FullName, Path.Combine(Folder, "previous.jsonl"), true);
        using var output = new FileStream(
            file.FullName,
            FileMode.Append,
            FileAccess.Write,
            FileShare.Read
        );
        output.Write(bytes);
        output.WriteByte(10);
        output.Flush(true);
    }
}
