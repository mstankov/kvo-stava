using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace KvoStava;

partial class Meter
{
    [DllImport("nvml.dll", CharSet = CharSet.Ansi, ExactSpelling = true)]
    static extern int nvmlDeviceGetName(IntPtr device, StringBuilder name, uint size);

    internal static string AdapterName(IntPtr device)
    {
        if (device == IntPtr.Zero)
            return null;
        try
        {
            var name = new StringBuilder(128);
            return nvmlDeviceGetName(device, name, 128) == 0 ? name.ToString() : null;
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            return null;
        }
    }
}

internal record ThermalBand(int Watts, double Average, int Count);

internal record ThermalReference(string Adapter, DateTimeOffset Time, ThermalBand[] Bands)
{
    internal static string FileName => Path.Combine(LocalData.Root, "thermal-reference.json");

    internal static ThermalReference Load()
    {
        try
        {
            var file = new FileInfo(FileName);
            if (!file.Exists || file.Length > 65536)
                return null;
            var saved = JsonSerializer.Deserialize<ThermalReference>(File.ReadAllText(FileName));
            return
                saved?.Bands is { Length: > 0 }
                && saved.Bands.All(b => b is { Count: >= 20, Average: > 0 and < 150 })
                ? saved
                : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    internal static ThermalBand[] Group(CoolingReading[] rows) =>
        rows.Where(r => r.Watts > 0 && r.Celsius > 0)
            .GroupBy(r => r.Watts.Value / 50 * 50)
            .Where(g => g.Count() >= 20)
            .OrderBy(g => g.Key)
            .Select(g => new ThermalBand(g.Key, g.Average(r => r.Celsius.Value), g.Count()))
            .ToArray();

    internal string Compare(string adapter, ThermalBand[] current)
    {
        if (string.IsNullOrEmpty(adapter) || Adapter != adapter)
            return "Saved reference is for a different or unavailable GPU.";
        var matches =
            from c in current
            join b in Bands on c.Watts equals b.Watts
            select $"{c.Watts}–{c.Watts + 49} W   {c.Average - b.Average:+0.0;-0.0;0.0} °C";
        return $"Compared with {Time.LocalDateTime:dd MMM HH:mm} · "
            + string.Join("    ", matches.DefaultIfEmpty("Waiting for comparable loads"));
    }
}
