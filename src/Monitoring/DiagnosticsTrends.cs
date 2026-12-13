using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace KvoStava;

internal enum TrendMetric
{
    Cpu,
    FreeRam,
    GpuTemperature,
    GraphicsClock,
}

internal sealed record TrendDay(
    DateOnly Day,
    TrendMetric Metric,
    string Device,
    string Driver,
    int? Watts,
    long Count,
    double Sum,
    double Minimum
);

internal sealed record TrendChange(
    TrendMetric Metric,
    string Device,
    string Driver,
    int? Watts,
    double Before,
    double After,
    int BeforeDays,
    int AfterDays
)
{
    public string Label
    {
        get
        {
            string metric = Metric switch
            {
                TrendMetric.Cpu => "CPU load",
                TrendMetric.FreeRam => "Daily low free RAM",
                TrendMetric.GpuTemperature => "GPU temperature",
                _ => "Graphics clock",
            };
            return Watts is int band ? $"{metric} · {Device} · {band}–{band + 49} W" : metric;
        }
    }

    public string Detail
    {
        get
        {
            string unit = Metric switch
            {
                TrendMetric.Cpu => "%",
                TrendMetric.FreeRam => "GiB",
                TrendMetric.GpuTemperature => "°C",
                _ => "MHz",
            };
            string shift = Metric == TrendMetric.Cpu ? "percentage points" : unit;
            string driver = Driver == null ? "" : $" · Driver {Driver}";
            return $"{Before:0.0} → {After:0.0} {unit} · {After - Before:+0.0;-0.0;0.0} {shift} · {BeforeDays} and {AfterDays} sampled days{driver}";
        }
    }
}

internal static class DiagnosticsTrends
{
    static readonly object gate = new();
    const int RetentionDays = 30;
    const int RowLimit = 4096;
    static string FileName => Path.Combine(DiagnosticsLog.Folder, "daily-trends.json");
    static Dictionary<
        (DateOnly Day, TrendMetric Metric, string Device, string Driver, int? Watts),
        TrendDay
    > entries;
    static DateTimeOffset nextWrite;

    static DateOnly Day(DateTimeOffset time) => DateOnly.FromDateTime(time.UtcDateTime);

    static void Load()
    {
        if (entries != null)
            return;
        entries = new();
        try
        {
            var file = new FileInfo(FileName);
            if (!file.Exists || file.Length > 1024 * 1024)
                return;
            var saved = JsonSerializer.Deserialize<TrendDay[]>(File.ReadAllText(file.FullName));
            if (saved == null)
                return;
            foreach (var row in saved.Take(RowLimit).Where(Valid))
                entries[(row.Day, row.Metric, row.Device, row.Driver, row.Watts)] = row;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            System.Diagnostics.Trace.WriteLine(e);
        }
    }

    static bool Valid(TrendDay row) =>
        row is { Count: > 0 and <= 200000, Sum: >= 0, Minimum: >= 0 }
        && row.Day >= DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-RetentionDays)
        && double.IsFinite(row.Sum)
        && double.IsFinite(row.Minimum)
        && Enum.IsDefined(row.Metric)
        && (row.Device == null || row.Device.Length <= 128)
        && (row.Driver == null || Version.TryParse(row.Driver, out _))
        && row.Watts is null or >= 0 and <= 2000;

    static void Add(TrendDay value)
    {
        var key = (value.Day, value.Metric, value.Device, value.Driver, value.Watts);
        if (entries.TryGetValue(key, out var current))
            entries[key] = current with
            {
                Count = current.Count + value.Count,
                Sum = current.Sum + value.Sum,
                Minimum = Math.Min(current.Minimum, value.Minimum),
            };
        else
            entries[key] = value;
    }

    internal static void Record(Meter sample, DateTimeOffset time, GpuSensors sensors)
    {
        lock (gate)
        {
            Load();
            var day = Day(time);
            if (sample.CpuAvailable)
                Add(new(day, TrendMetric.Cpu, null, null, null, 1, sample.CPU, sample.CPU));
            if (sample.RamAvailable)
                Add(new(day, TrendMetric.FreeRam, null, null, null, 1, sample.Ram, sample.Ram));
            if (
                sample.Adapter is { Name: { } device, DriverVersion: { } driver }
                && sample.GpuPower is int power
                && power is >= 0 and <= 2000
            )
            {
                int watts = power / 50 * 50;
                if (sample.GpuTemperature is int temperature)
                    Add(
                        new(
                            day,
                            TrendMetric.GpuTemperature,
                            device,
                            driver,
                            watts,
                            1,
                            temperature,
                            temperature
                        )
                    );
                if (sensors?.GraphicsMHz is > 0 and <= 10000)
                {
                    var mhz = sensors.GraphicsMHz.Value;
                    Add(new(day, TrendMetric.GraphicsClock, device, driver, watts, 1, mhz, mhz));
                }
            }
            if (time < nextWrite)
                return;
            nextWrite = time.AddMinutes(1);
            Directory.CreateDirectory(DiagnosticsLog.Folder);
            foreach (
                var key in entries.Keys.Where(k => k.Day < day.AddDays(-RetentionDays)).ToArray()
            )
                entries.Remove(key);
            var snapshot = entries.Values.OrderByDescending(row => row.Day).Take(RowLimit);
            File.WriteAllText(FileName + ".tmp", JsonSerializer.Serialize(snapshot));
            File.Move(FileName + ".tmp", FileName, true);
        }
    }

    internal static TrendChange[] Read(DateTimeOffset now)
    {
        TrendDay[] rows;
        lock (gate)
        {
            Load();
            rows = entries.Values.ToArray();
        }
        return Compare(Day(now), rows);
    }

    internal static TrendChange[] Compare(DateOnly today, IEnumerable<TrendDay> rows)
    {
        var recentStart = today.AddDays(-7);
        var priorStart = today.AddDays(-14);
        var output = new List<TrendChange>();
        foreach (
            var group in rows.Where(row =>
                    row.Day >= priorStart && row.Day < today && row.Count >= 20
                )
                .GroupBy(row => (row.Metric, row.Device, row.Driver, row.Watts))
        )
        {
            var before = group.Where(row => row.Day < recentStart).ToArray();
            var after = group.Where(row => row.Day >= recentStart).ToArray();
            if (before.Length < 2 || after.Length < 2)
                continue;
            // Equal weight per sampled day, so a long gaming session cannot dominate a week.
            static double Mean(TrendDay[] days) =>
                days.Average(row =>
                    row.Metric == TrendMetric.FreeRam ? row.Minimum : row.Sum / row.Count
                );
            var (metric, device, driver, watts) = group.Key;
            output.Add(
                new(
                    metric,
                    device,
                    driver,
                    watts,
                    Mean(before),
                    Mean(after),
                    before.Length,
                    after.Length
                )
            );
        }
        return output
            .OrderBy(row => row.Metric)
            .ThenBy(row => row.Device)
            .ThenBy(row => row.Watts)
            .ToArray();
    }
}
