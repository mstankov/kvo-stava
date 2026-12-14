using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace KvoStava;

internal static class Catalog
{
    public static string Steam
    {
        get
        {
            string path = null;
            TryRead(() =>
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
                path = key?.GetValue("SteamPath") as string;
            });
            return path
                ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                    "Steam"
                );
        }
    }
    private static string Extras => Path.Combine(LocalData.Root, "games.json");

    public static string DotaSettings()
    {
        var userRoot = Path.Combine(Steam, "userdata");
        var configs = Directory
            .GetDirectories(userRoot)
            .Select(user => Path.Combine(user, "570", "local", "cfg", "machine_convars.vcfg"))
            .Where(File.Exists)
            .ToArray();
        if (configs.Length != 1)
            throw new IOException(
                "Could not identify a unique Dota settings file. Use Launch unchanged."
            );
        return configs[0];
    }

    internal static string ReadField(string content, string key)
    {
        var match = Regex.Match(
            content,
            "\"" + key + "\"\\s*\"([^\"\\r\\n]+)\"",
            RegexOptions.IgnoreCase,
            TimeSpan.FromSeconds(1)
        );
        return match.Groups[1].Value.Replace(@"\\", @"\");
    }

    internal static IEnumerable<string> Libraries()
    {
        var root = Path.Combine(Steam, "steamapps");
        yield return root;
        var file = Path.Combine(root, "libraryfolders.vdf");
        if (!File.Exists(file))
            yield break;
        foreach (var line in File.ReadLines(file))
        {
            var folder = ReadField(line, "path");
            if (Path.IsPathFullyQualified(folder) && !folder.StartsWith(@"\\"))
                yield return Path.Combine(folder, "steamapps");
        }
    }

    private static void TryRead(Action read)
    {
        try
        {
            read();
        }
        catch (Exception error)
            when (error
                    is IOException
                        or UnauthorizedAccessException
                        or System.Security.SecurityException
                        or ArgumentException
                        or JsonException
                        or KeyNotFoundException
                        or InvalidOperationException
                        or RegexMatchTimeoutException
            )
        {
            System.Diagnostics.Trace.WriteLine(error.Message);
        }
    }

    private static Title FromFile(string path, string label)
    {
        var id = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(path.ToUpperInvariant())
            )
        )[..16];
        return new Title(
            label,
            id,
            Path.GetFileNameWithoutExtension(path),
            DisplayInventory.Ceiling,
            120,
            60,
            0,
            "advice"
        )
        {
            CustomPath = path,
            Installed = true,
        };
    }

    private static bool IsExecutable(string path) =>
        !string.IsNullOrEmpty(path)
        && Path.IsPathFullyQualified(path)
        && !path.StartsWith(@"\\")
        && string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase)
        && File.Exists(path);

    public static void Add(string path)
    {
        if (!IsExecutable(path))
            throw new IOException("Select a local game executable.");
        var paths = File.Exists(Extras)
            ? JsonSerializer.Deserialize<string[]>(File.ReadAllText(Extras)) ?? []
            : Array.Empty<string>();
        SafeSave.Text(
            Extras,
            JsonSerializer.Serialize(paths.Append(path).Distinct(StringComparer.OrdinalIgnoreCase))
        );
    }

    // Rescans run off the UI thread. Never mutate the live launch/recovery definitions there.
    internal static Title[] ScanDetached() =>
        Scan(
            Title
                .Known.Select(t => new Title(
                    t.Name,
                    t.ID,
                    string.Join('|', t.Exe),
                    t.Caps[0],
                    t.Caps[1],
                    t.Caps[2],
                    t.Need,
                    t.FileMode ? "file"
                        : t.Preview ? "advice"
                        : "driver"
                ))
                .ToArray()
        );

    public static Title[] Scan() => Scan(Title.Known);

    static Title[] Scan(Title[] definitions)
    {
        if (LocalData.Testing)
        {
            foreach (var title in definitions)
                title.Installed = true;
            return definitions;
        }
        var titles = definitions.ToDictionary(t => t.ID);
        bool hasNvidiaProfiles = File.Exists(
            Path.Combine(Environment.SystemDirectory, "nvapi64.dll")
        );
        if (!hasNvidiaProfiles)
            foreach (var game in definitions.Where(game => !game.FileMode))
                game.Preview = true;
        foreach (var t in definitions)
            t.Installed = File.Exists(t.LaunchPath());
        TryRead(() =>
        {
            foreach (
                var dir in Libraries()
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Where(Directory.Exists)
            )
            {
                foreach (var file in Directory.EnumerateFiles(dir, "appmanifest_*.acf"))
                    TryRead(() =>
                    {
                        var acf = File.ReadAllText(file);
                        var id = ReadField(acf, "appid");
                        var name = ReadField(acf, "name");
                        var folder = ReadField(acf, "installdir");
                        if (
                            !uint.TryParse(id, out _)
                            || id == "228980"
                            || name.Length == 0
                            || folder.Length == 0
                            || !Directory.Exists(Path.Combine(dir, "common", folder))
                        )
                            return;
                        if (!titles.TryGetValue(id, out var game))
                            titles[id] = game = new Title(
                                name,
                                id,
                                "",
                                DisplayInventory.Ceiling,
                                120,
                                60,
                                0,
                                "advice"
                            );
                        game.Installed = true;
                    });
            }
        });
        TryRead(() =>
        {
            var epic = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                @"Epic\EpicGamesLauncher\Data\Manifests"
            );
            if (!Directory.Exists(epic))
                return;
            foreach (var file in Directory.EnumerateFiles(epic, "*.item"))
                TryRead(() =>
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(file));
                    var info = doc.RootElement;
                    var path = Path.Combine(
                        info.GetProperty("InstallLocation").GetString(),
                        info.GetProperty("LaunchExecutable").GetString()
                    );
                    if (!IsExecutable(path))
                        return;
                    var game = FromFile(
                        path,
                        info.GetProperty("DisplayName").GetString()
                            ?? Path.GetFileNameWithoutExtension(path)
                    );
                    titles[game.ID] = game;
                });
        });
        if (File.Exists(Extras))
            TryRead(() =>
            {
                foreach (
                    var path in JsonSerializer.Deserialize<string[]>(File.ReadAllText(Extras)) ?? []
                )
                {
                    if (!IsExecutable(path))
                        continue;
                    var game = FromFile(path, Path.GetFileNameWithoutExtension(path));
                    titles[game.ID] = game;
                }
            });
        // Retain unavailable definitions for recovery after a game is removed.
        return titles.Values.OrderByDescending(t => t.Installed).ToArray();
    }
}
