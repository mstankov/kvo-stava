using System;
using System.Collections.Generic;
using System.Linq;

namespace KvoStava;

internal sealed class SustainedLoad(string name)
{
    DateTime? since,
        activeSince;
    DateTime last;
    internal bool Active => activeSince.HasValue;
    internal string Name => name;
    internal string Reading { get; private set; } = "—";
    internal double? Fraction { get; private set; }
    internal string State =>
        Active ? "High · " + LoadReview.Duration(last - activeSince.Value)
        : since != null ? "Rising"
        : Fraction == null ? "Unavailable"
        : "Normal";

    internal void Update(DateTime time, double free, double total)
    {
        bool valid = total > 0 && free >= 0 && free <= total;
        Reading = valid ? $"{free:0.0} GiB free" : "—";
        Fraction = valid ? 1 - free / total : null;
        Record(
            time,
            valid && free < Math.Min(total * .05, 1),
            !valid || free >= Math.Min(total * .08, 2)
        );
    }

    internal void Usage(DateTime time, int? percent, int threshold)
    {
        bool valid = percent is >= 0 and <= 100;
        Reading = valid ? $"{percent}%" : "—";
        Fraction = valid ? percent / 100d : null;
        Record(time, valid && percent >= threshold, !valid || percent < threshold - 10);
    }

    void Record(DateTime time, bool high, bool clear)
    {
        if (time < last || (time - last).TotalSeconds > 12 || clear)
            since = activeSince = null;
        last = time;
        if (!high)
        {
            since = null;
            return;
        }
        since ??= time;
        if ((time - since.Value).TotalSeconds >= 15)
            activeSince ??= since;
    }
}

internal record Contributor(AppGroup App, double?[] Usage, double Score, TimeSpan Duration);

internal sealed class LoadReview
{
    internal SustainedLoad[] Resources { get; } = [new("CPU"), new("GPU"), new("RAM"), new("VRAM")];
    internal int Count => Resources.Count(r => r.Active);
    internal string Summary =>
        string.Join(" · ", Resources.Where(r => r.Active).Select(r => r.Name));

    internal static string Duration(TimeSpan span) =>
        span.TotalHours >= 1 ? $"{(int)span.TotalHours}h {span.Minutes}m"
        : span.TotalMinutes >= 1 ? $"{(int)span.TotalMinutes}m {span.Seconds}s"
        : $"{(int)span.TotalSeconds}s";

    readonly Queue<ProcessSnapshot> history = new();
    DateTime last;
    double ram,
        vram;

    internal bool Fresh(DateTime now) =>
        history.Count > 0 && (now - last).TotalSeconds is >= 0 and <= 12;

    internal DateTime Last => last;

    internal void Record(DateTime time, Meter sample)
    {
        Resources[0].Usage(time, sample.CpuAvailable ? sample.CPU : null, 90);
        Resources[1].Usage(time, sample.Valid ? sample.GPU : null, 95);
        ram = sample.TotalRam;
        vram = sample.Valid ? sample.Capacity : 0;
        Resources[2].Update(time, sample.Ram, ram);
        Resources[3].Update(time, sample.Free, vram);
        var snapshot = sample.Detail.Processes;
        if (snapshot.Time == last)
            return;
        if (!Fresh(snapshot.Time))
            history.Clear();
        history.Enqueue(snapshot);
        last = snapshot.Time;
        while (history.Count > 12 || (last - history.Peek().Time).TotalSeconds > 30)
            history.Dequeue();
    }

    internal Contributor[] Rank(DateTime now)
    {
        if (!Fresh(now))
            return [];
        var result = new List<Contributor>();
        var recent = history.Reverse().ToArray();
        var dictionaries = recent
            .Select(s => s.Background.ToDictionary(g => g.Name, StringComparer.OrdinalIgnoreCase))
            .ToArray();
        bool[] active = Resources.Select(r => r.Active).ToArray();
        if (!active.Any(x => x))
            return [];
        foreach (var app in recent[0].Background)
        {
            var samples = new List<AppGroup>();
            foreach (var frame in dictionaries)
            {
                if (
                    !frame.TryGetValue(app.Name, out var g)
                    || !g.Members.Any(m => app.Members.Any(x => x.Pid == m.Pid))
                )
                    break;
                samples.Add(g);
            }
            double?[] values =
            [
                samples.Average(g => g.Cpu),
                samples.Average(g => g.Gpu),
                samples.Average(g => g.Ram),
                samples.Average(g => g.Vram),
            ];
            double?[] live = [app.Cpu, app.Gpu, app.Ram, app.Vram];
            double[] scale = [100, 100, ram * 1024, vram * 1024];
            double score = 0;
            for (int i = 0; i < 4; i++)
                if (
                    active[i]
                    && scale[i] > 0
                    && live[i] >= (i < 2 ? 2 : 128)
                    && values[i] >= (i < 2 ? 2 : 128)
                )
                    score += Math.Min(1, values[i].Value / scale[i]);
            if (score > 0)
                result.Add(
                    new(
                        app,
                        values,
                        score * Math.Min(1, samples.Count / 4d),
                        last - recent[samples.Count - 1].Time
                    )
                );
        }
        return result.OrderByDescending(c => c.Score).ThenBy(c => c.App.Name).Take(5).ToArray();
    }
}
