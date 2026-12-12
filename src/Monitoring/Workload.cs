using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace KvoStava;

internal sealed class Workload
{
    public Ranking[] Top =
    [
        new("Sampling GPU…", []),
        new("Sampling CPU…", []),
        new("Sampling VRAM…", []),
    ];
    public int Peak = -1,
        Hot,
        BackgroundCPU,
        BackgroundGPU = -1;
    public ProcessSnapshot Processes = new([], []);
    public static volatile Workload Latest = new Workload();
    static volatile bool pending;
    static Dictionary<int, (string Name, double Time)> times = new();
    static Dictionary<string, CounterSample> counters = new Dictionary<string, CounterSample>();
    static long when;
    static int streak;

    public static void Queue(string[] games)
    {
        if (pending)
            return;
        pending = true;
        Task.Run(() =>
        {
            try
            {
                Latest = Read(games);
            }
            catch (Exception error)
            {
                Latest = new Workload
                {
                    Top = Enumerable.Repeat(Ranking.Failed(error), 3).ToArray(),
                };
                System.Diagnostics.Trace.WriteLine(error.Message);
            }
            finally
            {
                pending = false;
            }
        });
    }

    static InstanceDataCollection Get(string group, string counter)
    {
        return new PerformanceCounterCategory(group).ReadCategory()[counter];
    }

    static Workload Read(string[] games)
    {
        var result = new Workload();
        var names = new Dictionary<int, string>();
        var load = new Dictionary<int, double>();
        var ram = new Dictionary<int, double>();
        var gpu = new Dictionary<int, double>();
        var next = new Dictionary<string, CounterSample>();
        var cpuStatus = ReadProcesses(names, load, ram);
        ReadCores(result, next);
        var gpuStatus = ReadEngines(gpu, next);
        var vramStatus = ReadVideoMemory(out var vram);
        counters = next;
        result.Processes = ProcessSnapshot.Create(names, load, gpu, vram, ram, games);
        var groups = result.Processes.Groups;
        result.Top =
        [
            Ranking.Build(groups, g => g.Gpu, gpuStatus),
            Ranking.Build(groups, g => g.Cpu, cpuStatus),
            Ranking.Build(groups, g => g.Vram, vramStatus),
        ];
        var background = result.Processes.Background;
        result.BackgroundCPU = (int)Math.Round(background.Max(g => g.Cpu) ?? 0);
        result.BackgroundGPU =
            gpu.Count == 0 ? -1 : (int)Math.Round(background.Max(g => g.Gpu) ?? 0);
        return result;
    }

    static string ReadProcesses(
        Dictionary<int, string> names,
        Dictionary<int, double> load,
        Dictionary<int, double> ram
    )
    {
        var current = new Dictionary<int, (string, double)>();
        string cpuStatus;
        long now = Stopwatch.GetTimestamp();
        double dt = (now - when) / (double)Stopwatch.Frequency;
        when = now;
        bool warm = times.Count > 0 && dt > .1 && dt < 18;
        try
        {
            foreach (var proc in Process.GetProcesses())
                using (proc)
                {
                    try
                    {
                        int id = proc.Id;
                        if (id == 0)
                            continue;
                        string name = proc.ProcessName;
                        names[id] = name;
                        ram[id] = proc.WorkingSet64 / 1048576d;
                        double val = proc.TotalProcessorTime.TotalSeconds;
                        current[id] = (name, val);
                        if (warm && times.TryGetValue(id, out var old) && old.Name == name)
                            load[id] = Math.Clamp(
                                (val - old.Time) * 100 / (dt * Environment.ProcessorCount),
                                0,
                                100
                            );
                    }
                    catch (Exception e)
                        when (e
                                is InvalidOperationException
                                    or System.ComponentModel.Win32Exception
                                    or UnauthorizedAccessException
                                    or System.Security.SecurityException
                                    or NotSupportedException
                        )
                    {
                        // Protected processes and processes exiting mid-sample are expected.
                    }
                }
            cpuStatus =
                current.Count == 0 ? "No readable processes"
                : warm ? "Idle"
                : "Sampling CPU…";
        }
        catch (Exception e)
        {
            cpuStatus = Ranking.Failed(e).Status;
            load.Clear();
        }
        times = current;

        return cpuStatus;
    }

    static void ReadCores(Workload result, Dictionary<string, CounterSample> next)
    {
        try
        {
            var cores = Get("Processor", "% Processor Time");
            int count = 0;
            foreach (string key in cores.Keys)
            {
                if (key.StartsWith("_"))
                    continue;
                CounterSample prev;
                var cur = cores[key].Sample;
                next[key] = cur;
                if (!counters.TryGetValue(key, out prev))
                    continue;
                int pct = Math.Max(0, Math.Min(100, (int)CounterSample.Calculate(prev, cur)));
                result.Peak = Math.Max(result.Peak, pct);
                if (pct >= 92)
                    count++;
            }
            streak = count > 0 ? streak + 1 : 0;
            result.Hot = streak >= 3 ? count : 0;
        }
        catch (Exception error)
        {
            System.Diagnostics.Trace.WriteLine(error.Message);
        }
    }

    static string ReadEngines(Dictionary<int, double> gpu, Dictionary<string, CounterSample> next)
    {
        string gpuStatus;
        try
        {
            var engines = Get("GPU Engine", "Utilization Percentage");

            foreach (string key in engines.Keys)
            {
                if (!key.StartsWith("pid_"))
                    continue;
                int split = key.IndexOf('_', 4),
                    id;
                if (split < 0 || !int.TryParse(key.Substring(4, split - 4), out id) || id <= 0)
                    continue;

                var cur = engines[key].Sample;
                next[key] = cur;
                CounterSample prev;
                if (!counters.TryGetValue(key, out prev))
                    continue;
                double pct = Math.Min(100, Math.Max(0, CounterSample.Calculate(prev, cur)));
                // Engines can run concurrently. Report each process's busiest engine.
                if (!double.IsFinite(pct))
                    continue;
                gpu[id] = Math.Max(gpu.GetValueOrDefault(id), pct);
            }
            gpuStatus =
                engines.Count == 0 ? "No GPU counters"
                : gpu.Count == 0 ? "Sampling GPU…"
                : "Idle";
        }
        catch (Exception error)
        {
            gpuStatus = Ranking.Failed(error).Status;
            gpu.Clear();
            System.Diagnostics.Trace.WriteLine(error.Message);
        }

        return gpuStatus;
    }

    static string ReadVideoMemory(out Dictionary<int, double> vram)
    {
        string vramStatus = "No allocations";
        vram = new();
        try
        {
            var usage = Get("GPU Process Memory", "Dedicated Usage");
            var byProcess = new Dictionary<int, long>();
            foreach (string key in usage.Keys)
            {
                var parts = key.Split('_');
                if (parts.Length < 2 || !int.TryParse(parts[1], out int id))
                    continue;
                byProcess[id] = byProcess.GetValueOrDefault(id) + usage[key].RawValue;
            }
            byProcess.Remove(0);
            vram = byProcess.ToDictionary(x => x.Key, x => x.Value / 1048576d);
        }
        catch (Exception e)
        {
            vramStatus = Ranking.Failed(e).Status;
        }

        return vramStatus;
    }
}
