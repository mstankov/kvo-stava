using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace KvoStava;

partial class Meter
{
    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetTemperature(IntPtr h, uint sensor, out uint temp);

    public int Temp;
    public Workload Detail = new Workload();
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
