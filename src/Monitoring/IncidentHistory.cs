using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace KvoStava;

internal record SystemIncident(DateTimeOffset Time, string Description, bool Restart);

internal record IncidentReading(
    DateTimeOffset Time,
    int? GpuC,
    int? GpuWatts,
    string CoolingAlert,
    double? FreeRamGiB,
    string Game,
    long? UptimeSeconds = null
);

internal static class IncidentHistory
{
    // Match source and ID together. Event numbers are not unique across providers.
    const string Query =
        "*[System[TimeCreated[timediff(@SystemTime) <= 604800000] and ((Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41) or (Provider[@Name='Display'] and EventID=4101) or (Provider[@Name='Microsoft-Windows-WHEA-Logger'] and (Level=1 or Level=2 or Level=3)) or ((Provider[@Name='nvlddmkm'] or Provider[@Name='amdkmdag'] or Provider[@Name='igfx']) and Level=2))]]";

    static IEnumerable<SystemIncident> Recent()
    {
        using var reader = new EventLogReader(
            new EventLogQuery("System", PathType.LogName, Query) { ReverseDirection = true }
        );
        while (true)
        {
            using var record = reader.ReadEvent();
            if (record == null)
                yield break;
            if (record.TimeCreated is not DateTime time)
                continue;
            string description = record.ProviderName switch
            {
                "Microsoft-Windows-Kernel-Power" => "Unexpected restart recorded at boot",
                "Display" => "Display driver recovered",
                "Microsoft-Windows-WHEA-Logger" => record.Level == 3
                    ? "Hardware warning"
                    : "Hardware error",
                _ => "Graphics driver error",
            };
            yield return new(
                time,
                $"{description} · {record.ProviderName} {record.Id}",
                record.ProviderName == "Microsoft-Windows-Kernel-Power"
            );
        }
    }

    internal static IncidentReading Parse(string line)
    {
        try
        {
            var row = JsonSerializer.Deserialize<IncidentReading>(line);
            return row?.Time > DateTimeOffset.MinValue ? row : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    static IEnumerable<IncidentReading> ReadSamples()
    {
        foreach (var name in new[] { "current.jsonl", "previous.jsonl" })
        {
            string path = Path.Combine(DiagnosticsLog.Folder, name);
            if (!File.Exists(path))
                continue;
            using var file = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete
            );
            if (file.Length > 5 * 1024 * 1024)
                continue;
            using var input = new StreamReader(file);
            while (input.ReadLine() is string line)
                if (Parse(line) is { } row)
                    yield return row;
        }
    }

    internal static string Describe(SystemIncident item, IEnumerable<IncidentReading> samples)
    {
        // Reject startup samples near event 41, which Windows records on the next boot.
        var row = samples
            .Where(r =>
                r.Time < item.Time
                && (!item.Restart || r.UptimeSeconds is null or > 300)
                && item.Time - r.Time <= TimeSpan.FromMinutes(item.Restart ? 5 : 1)
            )
            .MaxBy(r => r.Time);
        string title = $"{item.Time.LocalDateTime:ddd dd MMM HH:mm:ss}   {item.Description}";
        if (row == null)
            return title + "\nNo nearby earlier sample";
        var parts = new List<string> { $"{(item.Time - row.Time).TotalSeconds:0} s earlier" };
        if (row.Game != null)
            parts.Add(row.Game);
        if (row.GpuC is int c)
            parts.Add($"GPU {c} °C");
        if (row.GpuWatts is int w)
            parts.Add($"{w} W");
        if (row.FreeRamGiB is double ram)
            parts.Add($"{ram:0.0} GiB RAM free");
        if (row.CoolingAlert != null)
            parts.Add(row.CoolingAlert);
        return title + "\n" + string.Join(" · ", parts);
    }

    internal static string Scan(Func<IEnumerable<SystemIncident>> read = null)
    {
        try
        {
            var events = (read ?? Recent)().Take(5).ToArray();
            if (events.Length == 0)
                return "No matching system events in the last seven days.";
            IncidentReading[] rows = [];
            string note = "";
            try
            {
                rows = ReadSamples().ToArray();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                note = "Sensor history unavailable.\n";
            }
            return note + string.Join("\n\n", events.Select(e => Describe(e, rows)));
        }
        catch (Exception e)
            when (e is UnauthorizedAccessException or System.Security.SecurityException)
        {
            return "Windows denied access to the System log. Live monitoring is still available.";
        }
        catch (Exception e)
        {
            System.Diagnostics.Trace.WriteLine(e);
            return "System log unavailable. Retry from Activity.";
        }
    }
}
