using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace KvoStava;

partial class Meter
{
    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetTemperature(IntPtr h, uint sensor, out uint temp);

    public int Temp;
    public Workload Detail = new Workload();
}

internal record Consumer(string Name, int Pid, double Usage);

internal record Ranking(string Status, Consumer[] Rows)
{
    public static Ranking Build(
        Dictionary<int, string> names,
        Dictionary<int, double> values,
        string empty = "Idle"
    ) =>
        new(
            empty,
            values
                .Where(p => p.Value >= .05 && double.IsFinite(p.Value))
                .OrderByDescending(p => p.Value)
                .ThenBy(p => p.Key)
                .Take(3)
                .Select(p => new Consumer(
                    names.GetValueOrDefault(p.Key, "PID " + p.Key),
                    p.Key,
                    p.Value
                ))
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

class Workload
{
    public Ranking[] Top =
    [
        new("Sampling GPU…", []),
        new("Sampling CPU…", []),
        new("Sampling VRAM…", []),
    ];
    public int Peak = -1,
        Hot,
        CreativeCPU,
        CreativeGPU = -1;
    public string Main = "Idle";
    public string Consumers = "Waiting for video memory counters…";
    public static volatile Workload Latest = new Workload();
    static volatile bool pending;
    static Dictionary<int, (string Name, double Time)> times = new();
    static Dictionary<string, CounterSample> counters = new Dictionary<string, CounterSample>();
    static long when;
    static int streak;

    public static void Queue()
    {
        if (pending)
            return;
        pending = true;
        Task.Run(() =>
        {
            try
            {
                Latest = Read();
            }
            catch (Exception error)
            {
                Latest = new Workload
                {
                    Top = Enumerable.Repeat(Ranking.Failed(error), 3).ToArray(),
                    Consumers = "Counters unavailable",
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

    public static Workload Read()
    {
        var result = new Workload();
        var current = new Dictionary<int, (string, double)>();
        var names = new Dictionary<int, string>();
        var load = new Dictionary<int, double>();
        var cpu = new Dictionary<string, double>();
        var apps = new Dictionary<int, string>();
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
                        double val = proc.TotalProcessorTime.TotalSeconds;
                        current[id] = (name, val);
                        if (warm && times.TryGetValue(id, out var old) && old.Name == name)
                            load[id] = Math.Clamp(
                                (val - old.Time) * 100 / (dt * Environment.ProcessorCount),
                                0,
                                100
                            );
                        if (
                            name
                            is not (
                                "blender"
                                or "Unity"
                                or "UnityShaderCompiler"
                                or "UnrealEditor"
                                or "devenv"
                            )
                        )
                            continue;
                        if (
                            name == "Unity"
                            && !proc.MainModule.FileName.EndsWith(
                                @"\Editor\Unity.exe",
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                            continue;
                        apps[id] = name;
                        cpu[name] = cpu.GetValueOrDefault(name) + load.GetValueOrDefault(id);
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
            result.Top[1] = Ranking.Build(
                names,
                load,
                current.Count == 0 ? "No readable processes"
                    : warm ? "Idle"
                    : "Sampling CPU…"
            );
        }
        catch (Exception e)
        {
            result.Top[1] = Ranking.Failed(e);
        }
        times = current;
        result.CreativeCPU = Math.Min(100, (int)Math.Round(cpu.Values.Sum()));
        var next = new Dictionary<string, CounterSample>();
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
        try
        {
            var engines = Get("GPU Engine", "Utilization Percentage");
            var totals = new Dictionary<string, double>();
            var gpu = new Dictionary<int, double>();
            foreach (string key in engines.Keys)
            {
                if (!key.StartsWith("pid_"))
                    continue;
                int split = key.IndexOf('_', 4),
                    id;
                if (split < 0 || !int.TryParse(key.Substring(4, split - 4), out id) || id <= 0)
                    continue;
                string suffix = key.Substring(split).ToLowerInvariant();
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
                if (
                    !apps.ContainsKey(id)
                    || !(
                        suffix.Contains("3d")
                        || suffix.Contains("compute")
                        || suffix.Contains("cuda")
                    )
                )
                    continue;
                totals[suffix] = (totals.ContainsKey(suffix) ? totals[suffix] : 0) + pct;
                string label = apps[id];
                cpu[label] = (cpu.ContainsKey(label) ? cpu[label] : 0) + pct;
            }
            result.Top[0] = Ranking.Build(
                names,
                gpu,
                engines.Count == 0 ? "No GPU counters"
                    : gpu.Count == 0 ? "Sampling GPU…"
                    : "Idle"
            );
            result.CreativeGPU =
                totals.Count == 0 ? 0 : Math.Min(100, (int)Math.Round(totals.Values.Max()));
        }
        catch (Exception error)
        {
            result.Top[0] = Ranking.Failed(error);
            System.Diagnostics.Trace.WriteLine(error.Message);
        }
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
            result.Top[2] = Ranking.Build(
                names,
                byProcess.ToDictionary(x => x.Key, x => x.Value / 1048576d),
                "No allocations"
            );
            var rows = new List<string>();
            foreach (
                var entry in byProcess
                    .OrderByDescending(x => x.Value)
                    .Where(x => x.Value > 1048576)
                    .Take(6)
            )
            {
                string label = names.GetValueOrDefault(entry.Key, "PID " + entry.Key);
                rows.Add($"{label, -22} {entry.Value / 1048576, 6} MiB");
            }
            result.Consumers =
                rows.Count == 0
                    ? "No dedicated allocations reported"
                    : "Dedicated video memory · all adapters\n" + string.Join("\n", rows);
        }
        catch (Exception e)
        {
            result.Top[2] = Ranking.Failed(e);
            result.Consumers = "Per-app GPU counters unavailable";
        }
        counters = next;
        if (cpu.Count > 0 && cpu.Values.Max() > 1)
            result.Main = cpu.OrderByDescending(x => x.Value).First().Key;
        return result;
    }
}

class Timing
{
    public bool Reliable;
    public double Median;
    public double Fps,
        Low,
        P99,
        Average,
        Stutters,
        Seconds;
    public int Frames;
    public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static Timing Parse(string path, int pid)
    {
        var streams = new Dictionary<string, Dictionary<long, double>>();
        foreach (var row in File.ReadLines(path))
        {
            var a = row.Split(',');
            int id;
            long time;
            double ms;
            if (
                a.Length < 5
                || !int.TryParse(a[0], out id)
                || id != pid
                || !long.TryParse(a[2], out time)
                || !double.TryParse(a[3], NumberStyles.Float, Inv, out ms)
                || !(ms > 0 && ms < 60000)
            )
                continue;
            if (!streams.ContainsKey(a[1]))
                streams[a[1]] = new Dictionary<long, double>();
            streams[a[1]][time] = ms;
        }
        if (streams.Count == 0)
            return null;
        var chain = streams.Values.OrderByDescending(v => v.Count).First();
        if (chain.Count < 100)
            return null;
        return Analyze(chain);
    }

    public static Timing Analyze(Dictionary<long, double> chain)
    {
        if (chain.Count < 100)
            return null;
        var sorted = chain.Values.OrderBy(v => v).ToArray();
        double duration = (chain.Keys.Max() - chain.Keys.Min()) / (double)Stopwatch.Frequency;
        if (
            duration < 5
            || duration > 14
            || Math.Abs(sorted.Sum() / 1000 - duration) > duration * .18
        )
            return null;
        int n = sorted.Length;
        double avg = sorted.Average();
        double med = sorted[n / 2];
        bool clean =
            sorted[n - 1] < Math.Max(80, med * 5) && sorted.Count(v => v > med * 2.7) < n * .01;
        return new Timing
        {
            Reliable = clean,
            Median = 1000 / med,
            Frames = n,
            Fps = 1000 / avg,
            Average = avg,
            Seconds = duration,
            P99 = sorted[(int)Math.Ceiling(n * .99) - 1],
            Low = 1000 / sorted.Skip(n - (int)Math.Ceiling(n * .01)).Average(),
            Stutters = sorted.Count(v => v > Math.Max(25, 2 * sorted[n / 2])) * 100.0 / n,
        };
    }

    public string Line()
    {
        if (!Reliable)
            return "Timing gaps · median interval " + (1000 / Median).ToString("0.0") + " ms";
        return string.Format(
            Inv,
            "{0:0.0} FPS  ·  1% low {1:0.0}  ·  P99 {2:0.0} ms",
            Fps,
            Low,
            P99
        );
    }

    public static readonly string Client = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        @"NVIDIA Corporation\FrameViewSDK\SDK\FvSDKTestClient_Public.exe"
    );

    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr w, out int pid);

    public static int Foreground()
    {
        int id;
        GetWindowThreadProcessId(GetForegroundWindow(), out id);
        return id;
    }

    public static Timing Capture(int pid, bool requireFocus)
    {
        if (PresentMon.Enabled)
            return PresentMon.Capture(pid);
        if (!File.Exists(Client))
            throw new IOException("FrameView SDK unavailable");
        string dir = Directory
            .CreateDirectory(
                Path.Combine(Path.GetTempPath(), "KvoStavaFrames-" + Guid.NewGuid().ToString("N"))
            )
            .FullName;
        bool focus = true;
        try
        {
            using (
                var p = Process.Start(
                    new ProcessStartInfo(Client, "--test_case 6")
                    {
                        WorkingDirectory = dir,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                    }
                )
            )
            {
                var t = Stopwatch.StartNew();
                while (!p.WaitForExit(200))
                {
                    if (requireFocus && Foreground() != pid)
                        focus = false;
                    if (t.Elapsed.TotalSeconds > 35)
                    {
                        p.Kill();
                        p.WaitForExit(3000);
                        throw new IOException("FrameView timed out");
                    }
                }
                if (!focus)
                    throw new IOException("Focus changed · sample discarded");
                if (p.ExitCode != 0)
                    throw new IOException("FrameView unavailable");
            }
            var file = Directory.GetFiles(dir, "FvSDKPerFrameStreamData*.csv").FirstOrDefault();
            return file == null ? null : Parse(file, pid);
        }
        finally
        {
            try
            {
                foreach (var f in Directory.GetFiles(dir, "FvSDKPerFrameStreamData*.csv"))
                    File.Delete(f);
                Directory.Delete(dir, false);
            }
            catch (Exception error)
            {
                System.Diagnostics.Trace.WriteLine(error.Message);
            }
        }
    }
}
