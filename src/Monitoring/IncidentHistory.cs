using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace KvoStava;

internal record SystemIncident(
    DateTimeOffset Time,
    string Description,
    bool Restart,
    long? RecordId = null,
    DateTimeOffset? Boot = null
);

internal record IncidentReading(
    DateTimeOffset Time,
    int? GpuC,
    int? GpuWatts,
    string CoolingAlert,
    double? FreeRamGiB,
    string Game,
    long? UptimeSeconds = null,
    int? CpuPercent = null,
    int? GpuPercent = null,
    double? FreeVramGiB = null,
    string AdapterName = null,
    string DriverVersion = null,
    GpuSensors Sensors = null,
    SystemContext SystemContext = null,
    string GpuTemperatureSource = null
);

internal record IncidentEntry(SystemIncident Event, IncidentReading[] Before)
{
    public string Label => $"{Event.Time.LocalDateTime:ddd dd MMM HH:mm:ss} · {Event.Description}";
}

internal record IncidentTimeline(IncidentEntry[] Entries, string Note);

internal record RestartArchive(string Key, DateTimeOffset Time, IncidentReading[] Before);

internal static class IncidentHistory
{
    // Match source and ID together. Event numbers are not unique across providers.
    const string Query =
        "*[System[TimeCreated[timediff(@SystemTime) <= 604800000] and ((Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41) or (Provider[@Name='Display'] and EventID=4101) or (Provider[@Name='Microsoft-Windows-WHEA-Logger'] and (Level=1 or Level=2 or Level=3)) or ((Provider[@Name='nvlddmkm'] or Provider[@Name='amdkmdag'] or Provider[@Name='igfx']) and Level=2))]]";
    const string RestartQuery =
        "*[System[TimeCreated[timediff(@SystemTime) <= 604800000] and Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41]]";
    const string BootQuery =
        "*[System[TimeCreated[timediff(@SystemTime) <= 604800000] and Provider[@Name='Microsoft-Windows-Kernel-General'] and EventID=12]]";

