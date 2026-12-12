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
    int attempts,
        pressure;

    public void Start()
    {
        started = DateTime.UtcNow;
        samples.Clear();
        attempts = pressure = 0;
    }

    public void Add(Meter m)
    {
        if (m.Valid && m.Free < 1)
            pressure++;
    }

    public void Frame(Timing timing)
    {
        attempts++;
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
        if (pressure >= 3)
            summary += " · Under 1 GiB free repeatedly. Check background GPU usage.";
        var rows = File.Exists(path) ? File.ReadAllLines(path) : [];
        File.WriteAllLines(path, new[] { summary }.Concat(rows.Take(29)));
    }
}

internal static class Pressure
{
    public static int Level(Meter m)
    {
        if (m.CPU >= 93 || m.Ram < 2 || m.Valid && (m.Temp >= 85 || m.Free < .75 || m.GPU >= 97))
            return 3;
        if (m.CPU >= 75 || m.Ram < 4 || m.Valid && (m.Free < 2 || m.GPU >= 80 || m.Temp >= 80))
            return 2;
        return m.CPU >= 40 || m.Ram < 8 || m.Valid && (m.GPU >= 40 || m.Free < 3) ? 1 : 0;
    }
}
