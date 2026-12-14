using System;
using System.Collections.Generic;
using System.Linq;

namespace KvoStava;

internal record ProcessReading(
    string Name,
    int Pid,
    double? Cpu,
    double? Gpu,
    double? Vram,
    double? Ram
)
{
    internal long StartTicks { get; init; }
    public bool MissingCpu => Cpu == null;
    public bool MissingGpu => Gpu == null;
    public bool MissingRam => Ram == null;
    public bool MissingVram => Vram == null;

    public string Initial => string.IsNullOrEmpty(Name) ? "?" : Name[..1].ToUpperInvariant();
    public string Details => $"{Name}   ·   PID {Pid}\n{Describe(Cpu, Gpu, Vram, Ram)}";

    internal static string Describe(double? cpu, double? gpu, double? vram, double? ram)
    {
        static string Pct(double? n) => n == null ? "—" : $"{n:0.0}%";
        static string Memory(double? n) => n == null ? "—" : $"{n:N0} MiB";
        return $"CPU  {Pct(cpu)}     GPU  {Pct(gpu)}\nVRAM  {Memory(vram)}     RAM  {Memory(ram)}";
    }
}

internal sealed class AppGroup
{
    public string Name { get; }
    public int Pid => Members[0].Pid;
    public ProcessReading[] Members { get; }
    public double? Cpu { get; }
    public double? Gpu { get; }
    public double? Ram { get; }
    public double? Vram { get; }
    public string Label =>
        Name.ToLowerInvariant() switch
        {
            "node" => "Node.js",
            "chrome" => "Chrome",
            "unity" => "Unity",
            "blender" => "Blender",
            "msedge" => "Edge",
            "firefox" => "Firefox",
            "code" => "VS Code",
            "unityshadercompiler" => "Unity shaders",
            _ => Name,
        };
    public string Summary => Members.Length > 1 ? $"{Label} ×{Members.Length}" : Label;

    public AppGroup(IEnumerable<ProcessReading> members)
    {
        Members = members.OrderBy(r => r.Pid).ToArray();
        Name = Members[0].Name;
        double? Total(Func<ProcessReading, double?> selector) =>
            Members.Any(p => selector(p).HasValue) ? Members.Sum(selector) : null;
        Cpu = Total(p => p.Cpu) is double cpu ? Math.Min(cpu, 100) : null;
        // A peak across workers avoids summing simultaneous GPU engines across adapters.
        Gpu = Members.Max(p => p.Gpu);
        Ram = Total(p => p.Ram);
        Vram = Total(p => p.Vram);
    }

    public string Details =>
        $"{Summary}   ·   PID {string.Join(", ", Members.Take(5).Select(p => p.Pid))}{(Members.Length > 5 ? "…" : "")}\n{ProcessReading.Describe(Cpu, Gpu, Vram, Ram)}"
        + (
            Members.Length > 1
                ? "\nGPU shows the busiest worker. View all for individual readings."
                : ""
        );
}

internal record Consumer(AppGroup App, double Usage);

internal record Ranking(string Status, Consumer[] Rows)
{
    public static Ranking Build(
        IEnumerable<AppGroup> groups,
        Func<AppGroup, double?> metric,
        string empty
    ) =>
        new(
            empty,
            groups
                .Select(g => (App: g, Usage: metric(g) ?? 0))
                .Where(x => x.Usage >= .05 && double.IsFinite(x.Usage))
                .OrderByDescending(x => x.Usage)
                .ThenBy(x => x.App.Pid)
                .Take(3)
                .Select(x => new Consumer(x.App, x.Usage))
                .ToArray()
        );

    public static Ranking Failed(Exception error) =>
        new(
            error
                is UnauthorizedAccessException
                    or System.Security.SecurityException
                    or System.ComponentModel.Win32Exception { NativeErrorCode: 5 }
                ? "Access denied"
                : "Counters unavailable",
            []
        );
}

internal sealed class ProcessSnapshot
{
    public ProcessReading[] Rows { get; }
    public AppGroup[] Groups { get; }
    public AppGroup[] Background { get; }

    internal DateTime Time { get; }

    public ProcessSnapshot(ProcessReading[] rows, string[] gameNames, DateTime? time = null)
    {
        Time = time ?? DateTime.UtcNow;
        Rows = rows;
        Groups = rows.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new AppGroup(g))
            .ToArray();
        var excluded = new HashSet<string>(gameNames, StringComparer.OrdinalIgnoreCase)
        {
            "KvoStava",
            "WhatNow",
            "dwm",
            "System",
            "svchost",
            "csrss",
            "Memory Compression",
            "Registry",
            "Idle",
            "System Idle Process",
        };
        Background = Groups
            .Where(g =>
                !excluded.Contains(g.Name) && !g.Name.StartsWith("PID ", StringComparison.Ordinal)
            )
            .Where(g => g.Cpu >= .5 || g.Gpu >= .5 || g.Ram >= 256 || g.Vram >= 256)
            .OrderByDescending(g => Math.Max(g.Cpu ?? 0, g.Gpu ?? 0))
            .ThenByDescending(g => g.Ram)
            .ThenBy(g => g.Name)
            .ToArray();
    }

    public string Summary(int limit) =>
        Background.Length == 0
            ? Rows.Length == 0
                ? "Sampling apps…"
                : "Light background load"
            : string.Join("   ·   ", Background.Take(limit).Select(g => g.Summary));

    public static ProcessSnapshot Create(
        Dictionary<int, string> names,
        Dictionary<int, double> cpu,
        Dictionary<int, double> gpu,
        Dictionary<int, double> vram,
        Dictionary<int, double> ram,
        string[] games,
        IReadOnlyDictionary<int, (string Name, double Time, long Start)> identities = null
    )
    {
        static double? Value(Dictionary<int, double> source, int pid) =>
            source.TryGetValue(pid, out double value) && double.IsFinite(value) ? value : null;
        var rows = names
            .Keys.Union(cpu.Keys)
            .Union(gpu.Keys)
            .Union(vram.Keys)
            .Select(id => new ProcessReading(
                names.TryGetValue(id, out string name) ? name : $"PID {id}",
                id,
                Value(cpu, id),
                Value(gpu, id),
                Value(vram, id),
                Value(ram, id)
            )
            {
                StartTicks =
                    identities != null && identities.TryGetValue(id, out var identity)
                        ? identity.Start
                        : 0,
            })
            .ToArray();
        return new ProcessSnapshot(rows, games);
    }
}
