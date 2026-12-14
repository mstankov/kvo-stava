using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace KvoStava;

internal sealed class Report
{
    readonly string path = Path.Combine(LocalData.Root, "sessions.txt");
    readonly string comparisonPath = Path.Combine(LocalData.Root, "frame-sessions.jsonl");
    DateTime started = DateTime.UtcNow;
    readonly List<double> samples = [];
    readonly List<Timing> frameWindows = [];
    string titleId,
        frameContext,
        frameSource;
    GameIntent intent;
    int cap;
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
        frameWindows.Clear();
        titleId = frameContext = frameSource = null;
        attempts = pressure = peakTemp = peakCpu = 0;
        peakBackground = worstFrame = 0;
        busiest = null;
        thermal = fan = false;
    }

    internal void Game(Title title, GameIntent profile, int target, string context)
    {
        titleId = title.ID;
        intent = profile;
        cap = target;
        frameContext = context;
    }

    internal void ChangedContext() => frameContext = null;

    public void Add(Meter m, CoolingView view = null)
    {
        peakCpu = Math.Max(peakCpu, m.CPU);
        if (m.GpuTemperature.HasValue)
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
        if (m.VramAvailable && m.Free < 1)
            pressure++;
    }

    public void Frame(Timing timing, string source = null)
    {
        attempts++;
        if (timing?.P99 > 0)
            worstFrame = Math.Max(worstFrame, timing.P99);
        if (timing?.Reliable == true)
        {
            samples.Add(timing.Fps);
            frameWindows.Add(timing);
            if (frameSource != null && frameSource != source)
                ChangedContext();
            frameSource = source;
        }
    }

    public string Latest() =>
        File.Exists(path) ? string.Join("\n", File.ReadLines(path).Take(2)) : string.Empty;

    public void Finish(string game, string result)
    {
        string confidence =
            attempts >= 3 && samples.Count >= attempts * .75
                ? "Good sample coverage"
                : "Limited sample coverage";
        string fps = samples.Count > 0 ? $" · {samples.Average():0} sampled FPS" : "";
        var summary =
            $"{started.ToLocalTime():yyyy-MM-dd HH:mm} · {game} · {(DateTime.UtcNow - started).TotalMinutes:0} min · {result} · {confidence} ({samples.Count}/{attempts}){fps}";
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
        SafeSave.Lines(path, new[] { summary }.Concat(rows.Take(29)));
        if (titleId != null && frameWindows.Count > 0)
        {
            var measured = new SessionFrames(
                titleId,
                game,
                DateTime.UtcNow,
                frameContext,
                frameSource,
                intent,
                cap,
                frameWindows.Count,
                frameWindows.Sum(f => f.Seconds),
                frameWindows.Average(f => f.Fps),
                frameWindows.Average(f => f.Low),
                frameWindows.Average(f => f.P99)
            );
            var previous = File.Exists(comparisonPath) ? File.ReadAllLines(comparisonPath) : [];
            var temporary = comparisonPath + ".tmp";
            File.WriteAllLines(
                temporary,
                previous.TakeLast(29).Append(JsonSerializer.Serialize(measured))
            );
            File.Move(temporary, comparisonPath, true);
        }
    }

    internal SessionFrames[] Measurements() =>
        File.Exists(comparisonPath)
            ? File.ReadLines(comparisonPath)
                .Reverse()
                .Select(SessionFrames.Parse)
                .OfType<SessionFrames>()
                .ToArray()
            : [];

    internal Dictionary<string, SessionFrames> LatestMeasurements() =>
        Measurements().GroupBy(s => s.Title).ToDictionary(g => g.Key, g => g.First());

    internal string Comparison()
    {
        var readings = Measurements();
        return readings.Length == 0
            ? "Opt-in frame captures can compare completed sessions with matching settings and hardware."
            : readings[0].Compare(readings.Skip(1));
    }
}

internal sealed record SessionFrames(
    string Title,
    string Game,
    DateTime Time,
    string Context,
    string Source,
    GameIntent Intent,
    int Cap,
    int Windows,
    double Seconds,
    double Fps,
    double Low,
    double P99
)
{
    internal static SessionFrames Parse(string text)
    {
        try
        {
            return
                JsonSerializer.Deserialize<SessionFrames>(text)
                    is { Title.Length: > 0, Windows: > 0 } row
                ? row
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal string Compare(IEnumerable<SessionFrames> older)
    {
        var previous =
            string.IsNullOrEmpty(Context) || string.IsNullOrEmpty(Source) || Windows < 2
                ? null
                : older.FirstOrDefault(row =>
                    row.Title == Title
                    && row.Context == Context
                    && row.Source == Source
                    && row.Windows >= 2
                    && Time - row.Time <= TimeSpan.FromDays(30)
                );
        if (previous == null)
            return $"{Game} · {Fps:0} sampled FPS · {Windows} windows / {Seconds:0} s"
                + "\nA comparison needs two recent sessions with matching game settings, hardware and capture source.";
        return $"{Game} · {previous.Time.ToLocalTime():MMM d} → {Time.ToLocalTime():MMM d} · {Source}"
            + $"\nCap {previous.Cap} → {Cap} FPS · {Policy.Name(previous.Intent)} → {Policy.Name(Intent)}"
            + $"\nSampled FPS {previous.Fps:0} → {Fps:0} · 1% lows {previous.Low:0} → {Low:0} FPS"
            + $" · Mean sample p99 {previous.P99:0.0} → {P99:0.0} ms"
            + $"\n{previous.Windows} → {Windows} capture windows · Scene and background work can vary.";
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
        if (m.GpuTemperature.HasValue)
            Add(m.Temp, 80, 80, 85, $"GPU {m.Temp} °C");
        if (m.VramAvailable)
            Add(-m.Free, -3, -2, -.75, $"{m.Free:0.0} GiB VRAM free");
        if (m.Valid)
            Add(m.GPU, 40, 80, 97, $"GPU {m.GPU}%");
        var top = readings.MaxBy(r => r.Level);
        return top.Level == 0 ? (0, m.Valid ? "Light system load" : "CPU and RAM only") : top;
    }
}
