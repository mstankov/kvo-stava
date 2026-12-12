using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace KvoStava;

class Title
{
    public string Name,
        ID;
    public string[] Exe;
    public int[] Caps;
    public int Need;
    public bool FileMode,
        Preview;

    public Title(
        string name,
        string id,
        string exe,
        int a,
        int b,
        int c,
        int need,
        string mode = "driver"
    )
    {
        Name = name;
        ID = id;
        Exe = exe.Split('|');
        Caps = new[] { a, b, c };
        Need = need;
        FileMode = mode == "file";
        Preview = mode == "advice";
    }

    public override string ToString()
    {
        return Name;
    }

    public bool Running()
    {
        foreach (var name in Exe)
        {
            var matches = Process.GetProcessesByName(name);
            foreach (var match in matches)
                match.Dispose();
            if (matches.Length > 0)
                return true;
        }
        return false;
    }

    public bool Installed;
    public string CustomPath;
    public static readonly Title[] Known =
    {
        new Title(
            "World of Warships",
            "552990",
            "WorldOfWarships64|WorldOfWarships",
            237,
            180,
            120,
            5
        ),
        new Title(
            "Path of Exile 2",
            "2694490",
            "PathOfExileSteam|PathOfExile_x64Steam|PathOfExile|PathOfExile_x64",
            237,
            165,
            90,
            8,
            "file"
        ),
        new Title("Dota 2", "570", "dota2", 237, 237, 144, 4, "file"),
        new Title("Diablo II Resurrected", "d2", "D2R", 237, 180, 120, 6, "file"),
        new Title("Diablo IV", "d4", "Diablo IV", 237, 165, 90, 9, "file"),
        new Title("Euro Truck Simulator 2", "227300", "eurotrucks2", 180, 120, 90, 5, "file"),
        new Title("World of Warcraft", "wow", "Wow", 237, 180, 120, 6, "file"),
        new Title("Cyberpunk 2077", "cy", "Cyberpunk2077", 144, 90, 60, 10, "file"),
        new Title("GTA V Enhanced", "3240220", "GTA5_Enhanced", 180, 120, 75, 10),
        new Title("Forza Horizon 6", "2483190", "forzahorizon6", 237, 144, 90, 9),
        new Title("BeamNG.drive", "284160", "BeamNG.drive.x64|BeamNG.drive", 120, 90, 60, 7),
        new Title("Manor Lords", "1363080", "ManorLords-Win64-Shipping|ManorLords", 90, 60, 45, 7),
        new Title("It Takes Two", "1426210", "ItTakesTwo", 120, 90, 60, 5),
        new Title("PlateUp!", "1599600", "PlateUp", 90, 60, 60, 3),
        new Title("Windrose", "3041230", "Windrose-Win64-Shipping|Windrose", 90, 75, 60, 8),
        new Title("RoadCraft", "2104890", "Roadcraft - Retail", 90, 75, 60, 8, "advice"),
        new Title("Overcooked! 2", "728880", "Overcooked2", 90, 60, 60, 3, "advice"),
        new Title("Heroes of Newerth: Reborn", "hon", "hon|hon_x64", 237, 180, 120, 4, "advice"),
    };
    public static Title[] All = Catalog.Scan();

    public string LaunchPath()
    {
        if (CustomPath != null)
            return CustomPath;
        string games = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        switch (ID)
        {
            case "d2":
                return Path.Combine(
                    games,
                    @"Diablo II Resurrected\Diablo II Resurrected Launcher.exe"
                );
            case "d4":
                return Path.Combine(games, @"Diablo IV\Diablo IV Launcher.exe");
            case "wow":
                return Path.Combine(games, @"World of Warcraft\World of Warcraft Launcher.exe");
            case "cy":
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
                    @"Cyberpunk 2077 [GOG.com]\Cyberpunk 2077.lnk"
                );
            case "hon":
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    @"Juvio\Heroes of Newerth.lnk"
                );
            default:
                return "steam://rungameid/" + ID;
        }
    }

    public void Start()
    {
        if (!Installed)
            throw new IOException("Choose an installed game first.");
        var path = LaunchPath();
        var psi = new ProcessStartInfo(path) { UseShellExecute = true };
        if (!path.StartsWith("steam:"))
            psi.WorkingDirectory = Path.GetDirectoryName(path);
        Process.Start(psi);
    }
}
