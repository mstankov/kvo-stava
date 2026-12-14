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
    internal double? Value { get; private set; }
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
        Value = valid ? free : null;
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
        Value = valid ? percent : null;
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

internal record Contributor(AppGroup App, double?[] Usage, double Score, TimeSpan Duration)
{
    internal string ObservedLoad(SustainedLoad[] resources)
    {
        double?[] live = [App.Cpu, App.Gpu, App.Ram, App.Vram];
        return string.Join(
            "   ·   ",
            Usage
                .Select((value, i) => (value, i))
                .Where(x =>
                    resources[x.i].Active
                    && x.value >= (x.i < 2 ? 2 : 128)
                    && live[x.i] >= (x.i < 2 ? 2 : 128)
                )
                .Select(x =>
                    x.i < 2
                        ? $"{resources[x.i].Name} {x.value:0.#}%"
                        : $"{resources[x.i].Name} {x.value:N0} MiB"
                )
        );
    }

    internal string Benefit(SustainedLoad[] resources)
    {
        var estimate = new List<string>();
        if (resources[0].Active && Usage[0] >= 2 && App.Cpu >= 2)
            estimate.Add($"up to {Usage[0]:0.#} CPU percentage points");
        if (resources[2].Active && Usage[2] >= 128 && App.Ram >= 128)
            estimate.Add($"{Usage[2] / 1024:0.00} GiB RAM working set");
        return estimate.Count == 0
            ? "GPU engines and memory can overlap. Check the system readings after reducing work."
            : $"If the app group stops · {string.Join(" and ", estimate)}. One window may free less.";
    }
}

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
    readonly Queue<ReviewMeasurement> measurements = new();
    DateTime last;
    double ram,
        vram;
    internal RecoveryAttempt PendingRecovery { get; private set; }
    internal RecoveryResult RecoveryOutcome { get; private set; }

    internal void FollowRecovery(RecoveryAttempt attempt)
    {
        PendingRecovery = attempt;
        RecoveryOutcome = null;
    }

    void CheckRecovery(DateTime time)
    {
        if (PendingRecovery == null)
            return;
        var outcome = PendingRecovery.Observe(time, PendingRecovery.Target.WindowClosed(), this);
        if (outcome == null)
            return;
        RecoveryOutcome = outcome;
        if (outcome.Complete)
        {
            PendingRecovery = null;
            ReviewOutcomeHistory.Record(time, outcome);
        }
    }

    internal bool Fresh(DateTime now) =>
        history.Count > 0 && (now - last).TotalSeconds is >= 0 and <= 12;

    internal DateTime Last => last;
    internal ReviewMeasurement LatestReading => measurements.LastOrDefault();

    internal bool MeterFresh(DateTime now) =>
        measurements.Count > 0 && (now - measurements.Last().Time).TotalSeconds is >= 0 and <= 6;

    internal ReviewMeasurement Measure(DateTime from, DateTime through) =>
        ReviewMeasurement.Average(
            measurements.Where(m => m.Time >= from && m.Time <= through).ToArray()
        );

    internal void Record(DateTime time, Meter sample)
    {
        Resources[0].Usage(time, sample.CpuAvailable ? sample.CPU : null, 90);
        Resources[1].Usage(time, sample.Valid ? sample.GPU : null, 95);
        ram = sample.RamAvailable ? sample.TotalRam : 0;
        vram = sample.VramAvailable ? sample.Capacity : 0;
        Resources[2].Update(time, sample.Ram, ram);
        Resources[3].Update(time, sample.Free, vram);
        if (measurements.Count > 0 && time < measurements.Last().Time)
            measurements.Clear();
        if (measurements.Count == 0 || time > measurements.Last().Time)
        {
            measurements.Enqueue(
                new(
                    time,
                    Resources[0].Value,
                    Resources[1].Value,
                    Resources[2].Value,
                    Resources[3].Value,
                    ram,
                    vram,
                    sample.Adapter?.Luid
                )
            );
            while (measurements.Count > 32 || (time - measurements.Peek().Time).TotalSeconds > 20)
                measurements.Dequeue();
        }
        CheckRecovery(time);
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
        if (!Fresh(now) || !MeterFresh(now))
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
