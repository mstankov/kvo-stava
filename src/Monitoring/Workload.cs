using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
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
    internal VideoAdapter Adapter;
    internal int AdapterCount;
    internal int NvidiaAdapterCount;
    internal double? AdapterGpu;
    internal double? AdapterFree;
    internal bool GameAdapter;
    internal DateTime ReadAt;
    internal SystemContext SystemContext = new();
    internal string PeakProcessor;
    internal GpuEngineReading[] EngineReadings = [];
    internal CommitReading? Commit;
    string[] observedGames = [];
    public static volatile Workload Latest = new Workload();
    static int pending;
    static Dictionary<int, (string Name, double Time, long Start)> times = new();
    static Dictionary<int, (string Name, double Time, long Start)> previousTimes = new();
    static readonly List<ProcessMetrics> processRows = new();
    static Dictionary<string, CounterSample> counters = new Dictionary<string, CounterSample>();
    static Dictionary<string, CounterSample> previousCounters = new();
    static long when;
    static long engineTick;
    static int streak;
    static DateTime nextDiscovery;
    static VideoAdapter[] adapters = [];

    public static void Queue(string[] games)
    {
        if (Interlocked.Exchange(ref pending, 1) != 0)
            return;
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
                Volatile.Write(ref pending, 0);
            }
        });
    }

    internal static InstanceDataCollection Get(string group, string counter)
    {
        return new PerformanceCounterCategory(group).ReadCategory()[counter]
            ?? throw new InvalidOperationException(
                $"Windows counter unavailable ({group} / {counter})."
            );
    }

    static Workload Read(string[] games)
    {
        var result = new Workload();
        var names = new Dictionary<int, string>();
        var load = new Dictionary<int, double>();
        var ram = new Dictionary<int, double>();
        var gpu = new Dictionary<int, double>();
        var next = previousCounters;
        next.Clear();
        var cpuStatus = ReadProcesses(names, load, ram);
        ReadCores(result, next);
        var gpuStatus = ReadEngines(result, gpu, names, games, next);
        var vramStatus = ReadVideoMemory(result.Adapter, out var vram);
        result.AdapterFree = ReadAdapterMemory(result.Adapter);
        result.SystemContext = SystemContext.ReadActivity();
        result.Commit = CommitReading.Read();
        previousCounters = counters;
        counters = next;
        result.Processes = ProcessSnapshot.Create(names, load, gpu, vram, ram, games, times);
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
        result.ReadAt = DateTime.UtcNow;
        return result;
    }

    static string ReadProcesses(
        Dictionary<int, string> names,
        Dictionary<int, double> load,
        Dictionary<int, double> ram
    )
    {
        var current = previousTimes;
        current.Clear();
        string cpuStatus;
        long now = Stopwatch.GetTimestamp();
        double dt = (now - when) / (double)Stopwatch.Frequency;
        when = now;
        bool warm = times.Count > 0 && dt > .1 && dt < 18;
        double scale = warm ? 100 / (dt * Environment.ProcessorCount) : 0;
        try
        {
            if (WindowsProcessMetrics.TryRead(processRows))
            {
                foreach (var sample in processRows)
                {
                    names[sample.Id] = sample.Name;
                    ram[sample.Id] = sample.WorkingSet / 1048576d;
                    double cpuTime = sample.CpuTicks / (double)TimeSpan.TicksPerSecond;
                    current[sample.Id] = (sample.Name, cpuTime, sample.StartTicks);
                    if (
                        warm
                        && times.TryGetValue(sample.Id, out var old)
                        && old.Start == sample.StartTicks
                        && old.Name == sample.Name
                        && cpuTime >= old.Time
                    )
                        load[sample.Id] = Math.Clamp((cpuTime - old.Time) * scale, 0, 100);
                }
            }
            else
                ReadProcessesFallback(names, load, ram, current, scale);
            cpuStatus =
                current.Count == 0 ? "No readable processes"
                : warm && load.Count > 0 ? "Idle"
                : "Sampling CPU…";
        }
        catch (Exception e)
        {
            cpuStatus = Ranking.Failed(e).Status;
            load.Clear();
        }
        previousTimes = times;
        times = current;
        return cpuStatus;
    }

    static void ReadProcessesFallback(
        Dictionary<int, string> names,
        Dictionary<int, double> load,
        Dictionary<int, double> ram,
        Dictionary<int, (string Name, double Time, long Start)> current,
        double scale
    )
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
                    current[id] = (name, val, 0);
                    if (
                        scale > 0
                        && times.TryGetValue(id, out var old)
                        && old.Start == 0
                        && old.Name == name
                        && val >= old.Time
                    )
                        load[id] = Math.Clamp((val - old.Time) * scale, 0, 100);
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
                double usage = CounterSample.Calculate(prev, cur);
                if (!double.IsFinite(usage) || cur.TimeStamp100nSec <= prev.TimeStamp100nSec)
                    continue;
                int pct = (int)Math.Clamp(usage, 0, 100);
                if (
                    pct > result.Peak
                    || pct == result.Peak && string.CompareOrdinal(key, result.PeakProcessor) < 0
                )
                {
                    result.Peak = pct;
                    result.PeakProcessor = key;
                }
                if (pct >= 92)
                    count++;
            }
            streak = count > 0 ? streak + 1 : 0;
            result.Hot = streak >= 3 ? count : 0;
        }
        catch (Exception error)
        {
            streak = 0;
            System.Diagnostics.Trace.WriteLine(error.Message);
        }
    }

    static string ReadEngines(
        Workload result,
        Dictionary<int, double> gpu,
        Dictionary<int, string> names,
        string[] games,
        Dictionary<string, CounterSample> next
    )
    {
        if (DateTime.UtcNow >= nextDiscovery)
        {
            adapters = VideoAdapters.Discover();
            nextDiscovery = DateTime.UtcNow.AddSeconds(30);
        }
        result.AdapterCount = adapters.Length;
        result.observedGames = games;
        result.NvidiaAdapterCount = adapters.Count(a => a.VendorId == VideoAdapters.Nvidia);
        var gameLoads = new Dictionary<VideoAdapterId, double>();
        var gameNames = games.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var previous = Latest;
        if (
            previous.GameAdapter
            && previous.Adapter?.Luid is { } known
            && games.SequenceEqual(previous.observedGames, StringComparer.OrdinalIgnoreCase)
            && names.Values.Any(gameNames.Contains)
        )
            gameLoads[known] = .25;
        result.Adapter = VideoAdapters.Select(adapters, gameLoads);
        result.GameAdapter = result.Adapter?.Luid is { } chosen && gameLoads.ContainsKey(chosen);
        long tick = Stopwatch.GetTimestamp();
        bool warm =
            engineTick > 0 && (tick - engineTick) / (double)Stopwatch.Frequency is >= .1 and <= 18;
        engineTick = tick;
        string gpuStatus;
        try
        {
            var engines = Get("GPU Engine", "Utilization Percentage");
            var samples = new List<EngineLoad>();

            foreach (string key in engines.Keys)
            {
                if (
                    !VideoAdapters.TryParseInstance(
                        key,
                        out var adapter,
                        out int node,
                        out int pid,
                        out int engine
                    )
                    || pid < 0
                    || engine < 0
                )
                    continue;

                var cur = engines[key].Sample;
                next[key] = cur;
                CounterSample prev;
                if (!warm || !counters.TryGetValue(key, out prev))
                    continue;
                if (cur.RawValue < prev.RawValue || cur.TimeStamp100nSec <= prev.TimeStamp100nSec)
                    continue;
                double pct = CounterSample.Calculate(prev, cur);
                if (double.IsFinite(pct) && pct >= 0)
                    samples.Add(
                        new EngineLoad(
                            adapter,
                            node,
                            engine,
                            pid,
                            Math.Min(100, pct),
                            GpuEngineReading.ReadKind(key)
                        )
                    );
            }
            if (games.Length > 0)
            {
                var active = samples
                    .Where(e =>
                        e.Percent >= 0.5
                        && names.TryGetValue(e.Pid, out var name)
                        && gameNames.Contains(name)
                    )
                    .GroupBy(e => e.Adapter);
                foreach (var group in active)
                    gameLoads[group.Key] = BusiestEngine(group) ?? 0;
                result.Adapter = VideoAdapters.Select(adapters, gameLoads);
                result.GameAdapter = result.Adapter?.Luid is { } id && gameLoads.ContainsKey(id);
            }
            var selected = samples.Where(e => result.Adapter?.Luid == e.Adapter).ToArray();
            result.AdapterGpu = BusiestEngine(selected);
            result.EngineReadings = GpuEngineReading.Summarize(selected);
            foreach (var e in selected.Where(e => e.Pid > 0))
                gpu[e.Pid] = Math.Max(gpu.GetValueOrDefault(e.Pid), e.Percent);
            gpuStatus =
                engines.Count == 0 ? "No GPU counters"
                : result.AdapterGpu == null ? "GPU engines awaiting samples"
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

    internal readonly record struct EngineLoad(
        VideoAdapterId Adapter,
        int Node,
        int Engine,
        int Pid,
        double Percent,
        string Kind = null
    );

    internal static double? BusiestEngine(IEnumerable<EngineLoad> samples) =>
        samples
            .GroupBy(e => (e.Adapter, e.Node, e.Engine))
            .Select(g => (double?)Math.Min(100, g.Sum(e => e.Percent)))
            .Max();

    static double? ReadAdapterMemory(VideoAdapter adapter)
    {
        if (adapter is not { Integrated: false, Luid: { } luid, DedicatedBytes: > 0 })
            return null;
        try
        {
            var usage = Get("GPU Adapter Memory", "Dedicated Usage");
            var values = new List<long>();
            foreach (string key in usage.Keys)
                if (
                    VideoAdapters.TryParseInstance(key, out var id, out _, out int pid, out _)
                    && id == luid
                    && pid == -1
                )
                    values.Add(usage[key].RawValue);
            // DXGI capacity describes a logical adapter, so individual nodes cannot be subtracted from it.
            return VideoAdapters.Headroom(adapter, values.Count == 1 ? values[0] : null);
        }
        catch (Exception e)
        {
            System.Diagnostics.Trace.WriteLine(e.Message);
            return null;
        }
    }

    static string ReadVideoMemory(VideoAdapter adapter, out Dictionary<int, double> vram)
    {
        string vramStatus = "No allocations";
        vram = new();
        if (adapter is not { Luid: { } luid, Integrated: false })
            return "Dedicated process memory unavailable";
        try
        {
            var usage = Get("GPU Process Memory", "Dedicated Usage");
            var byProcess = new Dictionary<int, long>();
            foreach (string key in usage.Keys)
            {
                if (
                    !VideoAdapters.TryParseInstance(key, out var instance, out _, out int id, out _)
                    || instance != luid
                    || id <= 0
                    || usage[key].RawValue < 0
                )
                    continue;
                byProcess[id] = byProcess.GetValueOrDefault(id) + usage[key].RawValue;
            }
            vram = byProcess.ToDictionary(x => x.Key, x => x.Value / 1048576d);
        }
        catch (Exception e)
        {
            vramStatus = Ranking.Failed(e).Status;
        }

        return vramStatus;
    }
}
