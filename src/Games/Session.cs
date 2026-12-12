using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace KvoStava;

class Session
{
    public static string Root = LocalData.Root;
    public static string Pending
    {
        get { return Path.Combine(Root, "Pending.txt"); }
    }
    public static bool Active
    {
        get { return File.Exists(Pending); }
    }

    public static (Title Title, int Tier, int Cap) ReadHeader()
    {
        var header = File.ReadLines(Pending).FirstOrDefault()?.Split('|');
        if (
            header == null
            || header.Length is < 2 or > 3
            || !int.TryParse(header[1], out var tier)
            || tier is < 0 or > 2
        )
            throw new IOException("Invalid recovery header. Keep Pending.txt for review.");
        var title = Title.Known.SingleOrDefault(t => t.ID == header[0])
            ?? throw new IOException("Unrecognized recovery game.");
        int cap = title.Caps[tier];
        if (header.Length == 3 && (!int.TryParse(header[2], out cap) || cap is < 30 or > 240))
            throw new IOException("Invalid saved frame limit.");
        return (title, tier, cap);
    }

    public static Title Current => ReadHeader().Title;

    public static string FileFor(Title t)
    {
        string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        switch (t.ID)
        {
            case "570":
                return Catalog.DotaSettings();
            case "2694490":
                return Path.Combine(docs, @"My Games\Path of Exile 2\poe2_production_Config.ini");
            case "d2":
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    @"Saved Games\Diablo II Resurrected\Settings.json"
                );
            case "d4":
                return Path.Combine(docs, @"Diablo IV\LocalPrefs.txt");
            case "wow":
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                    @"World of Warcraft\_forever_\WTF\Config.wtf"
                );
            case "227300":
                return Path.Combine(docs, @"Euro Truck Simulator 2\config.cfg");
            case "cy":
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    @"CD Projekt Red\Cyberpunk 2077\UserSettings.json"
                );
            default:
                throw new IOException("Unknown title");
        }
    }

    static Dictionary<string, string> Fields(Title t, int cap)
    {
        var d = new Dictionary<string, string>();
        Action<string, string> add = (key, value) => d.Add(key, value);
        string f = cap.ToString();
        switch (t.ID)
        {
            case "570":
                add("\"fps_max\"", f);
                add("\"fps_max_ui\"", "60");
                break;
            case "2694490":
                add("framerate_limit=", f);
                add("framerate_limit_enabled=", "true");
                add("background_framerate_limit=", "30");
                add("background_framerate_limit_enabled=", "true");
                break;
            case "d2":
                add("\"Framerate Cap\":", f);
                break;
            case "d4":
                add("MaxForegroundFPS", f);
                add("MaxBackgroundFPS", "30");
                add("LimitForegroundFPS", "1");
                add("LimitBackgroundFPS", "1");
                break;
            case "wow":
                add("SET maxFPS", f);
                add("SET useMaxFPS", "1");
                break;
            case "227300":
                add("uset t_limit_fps", f);
                add("uset t_limit_fps_inactive", "30");
                break;
            case "cy":
                add("MaximumFPS_OnOff", "true");
                add("MaximumFPS_Value", f);
                break;
        }
        return d;
    }

    static Regex Pattern(Title t, string key)
    {
        if (t.ID == "cy")
            return new Regex(
                "(\\\"name\\\"\\s*:\\s*\\\""
                    + key
                    + "\\\"[^{}]*?\\\"value\\\"\\s*:\\s*)(true|false|[0-9]+)(?=\\s*[,}])"
            );
        return new Regex(
            "(?m)^([ \\t]*"
                + Regex.Escape(key)
                + "[ \\t]*\\\"?)([0-9.]+|true|false)(?=\\\"?,?[ \\t]*\\r?$)"
        );
    }

    static Encoding enc = Encoding.GetEncoding(28591);

    static void Replace(string path, string before, string after)
    {
        if (before == after)
            return;
        string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(tmp, enc.GetBytes(after));
            if (enc.GetString(File.ReadAllBytes(path)) != before)
                throw new IOException("Game settings changed. Retry.");
            File.Replace(tmp, path, null);
        }
        finally
        {
            if (File.Exists(tmp))
                File.Delete(tmp);
        }
    }

    // Persist the old and proposed values before committing either kind of write.
    static void Journal(Title t, List<string> entries, int tier, int cap)
    {
        string tmp = Pending + "." + Guid.NewGuid().ToString("N");
        File.WriteAllLines(tmp, new[] { t.ID + "|" + tier + "|" + cap }.Concat(entries));
        File.Move(tmp, Pending);
    }

    public static void Apply(
        Title t,
        int tier,
        string testFile = null,
        int chosen = -1,
        bool dynamicResolution = false,
        int floor = 60
    )
    {
        if (Active || t.Running())
            throw new IOException("Game or previous session still open");
        if (t.Preview)
            return;
        int cap = chosen < 0 ? t.Caps[tier] : chosen;
        if (cap < 30 || cap > 240)
            throw new IOException("Invalid limit");
        var entries = new List<string>();
        if (t.FileMode)
        {
            string path = testFile ?? FileFor(t);
            string before = enc.GetString(File.ReadAllBytes(path)),
                after = before;
            if (testFile == null)
                File.Copy(path, Path.Combine(Root, t.ID + ".before-launch"), true);
            var fields = Fields(t, cap);
            if (t.ID == "2694490" && dynamicResolution)
            {
                fields.Add("use_dynamic_resolution=", "true");
                fields.Add(
                    "dynamic_resolution_fps=",
                    Math.Max(30, Math.Min(60, Math.Min(floor, cap))).ToString()
                );
            }
            foreach (var kv in fields)
            {
                var r = Pattern(t, kv.Key);
                var matches = r.Matches(after);
                if (matches.Count != 1)
                    throw new IOException("Check " + kv.Key + " in " + t.Name);
                string old = matches[0].Groups[2].Value;
                if (old == kv.Value)
                    continue;
                entries.Add(kv.Key + "|" + old + "|" + kv.Value);
                after = r.Replace(after, m => m.Groups[1].Value + kv.Value);
            }
            if (t.Running())
                throw new IOException("Game started elsewhere");
            Journal(t, entries, tier, cap);
            Replace(path, before, after);
        }
        else
            using (var d = new Driver(t.Exe[0]))
            {
                foreach (uint k in new[] { Driver.Fps, Driver.Background })
                {
                    int old = d.Value(k);
                    int next = k == Driver.Fps ? cap : 30;
                    if (old != -1)
                        throw new IOException("Custom NVIDIA limit found. Use normal launch.");
                    entries.Add(k + "|-1|" + next);
                    d.Update(k, next);
                }
                Journal(t, entries, tier, cap);
                d.Save();
                using (var check = new Driver(t.Exe[0]))
                    if (check.Value(Driver.Fps) != cap || check.Value(Driver.Background) != 30)
                        throw new IOException("NVIDIA readback failed");
            }
    }

    public static string Undo(string testFile = null)
    {
        if (!Active)
            return "No temporary changes";
        var t = Current;
        // The isolated INI fixture shares a game ID but never points to its live settings.
        bool fixture =
            LocalData.Testing
            && testFile == Path.Combine(LocalData.Root, "fixture.ini")
            && t.FileMode;
        if (!fixture && t.Running())
            throw new IOException("Waiting for game to close");
        var rows = File.ReadAllLines(Pending).Skip(1).Select(l => l.Split('|')).ToArray();
        if (
            rows.Any(row => row.Length != 3)
            || rows.Select(r => r[0]).Distinct().Count() != rows.Length
        )
            throw new IOException("Invalid recovery entries. Changes were left untouched.");
        int kept = 0;
        if (t.FileMode)
        {
            string path = testFile ?? FileFor(t);
            string before = enc.GetString(File.ReadAllBytes(path)),
                after = before;
            foreach (var row in rows)
            {
                if (
                    (
                        !Fields(t, 60).ContainsKey(row[0])
                        && !(
                            t.ID == "2694490"
                            && (
                                row[0] == "use_dynamic_resolution="
                                || row[0] == "dynamic_resolution_fps="
                            )
                        )
                    ) || !Regex.IsMatch(row[1], "^([0-9.]+|true|false)$")
                )
                    throw new IOException("Invalid recovery entry");
                var r = Pattern(t, row[0]);
                var matches = r.Matches(after);
                if (matches.Count == 0)
                {
                    kept++;
                    continue;
                }
                if (matches.Count > 1)
                    throw new IOException("Duplicate setting " + row[0]);
                string value = matches[0].Groups[2].Value;
                // Preserve any subsequent edit made by the game or user.
                if (value == row[2])
                    after = r.Replace(after, m => m.Groups[1].Value + row[1]);
                else if (value != row[1])
                    kept++;
            }
            Replace(path, before, after);
        }
        else
            using (var d = new Driver(t.Exe[0]))
            {
                var clear = new List<uint>();
                foreach (var row in rows)
                {
                    uint k = uint.Parse(row[0]);
                    if (k != Driver.Fps && k != Driver.Background)
                        throw new IOException("Unknown recovery key");
                    int v = d.Value(k);
                    if (v == int.Parse(row[2]))
                    {
                        d.Update(k, -1);
                        clear.Add(k);
                    }
                    else if (v != -1)
                        kept++;
                }
                if (clear.Count > 0)
                {
                    d.Save();
                    using (var verify = new Driver(t.Exe[0]))
                        foreach (uint k in clear)
                            if (verify.Value(k) != -1)
                                throw new IOException("NVIDIA restore pending");
                }
            }
        File.Delete(Pending);
        return kept == 0 ? "Session restored" : "Restored · preserved custom changes";
    }
}
