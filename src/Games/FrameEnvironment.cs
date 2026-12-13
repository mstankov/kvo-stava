using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace KvoStava;

internal sealed record FrameEnvironment(string Key)
{
    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();

    internal static bool PrimaryForeground()
    {
        var window = GetForegroundWindow();
        return window != IntPtr.Zero && Forms.Screen.FromHandle(window).Primary;
    }

    internal static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    internal string LearningKey(Policy policy) =>
        Hash(
            $"{Key}|{policy.Intent}|{policy.Top}|{policy.Min}|{policy.Protect}|{policy.Eco}|{policy.Dynamic}"
        );

    internal static FrameEnvironment Observe(Title title, Meter meter)
    {
        if (
            !title.FileMode
            || meter.Adapter is not { DriverVersion.Length: > 0, DeviceId: > 0 } gpu
            || meter.AdapterCount < 1
        )
            return null;
        try
        {
            // Learn on the primary display, with other active displays included in the context.
            string primary = Forms.Screen.PrimaryScreen?.DeviceName;
            var screens = DisplayInventory
                .Connected()
                .OrderBy(p => p.device, StringComparer.Ordinal)
                .ToArray();
            if (
                primary == null
                || !screens.Any(p => p.device == primary)
                || screens.Any(p => !p.ModeKnown || p.RefreshHz <= 0)
            )
                return null;
            string layout = string.Join(
                "|",
                screens.Select(p =>
                    $"{p.device}|{p.Identity}|{p.Width}|{p.Height}|{p.RefreshHz}|{p.HDR}"
                )
            );
            using var cpu = Registry.LocalMachine.OpenSubKey(
                @"HARDWARE\DESCRIPTION\System\CentralProcessor\0"
            );
            if (cpu?.GetValue("ProcessorNameString") is not string processor)
                return null;

            string build = SteamBuild(title) ?? LocalBuild(title);
            if (build == null)
                return null;
            using var input = File.OpenRead(Session.FileFor(title));
            string config = Convert.ToHexString(SHA256.HashData(input));

            return new(
                Hash(
                    string.Join(
                        "|",
                        title.ID,
                        build,
                        config,
                        gpu.VendorId,
                        gpu.DeviceId,
                        gpu.Name,
                        gpu.DriverVersion,
                        gpu.DedicatedBytes,
                        gpu.Integrated,
                        processor,
                        Environment.ProcessorCount,
                        primary,
                        layout,
                        meter.SystemContext?.Battery?.OnAc,
                        meter.SystemContext?.Battery?.BatterySaver
                    )
                )
            );
        }
        catch (Exception error)
            when (error
                    is IOException
                        or UnauthorizedAccessException
                        or System.ComponentModel.Win32Exception
                        or System.Security.SecurityException
            )
        {
            System.Diagnostics.Trace.WriteLine(error);
            return null;
        }
    }

    static string LocalBuild(Title title)
    {
        string launch = title.LaunchPath();
        if (!Path.IsPathFullyQualified(launch))
            return null;
        var executable = title
            .Exe.Select(name => Path.Combine(Path.GetDirectoryName(launch), name + ".exe"))
            .FirstOrDefault(File.Exists);
        if (executable == null)
            return null;
        var file = new FileInfo(executable);
        return $"{file.Length}|{file.LastWriteTimeUtc.Ticks}";
    }

    static string SteamBuild(Title title)
    {
        if (!uint.TryParse(title.ID, out _))
            return null;
        var manifest = Catalog
            .Libraries()
            .Select(dir => Path.Combine(dir, $"appmanifest_{title.ID}.acf"))
            .FirstOrDefault(File.Exists);
        if (manifest == null)
            return null;
        var id = Catalog.ReadField(File.ReadAllText(manifest), "buildid");
        return id.Length > 0 ? id : null;
    }
}
