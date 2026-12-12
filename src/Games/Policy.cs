using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace KvoStava;

class Policy
{
    public int Top,
        Min;
    public bool Eco;
    public bool Protect = true,
        Learn = true,
        Measure,
        Dynamic;

    public Policy(Title t)
    {
        Top = Math.Min(DisplayInventory.Ceiling, t.Caps[0]);
        Min = Math.Min(Top, Math.Min(t.Caps[2], 60));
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
                if (top < 30 || top > 240 || min < 30 || min > top || a.Length is not (6 or 7))
                    return p;
                p.Eco = a.Length == 7 && a[6] == "1";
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
                Eco ? 1 : 0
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
        if (!Protect && m.Valid && m.Temp < 80 && m.Free >= 3 && m.Ram >= 5)
            return 0;
        return level;
    }

    public int Cap(Title t, int level, int learned)
    {
        int target = level == 0 ? Top : Math.Min(Top, t.Caps[level]);
        if (Learn && Measure && learned > 0)
            target = Math.Min(target, learned);
        return Math.Max(Min, Eco ? Math.Min(target, 90) : target);
    }
}

// Require multiple comparable sessions. A single slow scene cannot lower the next cap.
static class History
{
    public static string PathFor(Title t)
    {
        return Path.Combine(LocalData.Root, "Frames-" + t.ID + ".txt");
    }

    public static int Suggest(Title t, int tier)
    {
        try
        {
            if (!File.Exists(PathFor(t)))
                return 0;
            var rows = File.ReadAllLines(PathFor(t))
                .Reverse()
                .Select(s => s.Split('|'))
                .Where(s =>
                    s.Length == 7
                    && s[1] == tier.ToString()
                    && long.Parse(s[0]) > DateTime.UtcNow.AddDays(-30).Ticks
                )
                .Take(12)
                .ToArray();
            if (rows.Length < 3)
                return 0;
            var latest = rows.Take(5).ToArray();
            if (
                latest.Select(a => a[2]).Distinct().Count() < 2
                || latest.Any(a => int.Parse(a[5]) < 92 || int.Parse(a[3]) >= int.Parse(a[4]) * .93)
            )
                return 0;
            var fps = latest.Select(a => int.Parse(a[3])).OrderBy(x => x).ToArray();
            if (fps.Last() > fps.First() * 1.25)
                return 0;
            return Math.Max(30, (int)(fps[fps.Length / 2] * .95 / 5) * 5);
        }
        catch
        {
            return 0;
        }
    }

    public static void Record(Title t, int tier, string session, Timing frame, int cap, int gpu)
    {
        if (
            !frame.Reliable
            || frame.Stutters > 1
            || frame.Fps < 30
            || frame.Fps > 500
            || frame.Fps > cap * 1.1
            || frame.Low < frame.Fps * .45
        )
            return;
        string file = PathFor(t);
        var previous = File.Exists(file) ? File.ReadAllLines(file) : new string[0];
        var line = string.Join(
            "|",
            DateTime.UtcNow.Ticks,
            tier,
            session,
            (int)Math.Round(frame.Fps),
            cap,
            gpu,
            (int)Math.Round(frame.Low)
        );
        File.WriteAllLines(
            file,
            previous.Skip(Math.Max(0, previous.Length - 59)).Concat(new[] { line })
        );
    }
}
