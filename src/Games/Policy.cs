using System;
using System.IO;

namespace KvoStava;

internal enum GameIntent
{
    Auto,
    Fast,
    Work,
    Quiet,
    Picture,
    Balanced,
}

class Policy
{
    public int Top,
        Min;
    public bool Eco;
    public bool Protect = true,
        Learn = true,
        Measure,
        Dynamic;
    internal GameIntent Intent;

    internal static string Name(GameIntent intent) =>
        intent switch
        {
            GameIntent.Fast => "High refresh",
            GameIntent.Work => "Multitask",
            GameIntent.Quiet => "Quiet play",
            GameIntent.Picture => "Picture quality",
            GameIntent.Balanced => "Stable frames",
            _ => "Auto",
        };

    internal string IntentAdvice =>
        Intent switch
        {
            GameIntent.Fast =>
                "Uses the higher title and display limit when cooling and memory allow.",
            GameIntent.Work =>
                "Leaves more CPU and GPU time for other apps with a lower frame limit.",
            GameIntent.Quiet => "Uses a lower cap to ease GPU demand and gives cooling priority.",
            GameIntent.Picture =>
                "Leaves room for the current visual settings by trading some frame rate.",
            GameIntent.Balanced =>
                "Uses a steadier target and lowers it further under sustained load.",
            _ =>
                "Chooses a frame limit from this title's profile and your current system readings.",
        };

    public Policy(Title t)
    {
        Top = Math.Min(DisplayInventory.Ceiling, t.Caps[0]);
        Min = Math.Min(Top, Math.Min(t.Caps[2], 60));
    }

    internal Policy ForIntent(Title title, GameIntent intent)
    {
        var next = new Policy(title)
        {
            Intent = intent,
            Protect = intent != GameIntent.Fast,
            Learn = Learn,
            Measure = Measure,
            Dynamic = Dynamic && intent != GameIntent.Picture,
            Eco = intent == GameIntent.Quiet,
        };
        int target = intent switch
        {
            GameIntent.Work => Math.Min(120, title.Caps[1]),
            GameIntent.Quiet => Math.Min(75, title.Caps[2]),
            GameIntent.Picture => Math.Min(90, title.Caps[1]),
            GameIntent.Balanced => Math.Min(144, title.Caps[1]),
            _ => next.Top,
        };
        next.Top = Math.Min(next.Top, target);
        next.Min = Math.Min(next.Min, next.Top);
        return next;
    }

    public static string FileName(Title t)
    {
        return Path.Combine(LocalData.Root, "Profile-" + t.ID + ".txt");
    }

    public static Policy Load(Title t)
    {
        var p = new Policy(t);
        try
        {
            if (File.Exists(FileName(t)))
            {
                var a = File.ReadAllText(FileName(t)).Trim().Split('|');
                int top = int.Parse(a[0]),
                    min = int.Parse(a[1]);
                if (top < 30 || top > 240 || min < 30 || min > top || a.Length is not (6 or 7 or 8))
                    return p;
                p.Eco = a.Length >= 7 && a[6] == "1";
                p.Intent =
                    a.Length == 8
                    && Enum.TryParse<GameIntent>(a[7], out var intent)
                    && Enum.IsDefined(intent)
                        ? intent
                    : p.Eco ? GameIntent.Quiet
                    : GameIntent.Auto;
                p.Top = top;
                p.Min = min;
                p.Protect = a[2] == "1";
                p.Learn = a[3] == "1";
                // Older builds enabled sampling by default. Require an explicit selection on upgrade.
                p.Measure = a[4] == "opt-in";
                p.Dynamic = a[5] == "1" && t.ID == "2694490";
            }
        }
        catch
        {
            return new Policy(t);
        }
        return p;
    }

    public void Save(Title t)
    {
        string path = FileName(t),
            temp = path + ".tmp";
        File.WriteAllText(
            temp,
            string.Join(
                "|",
                Top,
                Min,
                Protect ? 1 : 0,
                Learn ? 1 : 0,
                Measure ? "opt-in" : "0",
                Dynamic ? 1 : 0,
                Eco ? 1 : 0,
                Intent
            )
        );
        if (File.Exists(path))
            File.Replace(temp, path, null);
        else
            File.Move(temp, path);
    }

    public int Tier(Meter m, Title t)
    {
        int level = m.Tier(t);
        if (
            !Protect
            && m.Valid
            && m.VramAvailable
            && m.GpuTemperature is < 80
            && m.Free >= 3
            && m.Ram >= 5
        )
            return 0;
        return Intent switch
        {
            GameIntent.Work when m.Detail.BackgroundCPU >= 12 || m.RamAvailable && m.Ram < 8 =>
                Math.Max(1, level),
            GameIntent.Balanced when m.Valid && m.GPU >= 75 || m.Detail.Peak >= 82 => Math.Max(
                1,
                level
            ),
            GameIntent.Quiet when m.GpuTemperature is >= 78 => Math.Max(1, level),
            _ => level,
        };
    }

    public int Cap(Title t, int level, int learned)
    {
        int target = level == 0 ? Top : Math.Min(Top, t.Caps[level]);
        if (Learn && Measure && learned > 0)
            target = Math.Min(target, learned);
        return Math.Max(Min, Eco ? Math.Min(target, 90) : target);
    }
}
