using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Microsoft.VisualBasic.FileIO;

namespace KvoStava;

// Optional user-selected PresentMon console. Keep measurements separate from launch decisions.
internal static class PresentMon
{
    static string Config => Path.Combine(LocalData.Root, "presentmon.txt");
    public static bool Enabled => File.Exists(Config);

    public static void Disconnect() => File.Delete(Config);

    static string Digest(string path)
    {
        using var input = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(input));
    }

    public static void Connect(string path)
    {
        if (
            !Path.IsPathFullyQualified(path)
            || path.StartsWith(@"\\")
            || !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
        )
            throw new IOException("Choose a local PresentMon executable.");
        File.WriteAllLines(Config, [path, Digest(path)]);
    }

    public static Timing Capture(int pid)
    {
        var config = File.ReadAllLines(Config);
        if (config.Length != 2 || Digest(config[0]) != config[1])
            throw new IOException("PresentMon changed. Reconnect in settings.");
        var token = Guid.NewGuid().ToString("N");
        var csv = Path.Combine(Path.GetTempPath(), token + ".csv");
        var start = new ProcessStartInfo(config[0])
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(config[0]),
        };
        foreach (
            var arg in new[]
            {
                "--process_id",
                pid.ToString(CultureInfo.InvariantCulture),
                "--session_name",
                "Kvo" + token,
                "--timed",
                "10",
                "--terminate_after_timed",
                "--v1_metrics",
                "--output_file",
                csv,
            }
        )
            start.ArgumentList.Add(arg);
        try
        {
            using var process = Process.Start(start);
            var timer = Stopwatch.StartNew();
            bool focused = true;
            while (!process.WaitForExit(200))
            {
                focused &= Timing.Foreground() == pid;
                if (timer.Elapsed.TotalSeconds > 25)
                {
                    process.Kill();
                    process.WaitForExit(3000);
                    throw new IOException("PresentMon timed out");
                }
            }
            if (!focused)
                throw new IOException("Focus changed · sample discarded");
            if (process.ExitCode != 0 || !File.Exists(csv))
                throw new IOException("PresentMon failed. Check console permissions.");
            return Parse(csv, pid);
        }
        finally
        {
            if (File.Exists(csv))
                File.Delete(csv);
        }
    }

    public static Timing Parse(string csv, int pid)
    {
        using var reader = new TextFieldParser(csv);
        reader.SetDelimiters(",");
        var header = reader.ReadFields() ?? [];
        int process = Array.IndexOf(header, "ProcessID"),
            chain = Array.IndexOf(header, "SwapChainAddress"),
            stamp = Array.IndexOf(header, "TimeInSeconds"),
            interval = Array.IndexOf(header, "MsBetweenPresents");
        if (Math.Min(Math.Min(process, chain), Math.Min(stamp, interval)) < 0)
            return null;
        var groups = new Dictionary<string, Dictionary<long, double>>();
        while (!reader.EndOfData)
        {
            var row = reader.ReadFields();
            if (
                row == null
                || row.Length < header.Length
                || !int.TryParse(row[process], out int id)
                || id != pid
            )
                continue;
            if (
                !double.TryParse(
                    row[stamp],
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out double seconds
                ) || !double.IsFinite(seconds)
            )
                continue;
            if (
                !double.TryParse(
                    row[interval],
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out double ms
                ) || !(ms > 0 && ms < 60000)
            )
                continue;
            if (!groups.TryGetValue(row[chain], out var frames))
                groups[row[chain]] = frames = new();
            frames[(long)(seconds * Stopwatch.Frequency)] = ms;
        }
        var main = groups.Values.MaxBy(g => g.Count);
        return main == null ? null : Timing.Analyze(main);
    }
}
