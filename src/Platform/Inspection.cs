using System.IO;
using System.Linq;
using System.Text.Json;

namespace KvoStava;

internal static class Inspection
{
    public static void Write()
    {
        var snapshot = new
        {
            games = Title.All.Count(t => t.Installed),
            managed = Title.All.Count(t => t.Installed && !t.Preview),
            screens = DisplayInventory
                .Connected()
                .Select(p => new
                {
                    p.model,
                    p.Identity,
                    p.Width,
                    p.Height,
                    p.RefreshHz,
                    p.HDR,
                }),
            gpuSensor = Meter.Sample().Valid,
        };
        File.WriteAllText(
            Path.Combine(LocalData.Root, "hardware.local.json"),
            JsonSerializer.Serialize(snapshot)
        );
    }
}
