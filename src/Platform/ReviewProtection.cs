using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace KvoStava;

internal sealed class ReviewProtection(string path)
{
    static readonly string[] defaults =
    [
        "AfterFX",
        "Audition",
        "blender",
        "Code",
        "devenv",
        "Houdini",
        "Illustrator",
        "Krita",
        "maya",
        "obs64",
        "Photoshop",
        "Adobe Premiere Pro",
        "Rider64",
        "Resolve",
        "Unity",
        "UnityShaderCompiler",
        "UnrealEditor",
    ];

    static readonly StringComparer comparer = StringComparer.OrdinalIgnoreCase;
    HashSet<string> names = new(defaults, comparer);
    internal bool Readable { get; private set; } = true;
    internal IEnumerable<string> Names => names.Order(comparer);

    internal bool Contains(string name) => names.Contains(name);

    internal string DefaultText => string.Join(Environment.NewLine, defaults.Order(comparer));

    internal void Reload()
    {
        try
        {
            var stored = JsonSerializer.Deserialize<string[]>(File.ReadAllText(path));
            if (!TryNames(stored, out var saved))
                throw new JsonException("Invalid protected process names.");
            names = saved;
            Readable = true;
        }
        catch (FileNotFoundException)
        {
            names = new(defaults, comparer);
            Readable = true;
        }
        catch (Exception error)
            when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.WriteLine(error);
            Readable = false;
        }
    }

    internal string Save(string text)
    {
        if (
            !TryNames(
                text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries),
                out var saved
            )
        )
            return "Use one executable name per line, without a folder or wildcard.";
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(
                temporary,
                JsonSerializer.Serialize(
                    saved.Order(comparer),
                    new JsonSerializerOptions { WriteIndented = true }
                )
            );
            File.Move(temporary, path, true);
            names = saved;
            Readable = true;
            return null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.WriteLine(error);
            return "Could not save your app protection. Check access to the settings folder.";
        }
        finally
        {
            try
            {
                File.Delete(temporary);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                System.Diagnostics.Trace.WriteLine(error);
            }
        }
    }

    static bool TryNames(string[] lines, out HashSet<string> result)
    {
        result = new(comparer);
        if (lines == null)
            return false;
        foreach (var line in lines)
        {
            if (line == null)
                return false;
            string name = line.Trim();
            if (name.Length == 0)
                continue;
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                name = name[..^4].TrimEnd();
            if (
                string.IsNullOrEmpty(name)
                || name is "." or ".."
                || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            )
                return false;
            result.Add(name);
        }
        return true;
    }
}
