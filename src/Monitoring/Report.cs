using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace KvoStava;

internal sealed class Report
{
    readonly string path = Path.Combine(LocalData.Root, "sessions.txt");
    DateTime started = DateTime.UtcNow;
    readonly List<double> samples = [];
    int peakTemp,
        peakCpu;
    double peakBackground,
        worstFrame;
    string busiest;
    bool thermal,
        fan;
    int attempts,
        pressure;

    public void Start()
    {
        started = DateTime.UtcNow;
        samples.Clear();
        attempts = pressure = peakTemp = peakCpu = 0;
        peakBackground = worstFrame = 0;
        busiest = null;
        thermal = fan = false;
    }

    public void Add(Meter m, CoolingView view = null)
    {
        peakCpu = Math.Max(peakCpu, m.CPU);
        if (m.Valid)
            peakTemp = Math.Max(peakTemp, m.Temp);
        if (view != null && view.Current.Time.UtcDateTime >= started)
        {
            fan |= view.StoppedFan;
            thermal |= view.Warning != null && !view.StoppedFan;
        }
        foreach (var app in m.Detail.Processes.Background)
        {
            if (app.Cpu > peakBackground && app.Cpu >= 10)
            {
                peakBackground = app.Cpu.Value;
                busiest = app.Label;
            }
        }
        if (m.Valid && m.Free < 1)
            pressure++;
    }

    public void Frame(Timing timing)
    {
        attempts++;
        if (timing?.P99 > 0)
            worstFrame = Math.Max(worstFrame, timing.P99);
        if (timing?.Reliable == true)
            samples.Add(timing.Fps);
    }

    public string Latest() =>
        File.Exists(path)
            ? string.Join("\n", File.ReadLines(path).Take(2))
            : "Completed Smart Launch sessions will appear here.";

    public void Finish(string game, string result)
    {
        string confidence =
            attempts >= 3 && samples.Count >= attempts * .75
                ? "Good sample coverage"
                : "Limited sample coverage";
        string fps = samples.Count > 0 ? $" · {samples.Average():0} sampled FPS" : "";
        var summary =
            $"{game} · {(DateTime.UtcNow - started).TotalMinutes:0} min · {result} · {confidence} ({samples.Count}/{attempts}){fps}";
        summary += $" · Peak CPU {peakCpu}%";
        if (peakTemp > 0)
            summary += $" · Peak GPU {peakTemp} °C";
        if (worstFrame > 0)
            summary += $" · Worst sampled p99 {worstFrame:0.0} ms";
        if (busiest != null && DiagnosticsLog.Enabled)
            summary += $" · Background CPU peak {busiest} {peakBackground:0}%";
        if (thermal)
            summary += " · Thermal slowdown observed";
        if (fan)
            summary += " · Hot GPU fan reported zero RPM";
        if (pressure >= 3)
            summary += " · Under 1 GiB free repeatedly. Check background GPU usage.";
        var rows = File.Exists(path) ? File.ReadAllLines(path) : [];
        File.WriteAllLines(path, new[] { summary }.Concat(rows.Take(29)));
    }
}

internal static class Pressure
{
    public static int Level(Meter m) => Describe(m).Level;

    public static (int Level, string Reason) Describe(Meter m)
    {
        var readings = new List<(int Level, string Reason)>();
        void Add(double value, double moderate, double high, double peak, string detail)
        {
            int rank =
                value >= peak ? 3
                : value >= high ? 2
                : value >= moderate ? 1
                : 0;
            readings.Add((rank, detail));
        }
        Add(m.CPU, 40, 75, 93, $"CPU {m.CPU}%");
        if (m.Ram > 0)
            Add(-m.Ram, -8, -4, -2, $"{m.Ram:0.0} GiB RAM free");
        if (m.Valid)
        {
            Add(m.Temp, 80, 80, 85, $"GPU {m.Temp} °C");
            Add(-m.Free, -3, -2, -.75, $"{m.Free:0.0} GiB VRAM free");
            Add(m.GPU, 40, 80, 97, $"GPU {m.GPU}%");
        }
        var top = readings.MaxBy(r => r.Level);
        return top.Level == 0 ? (0, m.Valid ? "Light system load" : "CPU and RAM only") : top;
    }
}
