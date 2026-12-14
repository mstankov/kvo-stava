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
    ulong? PowerBrakeNs,
    uint? WindowsFanRpm = null,
    string Source = null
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
            bool counters;
            try
            {
                counters = nvmlDeviceGetFieldValues(device, limits.Length, limits) == 0;
            }
            catch (EntryPointNotFoundException)
            {
                counters = false;
            }
            return new GpuSensors(
                nvmlDeviceGetClockInfo(device, 0, out var g) == 0 ? (uint?)g : null,
                nvmlDeviceGetClockInfo(device, 2, out var m) == 0 ? (uint?)m : null,
                nvmlDeviceGetFanSpeed(device, out var fan) == 0 ? (uint?)fan : null,
                nvmlDeviceGetCurrentClocksThrottleReasons(device, out var r) == 0
                    ? (ulong?)r
                    : null,
                counters ? limits[0].Nanoseconds : null,
                counters ? limits[1].Nanoseconds : null,
                counters ? limits[2].Nanoseconds : null,
                Source: "NVML"
            );
        }
        catch (Exception error) when (error is EntryPointNotFoundException or DllNotFoundException)
        {
            return null;
        }
    }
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
                var windows =
                    device == IntPtr.Zero && sample.Adapter?.Luid is { } id
                        ? WindowsGpuSensors.Read(id, time)
                        : null;
                if (sensors == null && windows != null)
                    sensors = new(
                        null,
                        windows.MemoryMHz,
                        null,
                        null,
                        null,
                        null,
                        null,
                        windows.MainFanRpm,
                        "Windows"
                    );
                var view = history.Add(
                    new CoolingReading(
                        time,
                        windows?.Celsius ?? sample.GpuTemperature,
                        sample.GpuPower,
                        Meter.ReadFans(device),
                        sensors?.HardwareThermalNs,
                        sensors?.SoftwareThermalNs,
                        sample.Adapter?.Name,
                        sample.Adapter?.Luid
                    )
                );
                Latest = view;
                if (Enabled)
                {
                    Write(
                        sample,
                        game,
                        time,
                        sensors,
                        view,
                        temperatureSource: windows?.Celsius != null
                            ? "Windows"
                            : sample.GpuTemperatureSource
                    );
                    DiagnosticsTrends.Record(sample, time, sensors);
                }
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
        long limit = 4194304,
        string temperatureSource = null
    )
    {
        var row = new
        {
            Time = time,
            UptimeSeconds = Environment.TickCount64 / 1000,
            Game = game,
            CpuPercent = sample.CpuAvailable ? (int?)sample.CPU : null,
            FreeRamGiB = sample.RamAvailable ? (double?)sample.Ram : null,
            GpuPercent = sample.Valid ? (int?)sample.GPU : null,
            GpuC = view?.Current.Celsius ?? sample.GpuTemperature,
            GpuWatts = sample.GpuPower,
            FreeVramGiB = sample.VramAvailable ? (double?)sample.Free : null,
            AdapterName = sample.Adapter?.Name,
            DriverVersion = sample.Adapter?.DriverVersion,
            GpuTemperatureSource = temperatureSource ?? sample.GpuTemperatureSource,
            sample.GpuSource,
            sample.VramSource,
            sample.SystemContext,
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
            FileShare.Read | FileShare.Delete
        );
        output.Write(bytes);
        output.WriteByte(10);
        output.Flush(true);
    }

    static readonly string[] ExportNumericFields =
    [
        "UptimeSeconds",
        "CpuPercent",
        "FreeRamGiB",
        "GpuPercent",
        "GpuC",
        "GpuWatts",
        "FreeVramGiB",
    ];

    internal static string Redact(string line, bool csv = false, DateTimeOffset? since = null)
    {
        try
        {
            using var document = JsonDocument.Parse(line);
            var row = document.RootElement;
            if (
                row.ValueKind != JsonValueKind.Object
                || !row.TryGetProperty("Time", out var time)
                || time.ValueKind != JsonValueKind.String
                || !time.TryGetDateTimeOffset(out var stamp)
                || (since.HasValue && stamp < since.Value)
            )
                return null;
            if (csv)
            {
                var result = new System.Text.StringBuilder(
                    stamp.UtcDateTime.ToString(
                        "O",
                        System.Globalization.CultureInfo.InvariantCulture
                    )
                );
                foreach (var column in ExportNumericFields)
                {
                    result.Append(',');
                    if (
                        row.TryGetProperty(column, out var value)
                        && value.ValueKind == JsonValueKind.Number
                    )
                        result.Append(value.GetRawText());
                }
                return result.ToString();
            }
            var fields = new System.Collections.Generic.Dictionary<string, object>
            {
                ["TimeUtc"] = stamp.UtcDateTime,
            };
            foreach (string key in ExportNumericFields)
                if (
                    row.TryGetProperty(key, out var value)
                    && value.ValueKind is JsonValueKind.Number or JsonValueKind.Null
                )
                    fields.Add(key, value);
            return JsonSerializer.Serialize(fields);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static string CsvHeader => "TimeUtc," + string.Join(",", ExportNumericFields);

    internal static string[] Snapshot(
        bool csv,
        DateTimeOffset? since,
        System.Threading.CancellationToken cancellation = default
    )
    {
        var sources = new[] { "previous.jsonl", "current.jsonl" }.Select(name =>
            Path.Combine(Folder, name)
        );
        var rows = new System.Collections.Generic.List<string>();
        foreach (string source in sources)
        {
            FileStream input;
            try
            {
                input = new FileStream(
                    source,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete
                );
            }
            catch (FileNotFoundException)
            {
                continue;
            }
            catch (DirectoryNotFoundException)
            {
                continue;
            }
            using var reader = new StreamReader(input);
            if (input.Length > 5 * 1024 * 1024)
                throw new IOException("Sensor file exceeds the expected size.");
            while (reader.ReadLine() is { } line)
            {
                cancellation.ThrowIfCancellationRequested();
                if (Redact(line, csv, since) is not { } sanitized)
                    continue;
                rows.Add(sanitized);
            }
        }

        return rows.ToArray();
    }

    internal static int Export(string destination, bool csv, DateTimeOffset? since, bool replace)
    {
        var sources = new[] { "previous.jsonl", "current.jsonl" }
            .Select(name => Path.Combine(Folder, name))
            .ToArray();
        if (
            sources.Any(source =>
                string.Equals(
                    Path.GetFullPath(destination),
                    source,
                    StringComparison.OrdinalIgnoreCase
                )
            )
        )
            throw new IOException("Choose a destination outside the active sensor logs.");
        var rows = Snapshot(csv, since);
        return SafeSave.Write(
            destination,
            output =>
            {
                if (csv)
                    output.WriteLine(CsvHeader);
                foreach (var row in rows)
                    output.WriteLine(row);
                return rows.Length;
            },
            replace
        );
    }
}
