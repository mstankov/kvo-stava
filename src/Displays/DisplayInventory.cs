using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Forms = System.Windows.Forms;

namespace KvoStava;

internal sealed class DisplayProfile
{
    public string Id { get; set; }
    public bool Hdr { get; set; }
    public int[] Levels { get; set; }
    public int Original { get; set; }
    public Dictionary<string, int> GameBoost { get; set; } = new();

    [System.Text.Json.Serialization.JsonIgnore]
    public int? Last { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasBaseline { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool Recheck { get; set; }
    public bool Enabled { get; set; }
}

internal static class DisplayInventory
{
    public static List<Panel> Connected()
    {
        try
        {
            return Panel.All().ToList();
        }
        catch (IOException)
        {
            return [];
        }
    }

    public static int Refresh =>
        Connected()
            .FirstOrDefault(d => d.device == Forms.Screen.PrimaryScreen?.DeviceName)
            ?.RefreshHz
        ?? 0;
    public static int Ceiling { get; private set; } = SuggestedLimit(Refresh);

    public static int SuggestedLimit(int hz) =>
        hz < 30 ? 60 : Math.Clamp(hz >= 100 ? hz - 3 : hz, 30, 240);

    public static string Describe(Panel p)
    {
        return p.model
            + "   ·   "
            + p.Width
            + " × "
            + p.Height
            + (p.RefreshHz > 0 ? "   ·   " + p.RefreshHz + " Hz" : "")
            + (
                !p.ModeKnown ? ""
                : p.HDR ? "   ·   HDR"
                : "   ·   SDR"
            );
    }
}

internal sealed class BrightnessService
{
    readonly string file = Path.Combine(LocalData.Root, "displays.json");
    public List<DisplayProfile> Profiles { get; private set; } = [];

    public void Load()
    {
        if (!File.Exists(file))
            return;
        Profiles = JsonSerializer.Deserialize<List<DisplayProfile>>(File.ReadAllText(file)) ?? [];
        if (
            Profiles.Any(p => p == null || string.IsNullOrWhiteSpace(p.Id))
            || Profiles.GroupBy(p => (p.Id, p.Hdr)).Any(group => group.Count() > 1)
        )
        {
            Profiles = [];
            throw new IOException("Invalid or duplicate display profile.");
        }
        int rejected = Profiles.RemoveAll(p =>
            p?.Levels?.Length != 4
            || p.Levels.Any(n => n < (p.Hdr ? 80 : 0) || n > (p.Hdr ? 300 : 100))
        );
        if (rejected > 0)
            throw new IOException("Invalid brightness profile.");
    }

    public void Save()
    {
        File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(Profiles));
        File.Move(file + ".tmp", file, true);
    }

    public DisplayProfile Find(Panel p) =>
        Profiles.FirstOrDefault(x => x.Id == p.Identity && x.Hdr == p.HDR);

    public DisplayProfile Probe(Panel panel)
    {
        if (!panel.CanManage)
            throw new IOException("Monitor has no stable device identity or readable color mode.");
        int current = panel.HDR ? panel.White : panel.Ddc();
        if (current < (panel.HDR ? 80 : 0) || current > (panel.HDR ? 300 : 100))
            throw new IOException("Current brightness is outside supported range.");
        var profile = Find(panel);
        if (profile == null)
        {
            profile = new DisplayProfile
            {
                Id = panel.Identity,
                Hdr = panel.HDR,
                Levels = Enumerable.Repeat(current, 4).ToArray(),
            };
            Profiles.Add(profile);
        }
        profile.HasBaseline = true;
        profile.Original = current;
        profile.Last = null;
        profile.Enabled = true;
        try
        {
            Save();
        }
        catch
        {
            profile.Enabled = false;
            throw;
        }
        return profile;
    }

    public static int Blend(int[] values, int index, int minutes) =>
        (int)
            Math.Round(
                values[(index + 3) % 4]
                    + (values[index] - values[(index + 3) % 4]) * Math.Clamp(minutes / 30.0, 0, 1)
            );

    // Last represents a confirmed hardware reading. A failed readback must stay retryable.
    internal static void SetLevel(
        DisplayProfile profile,
        int target,
        bool restore,
        Func<int> read,
        Action<int> write,
        Func<int, int> normalize = null
    )
    {
        if (restore && !profile.HasBaseline)
            return;
        if (!restore && profile.Last == target && !profile.Recheck)
            return;
        int before = read();
        // DDC panels with coarse steps cannot represent every percentage.
        int expected = normalize?.Invoke(target) ?? target;
        int tolerance = profile.Hdr ? 1 : 0;
        if (restore && (profile.Last == null || Math.Abs(before - profile.Last.Value) > tolerance))
            return;
        if (!profile.HasBaseline)
        {
            profile.Original = before;
            profile.HasBaseline = true;
        }
        if (before != expected)
        {
            write(target);
            profile.Recheck = true;
            if (Math.Abs(read() - expected) > tolerance)
                throw new IOException("Brightness was not confirmed. Retrying shortly.");
        }
        profile.Last = expected;
        profile.Recheck = false;
    }

    string lastError = "";
    DateTime nextAttempt;

    public void Recheck()
    {
        foreach (var profile in Profiles)
            profile.Recheck = true;
        nextAttempt = DateTime.MinValue;
    }

    public string Apply(
        int index,
        int minutes,
        bool restore = false,
        string gameId = null,
        bool force = false
    )
    {
        if (LocalData.Testing || !Profiles.Any(p => p.Enabled))
            return "";
        if (!restore && !force && DateTime.UtcNow < nextAttempt)
            return lastError;
        var screens = DisplayInventory.Connected();
        var results = new List<string>();
        foreach (var profile in Profiles.Where(p => p.Enabled))
        {
            try
            {
                var panel = screens.SingleOrDefault(p =>
                    p.Identity == profile.Id && p.HDR == profile.Hdr
                );
                if (panel == null || !panel.CanManage)
                {
                    profile.Recheck = true;
                    results.Add("Display offline or mode changed");
                    continue;
                }
                int value = restore ? profile.Original : Blend(profile.Levels, index, minutes);
                if (
                    !restore
                    && gameId != null
                    && profile.Hdr
                    && profile.GameBoost != null
                    && profile.GameBoost.TryGetValue(gameId, out int boost)
                )
                    value = Math.Clamp(value + Math.Clamp(boost, 0, 40), 80, 300);
                SetLevel(
                    profile,
                    value,
                    restore,
                    () => profile.Hdr ? panel.White : panel.Ddc(),
                    target =>
                    {
                        if (profile.Hdr)
                            panel.SetWhite(target);
                        else
                            panel.Ddc(target);
                    },
                    n =>
                        profile.Hdr
                            ? n
                            : Panel.Percentage(
                                Panel.HardwareLevel(n, panel.BrightnessMax),
                                panel.BrightnessMax
                            )
                );
            }
            catch (Exception e)
                when (e
                        is IOException
                            or InvalidOperationException
                            or UnauthorizedAccessException
                            or System.Security.SecurityException
                            or System.ComponentModel.Win32Exception
                )
            {
                results.Add(e.Message);
            }
        }
        lastError = string.Join(" · ", results.Distinct());
        nextAttempt = DateTime.UtcNow.AddSeconds(lastError.Length > 0 ? 15 : 0);
        return lastError;
    }
}
