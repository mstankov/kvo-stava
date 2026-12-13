using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace KvoStava;

internal record BoardSnapshot(
    DateTimeOffset Time,
    string Source,
    string[] Values,
    bool Live,
    int? GpuC = null
);

// Read existing providers only. A L-Connect startup report is never a live measurement.
internal static class BoardSensors
{
    internal static volatile BoardSnapshot Latest;

    internal static int? SingleGpuTemperature(BoardSnapshot board, DateTimeOffset time) =>
        board is { Live: true, GpuC: > 0 and < 150 }
        && (time - board.Time).Duration().TotalSeconds < 30
            ? board.GpuC
            : null;

    static DateTime next;
    static int busy;

    internal static void Poll()
    {
        if (DateTime.UtcNow < next || Interlocked.Exchange(ref busy, 1) != 0)
            return;
        next = DateTime.UtcNow.AddSeconds(Latest is { Live: false } ? 120 : 10);
        _ = Task.Run(() =>
        {
            try
            {
                Latest = FromWmi("LibreHardwareMonitor")
                    ?? FromWmi("OpenHardwareMonitor")
                    ?? FromReport();
            }
            catch (Exception e)
            {
                System.Diagnostics.Trace.WriteLine(e.Message);
                Latest = null;
            }
            finally
            {
                Volatile.Write(ref busy, 0);
            }
        });
    }

    static BoardSnapshot FromWmi(string provider)
    {
        try
        {
            dynamic locator = Activator.CreateInstance(
                Type.GetTypeFromProgID("WbemScripting.SWbemLocator")
            );
            dynamic service = locator.ConnectServer(".", @"root\" + provider);
            var values = new List<string>();
            var gpuReadings = new List<int>();
            foreach (
                dynamic sensor in service.ExecQuery(
                    "SELECT Name, Identifier, SensorType, Value FROM Sensor WHERE SensorType='Temperature' OR SensorType='Fan'"
                )
            )
            {
                string id = sensor.Identifier;
                string name = sensor.Name;
                if (sensor.Value == null || id == null || string.IsNullOrWhiteSpace(name))
                    continue;
                bool cpu = id.Contains("cpu", StringComparison.OrdinalIgnoreCase);
                bool board =
                    id.Contains("lpc", StringComparison.OrdinalIgnoreCase)
                    || id.Contains("motherboard", StringComparison.OrdinalIgnoreCase);
                if (
                    cpu
                    && !(
                        name.Contains("Package")
                        || name.Contains("Tctl")
                        || name.Contains("Core Max")
                    )
                )
                    continue;
                bool gpu = id.Contains("gpu", StringComparison.OrdinalIgnoreCase);
                if (!cpu && !board && !gpu)
                    continue;
                double value = sensor.Value;
                if (
                    gpu
                    && sensor.SensorType == "Temperature"
                    && name.Equals("GPU Core", StringComparison.OrdinalIgnoreCase)
                    && value is > 0 and < 150
                )
                    gpuReadings.Add((int)Math.Round(value));
                if (double.IsFinite(value))
                    values.Add(
                        $"{(gpu ? id.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() + " " : "")}{name} {value:0} {(sensor.SensorType == "Fan" ? "RPM" : "°C")}"
                    );
            }
            return values.Count == 0
                ? null
                : new BoardSnapshot(
                    DateTimeOffset.Now,
                    provider,
                    values.ToArray(),
                    true,
                    gpuReadings.Count == 1 ? gpuReadings[0] : null
                );
        }
        catch (Exception e)
            when (e
                    is System.Runtime.InteropServices.COMException
                        or UnauthorizedAccessException
                        or ArgumentNullException
            )
        {
            return null;
        }
    }

    static BoardSnapshot FromReport()
    {
        var file = new FileInfo(
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "Lian-Li",
                "L-Connect 3",
                "hwinfo-sensors.json"
            )
        );
        if (!file.Exists || file.Length > 8 * 1024 * 1024)
            return null;
        using var report = JsonDocument.Parse(File.ReadAllBytes(file.FullName));
        return ParseReport(report.RootElement, file.LastWriteTime);
    }

    internal static BoardSnapshot ParseReport(JsonElement root, DateTimeOffset time)
    {
        var readings = new List<string>();
        foreach (var device in root.EnumerateArray())
        {
            if (!device.TryGetProperty("SensorValues", out var sensors))
                continue;
            foreach (string kind in new[] { "READING_TEMP", "READING_FAN" })
            {
                if (
                    !sensors.TryGetProperty(kind, out var rows)
                    || rows.ValueKind != JsonValueKind.Array
                )
                    continue;
                foreach (var row in rows.EnumerateArray())
                {
                    if (
                        !row.TryGetProperty("ReadingLocationName", out var property)
                        || !row.TryGetProperty("Value", out var v)
                        || v.ValueKind != JsonValueKind.Number
                        || !v.TryGetDouble(out double value)
                        || !row.TryGetProperty("IsValid", out var ok)
                        || ok.GetInt32() != 1
                    )
                        continue;
                    string name = property.GetString();
                    if (
                        name
                            is "CPU (Tctl/Tdie)"
                                or "CPU Package"
                                or "VRM MOS"
                                or "Motherboard"
                                or "Chipset"
                        || kind == "READING_FAN"
                            && name != null
                            && !name.StartsWith("GPU", StringComparison.OrdinalIgnoreCase)
                    )
                        readings.Add($"{name} {value:0} {(kind == "READING_FAN" ? "RPM" : "°C")}");
                }
            }
        }
        return readings.Count == 0
            ? null
            : new BoardSnapshot(time, "L-Connect", readings.ToArray(), false);
    }
}