    static IEnumerable<SystemIncident> Recent(string query)
    {
        using var reader = new EventLogReader(
            new EventLogQuery("System", PathType.LogName, query) { ReverseDirection = true }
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
                record.ProviderName == "Microsoft-Windows-Kernel-Power",
                record.RecordId
            );
        }
    }

    static string Marker => Path.Combine(LocalData.Root, "reviewed-restart.txt");
    static string Archive => Path.Combine(DiagnosticsLog.Folder, "last-restart.json");

    internal static string Key(SystemIncident item) =>
        FormattableString.Invariant($"{item.RecordId}/{item.Time.UtcTicks}");

    internal static bool NeedsReview(SystemIncident item, string marker) =>
        item is { Restart: true } && !string.Equals(marker, Key(item), StringComparison.Ordinal);

    internal static SystemIncident PendingRestart()
    {
        try
        {
            var item = Recent(RestartQuery).FirstOrDefault();
            if (!NeedsReview(item, File.Exists(Marker) ? File.ReadAllText(Marker) : null))
                return null;
            if (DiagnosticsLog.Enabled)
                PreserveRestart(item);
            return item;
        }
        catch (Exception e)
            when (e
                    is IOException
                        or EventLogException
                        or UnauthorizedAccessException
                        or System.Security.SecurityException
            )
        {
            System.Diagnostics.Trace.WriteLine(e);
            return null;
        }
    }

    static void PreserveRestart(SystemIncident item)
    {
        try
        {
            if (ReadArchivedRestart() is { } saved && saved.Key == Key(item))
                return;
            var boot = FindBoot(item.Time, ReadBoots());
            var rows = Before(item with { Boot = boot }, ReadSamples());
            if (rows.Length == 0)
                return;
            var copy = new RestartArchive(
                Key(item),
                item.Time,
                rows.Select(row => row with { Game = null }).ToArray()
            );
            Directory.CreateDirectory(DiagnosticsLog.Folder);
            File.WriteAllText(Archive + ".tmp", JsonSerializer.Serialize(copy));
            File.Move(Archive + ".tmp", Archive, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            System.Diagnostics.Trace.WriteLine(e);
        }
    }

    static RestartArchive ReadArchivedRestart()
    {
        try
        {
            var file = new FileInfo(Archive);
            if (!file.Exists || file.Length > 512 * 1024)
                return null;
            var saved = JsonSerializer.Deserialize<RestartArchive>(File.ReadAllText(file.FullName));
            return
                saved is { Before.Length: > 0 and <= 300 }
                && saved.Time <= DateTimeOffset.UtcNow
                && DateTimeOffset.UtcNow - saved.Time <= TimeSpan.FromDays(7)
                ? saved
                : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            System.Diagnostics.Trace.WriteLine(e);
            return null;
        }
    }

    internal static void Acknowledge(SystemIncident item)
    {
        Directory.CreateDirectory(LocalData.Root);
        File.WriteAllText(Marker + ".tmp", Key(item));
        File.Move(Marker + ".tmp", Marker, true);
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

    internal static IEnumerable<IncidentReading> ReadSamples()
    {
        foreach (var name in new[] { "current.jsonl", "previous.jsonl" })
        {
            string path = Path.Combine(DiagnosticsLog.Folder, name);
            if (!File.Exists(path))
                continue;
            FileStream file;
            try
            {
                file = new FileStream(
                    path,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete
                );
            }
            catch (FileNotFoundException)
            {
                continue;
            }
            using var input = new StreamReader(file);
            if (file.Length > 5 * 1024 * 1024)
                continue;
            while (input.ReadLine() is string line)
                if (Parse(line) is { } row)
                    yield return row;
        }
    }

    internal static IncidentReading[] Before(
        SystemIncident item,
        IEnumerable<IncidentReading> samples
    )
    {
        // Event 41 represents the next boot. A startup marker lets us reject new-boot
        // samples without rejecting a previous session that had itself just started.
        var anchor = item.Restart ? item.Boot ?? item.Time : item.Time;
        var horizon = TimeSpan.FromMinutes(item.Restart ? 5 : 1);
        return samples
            .Where(r =>
                r != null
                && r.Time < anchor
                && anchor - r.Time <= horizon
                && (!item.Restart || item.Boot != null || r.UptimeSeconds is null or > 300)
            )
            .OrderByDescending(r => r.Time)
            .Take(300)
            .ToArray();
    }

    internal static string Describe(SystemIncident item, IEnumerable<IncidentReading> samples)
    {
        var nearby = Before(item, samples);
        var row = nearby.FirstOrDefault();
        string title = $"{item.Time.LocalDateTime:ddd dd MMM HH:mm:ss}   {item.Description}";
        if (row == null)
            return title + "\nNo nearby earlier sample";
        var parts = new List<string> { $"{(item.Time - row.Time).TotalSeconds:0} s earlier" };
        // Keep this view safe to export. Free-form log fields can contain local paths.
        if (row.GpuC is int c)
            parts.Add($"GPU {c} °C");
        if (row.GpuWatts is int w)
            parts.Add($"{w} W");
        if (row.FreeRamGiB is double ram)
            parts.Add($"{ram:0.0} GiB RAM free");
        if (row.CoolingAlert != null)
            parts.Add("Cooling warning");
        if (nearby.Length > 1)
        {
            parts.Add(
                $"{nearby.Length} samples over {(row.Time - nearby[^1].Time).TotalSeconds:0} s"
            );
            if (nearby.Max(r => r.GpuC) is int peak)
                parts.Add($"Peak GPU {peak} °C");
        }
        return title + "\n" + string.Join(" · ", parts);
    }

    internal static IncidentTimeline Timeline()
    {
        try
        {
            var events = Recent(Query).Take(30).ToList();
            if (events.Count == 0)
                return new([], "No matching system events in the last seven days.");
            if (
                !events.Any(item => item.Restart)
                && Recent(RestartQuery).FirstOrDefault() is { } restart
            )
                events.Add(restart);
            var boots = ReadBoots();
            var archived = ReadArchivedRestart();
            IncidentReading[] rows = [];
            string note = null;
            try
            {
                rows = ReadSamples().ToArray();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                note = "Local sensor history unavailable.";
            }
            return new(
                events
                    .Select(e =>
                    {
                        if (e.Restart)
                            e = e with { Boot = FindBoot(e.Time, boots) };
                        var samples =
                            archived?.Key == Key(e)
                                ? rows.Concat(archived.Before)
                                    .Where(row => row != null)
                                    .DistinctBy(row => row.Time)
                                : rows;
                        return new IncidentEntry(e, Before(e, samples));
                    })
                    .ToArray(),
                note
            );
        }
        catch (Exception e)
            when (e is UnauthorizedAccessException or System.Security.SecurityException)
        {
            return new([], "Windows denied access to the System log.");
        }
        catch (Exception e) when (e is EventLogException or InvalidOperationException)
        {
            System.Diagnostics.Trace.WriteLine(e);
            return new([], "System log unavailable. Refresh to retry.");
        }
    }

    static DateTimeOffset[] ReadBoots()
    {
        try
        {
            return Recent(BootQuery).Take(100).Select(e => e.Time).ToArray();
        }
        catch (Exception e)
            when (e
                    is EventLogException
                        or UnauthorizedAccessException
                        or System.Security.SecurityException
            )
        {
            System.Diagnostics.Trace.WriteLine(e);
            return [];
        }
    }

    internal static DateTimeOffset? FindBoot(
        DateTimeOffset item,
        IEnumerable<DateTimeOffset> boots
    ) =>
        boots
            .Where(boot => item - boot >= TimeSpan.Zero && item - boot <= TimeSpan.FromMinutes(3))
            .Select(boot => (DateTimeOffset?)boot)
            .Max();

    internal static string Scan(Func<IEnumerable<SystemIncident>> read = null)
    {
        if (read == null)
        {
            var timeline = Timeline();
            if (timeline.Entries.Length == 0)
                return timeline.Note;
            string note = timeline.Note == null ? "" : timeline.Note + "\n";
            return note
                + string.Join(
                    "\n\n",
                    timeline.Entries.Take(5).Select(entry => Describe(entry.Event, entry.Before))
                );
        }
        try
        {
            var events = read().Take(5).ToArray();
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
            return "System log unavailable. Retry from Health.";
        }
    }
}
