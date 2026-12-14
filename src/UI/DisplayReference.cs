using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Controls;

namespace KvoStava;

internal static partial class Desktop
{
    internal sealed record DisplayMode(int Width, int Height, int Hz, bool Hdr);

    static string DisplayFile => Path.Combine(LocalData.Root, "display-reference.json");
    static string displayNotice;
    static DateTime nextModeCheck;

    static string ChangedMode(DisplayMode saved, DisplayMode current)
    {
        var changes = new List<string>();
        if (saved.Width != current.Width || saved.Height != current.Height)
            changes.Add($"{saved.Width} × {saved.Height} → {current.Width} × {current.Height}");
        if (saved.Hz > 0 && current.Hz > 0 && Math.Abs(current.Hz - saved.Hz) > 1)
            changes.Add($"{saved.Hz} → {current.Hz} Hz");
        if (saved.Hdr != current.Hdr)
            changes.Add(current.Hdr ? "HDR enabled" : "HDR disabled");
        return string.Join(" · ", changes);
    }

    static DisplayMode ModeOf(Panel panel) =>
        new(panel.Width, panel.Height, panel.RefreshHz, panel.HDR);

    static void CheckModes()
    {
        if (DateTime.UtcNow < nextModeCheck)
            return;
        nextModeCheck = DateTime.UtcNow.AddSeconds(60);
        displayNotice = null;
        if (!File.Exists(DisplayFile))
            return;
        try
        {
            var reference = JsonSerializer.Deserialize<Dictionary<string, DisplayMode>>(
                File.ReadAllText(DisplayFile)
            );
            if (reference == null)
                return;
            var changes = DisplayInventory
                .Connected()
                .Where(p => p.ModeKnown && !string.IsNullOrEmpty(p.Identity))
                .GroupBy(p => p.Identity)
                .Where(group => group.Count() == 1)
                .Select(group => group.First())
                .Select(p =>
                    (
                        p.model,
                        Change: reference.TryGetValue(p.Identity, out var mode) && mode != null
                            ? ChangedMode(mode, ModeOf(p))
                            : ""
                    )
                )
                .Where(x => x.Change.Length > 0)
                .Select(x => x.model + " · " + x.Change);
            var text = string.Join("\n", changes);
            if (text.Length > 0)
                displayNotice = text;
        }
        catch (Exception e)
        {
            System.Diagnostics.Trace.WriteLine(e.Message);
            Text(
                "ModeNotice",
                "Saved comparison unavailable. Save the current modes to start again."
            );
        }
    }

    static void SaveModes()
    {
        var panels = DisplayInventory
            .Connected()
            .Where(p => p.ModeKnown && !string.IsNullOrEmpty(p.Identity))
            .GroupBy(p => p.Identity)
            .Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => ModeOf(g.First()));
        if (panels.Count == 0)
        {
            Notify("No unambiguous active display modes found.");
            return;
        }
        void Save()
        {
            File.WriteAllText(DisplayFile + ".tmp", JsonSerializer.Serialize(panels));
            File.Move(DisplayFile + ".tmp", DisplayFile, true);
            displayNotice = null;
            dismissedUntil.Remove("display");
            Text(
                "ModeNotice",
                $"Saved {panels.Count} display modes. Changes to resolution, refresh or HDR will appear in Health."
            );
            Notify("Display reference saved locally. Monitor settings are unchanged.");
        }
        if (File.Exists(DisplayFile))
            Confirm("Replace your saved resolution, refresh and HDR comparison?", Save);
        else
            Save();
    }
}
