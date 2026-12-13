using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace KvoStava;

internal readonly record struct CommitReading(double UsedGiB, double LimitGiB)
{
    [StructLayout(LayoutKind.Sequential)]
    struct PerformanceInformation
    {
        public uint Size;
        public nuint CommitTotal,
            CommitLimit,
            CommitPeak,
            PhysicalTotal,
            PhysicalAvailable,
            SystemCache,
            KernelTotal,
            KernelPaged,
            KernelNonpaged,
            PageSize;
        public uint HandleCount,
            ProcessCount,
            ThreadCount;
    }

    [DllImport("psapi.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool GetPerformanceInfo(out PerformanceInformation data, uint length);

    internal static CommitReading? Read() =>
        GetPerformanceInfo(out var info, (uint)Marshal.SizeOf<PerformanceInformation>())
            ? FromPages(info.CommitTotal, info.CommitLimit, info.PageSize)
            : null;

    internal static CommitReading? FromPages(nuint used, nuint limit, nuint pageSize) =>
        limit == 0 || pageSize == 0
            ? null
            : new CommitReading(
                (double)used * pageSize / VideoAdapters.GiB,
                (double)limit * pageSize / VideoAdapters.GiB
            );
}

internal readonly record struct GpuEngineReading(string Kind, double Percent, int Engines)
{
    internal static string ReadKind(string instance)
    {
        const string marker = "_engtype_";
        int index = instance.LastIndexOf(marker, StringComparison.OrdinalIgnoreCase);
        return index < 0 || index + marker.Length == instance.Length
            ? null
            : instance[(index + marker.Length)..];
    }

    internal static GpuEngineReading[] Summarize(IEnumerable<Workload.EngineLoad> readings) =>
        readings
            .GroupBy(row => (row.Adapter, row.Node, row.Engine))
            .Select(engine =>
                (
                    Kind: engine
                        .Select(row => row.Kind)
                        .FirstOrDefault(kind => !string.IsNullOrWhiteSpace(kind))
                        ?? $"Engine {engine.Key.Engine}",
                    Percent: Math.Min(100, engine.Sum(row => row.Percent))
                )
            )
            .GroupBy(engine => engine.Kind, StringComparer.OrdinalIgnoreCase)
            .Select(group => new GpuEngineReading(
                group.Key,
                group.Max(engine => engine.Percent),
                group.Count()
            ))
            .OrderBy(row => row.Kind, StringComparer.OrdinalIgnoreCase)
            .ToArray();
}

internal sealed record DiskHealthReading(string Name, string Health, string Operational);

internal static class WindowsDiskHealth
{
    // The local Storage provider runs at the current user's permission level.
    const string Command = """
        $ErrorActionPreference = 'Stop'
        [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
        Import-Module (Join-Path $PSHOME 'Modules\Storage\Storage.psd1')
        $rows = @(Storage\Get-PhysicalDisk | ForEach-Object {
          @{ Name = [string]$_.FriendlyName; Health = [string]$_.HealthStatus; Operational = ($_.OperationalStatus -join ', ') }
        })
        ConvertTo-Json -InputObject $rows -Compress
        """;

    internal static async Task<DiskHealthReading[]> Read()
    {
        var executable = Path.Combine(
            Environment.SystemDirectory,
            @"WindowsPowerShell\v1.0\powershell.exe"
        );
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            WorkingDirectory = Environment.SystemDirectory,
        };
        foreach (
            var arg in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-Command", Command }
        )
            start.ArgumentList.Add(arg);
        try
        {
            using var process = Process.Start(start);
            if (process == null)
                return [];
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var error = process.StandardError.ReadToEndAsync(timeout.Token);
            try
            {
                await Task.WhenAll(process.WaitForExitAsync(timeout.Token), output, error)
                    .ConfigureAwait(false);
                return process.ExitCode == 0 ? Parse(await output.ConfigureAwait(false)) : [];
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
                return [];
            }
        }
        catch (Exception e)
            when (e
                    is IOException
                        or Win32Exception
                        or InvalidOperationException
                        or UnauthorizedAccessException
            )
        {
            return [];
        }
    }

    internal static DiskHealthReading[] Parse(string output)
    {
        try
        {
            return JsonSerializer
                .Deserialize<DiskHealthReading[]>(output)
                ?.Where(row => row != null && !string.IsNullOrWhiteSpace(row.Name))
                .ToArray()
                ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
