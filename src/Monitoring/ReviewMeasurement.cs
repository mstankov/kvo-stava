using System;
using System.Linq;

namespace KvoStava;

internal sealed record ReviewMeasurement(
    DateTime Time,
    double? Cpu,
    double? Gpu,
    double? Ram,
    double? Vram,
    double RamTotal,
    double VramTotal,
    VideoAdapterId? Adapter
)
{
    internal static ReviewMeasurement Average(ReviewMeasurement[] readings)
    {
        if (readings.Length < 2 || readings[^1].Time - readings[0].Time < TimeSpan.FromSeconds(2))
            return null;
        var first = readings[0];
        var last = readings[^1];
        double? Value(Func<ReviewMeasurement, double?> select) =>
            readings.All(r => select(r).HasValue) ? readings.Average(select) : null;
        bool sameAdapter = readings.All(r => Equals(r.Adapter, first.Adapter));
        return new(
            last.Time,
            Value(r => r.Cpu),
            sameAdapter ? Value(r => r.Gpu) : null,
            readings.All(r => r.RamTotal == first.RamTotal) ? Value(r => r.Ram) : null,
            sameAdapter && readings.All(r => r.VramTotal == first.VramTotal)
                ? Value(r => r.Vram)
                : null,
            last.RamTotal,
            last.VramTotal,
            last.Adapter
        );
    }

    internal string[] Compare(ReviewMeasurement after)
    {
        bool sameAdapter = Equals(Adapter, after.Adapter);
        string[] lines =
        [
            Change("CPU", Cpu, after.Cpu, false),
            Change("GPU", Gpu, sameAdapter ? after.Gpu : null, false),
            Change("RAM free", Ram, RamTotal == after.RamTotal ? after.Ram : null, true),
            Change(
                "VRAM free",
                Vram,
                sameAdapter && VramTotal == after.VramTotal ? after.Vram : null,
                true
            ),
        ];
        return lines.Where(line => line != null).ToArray();
    }

    static string Change(string label, double? before, double? after, bool memory)
    {
        if (!before.HasValue || !after.HasValue)
            return null;
        double old = Math.Round(before.Value, memory ? 2 : 1);
        double current = Math.Round(after.Value, memory ? 2 : 1);
        double delta = current - old;
        return memory
            ? $"{label} {old:0.00} → {current:0.00} GiB ({delta:+0.00;-0.00;0.00} GiB)"
            : $"{label} {old:0.#}% → {current:0.#}% ({delta:+0.#;-0.#;0} pp)";
    }
}
