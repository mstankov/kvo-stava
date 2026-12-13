using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;

namespace KvoStava;

internal static partial class Desktop
{
    static void RunBenchmark()
    {
        string scenario = Environment.GetEnvironmentVariable("KVO_BENCH_SCENARIO") ?? "hidden";
        string output = Environment.GetEnvironmentVariable("KVO_BENCH_RESULT")
            ?? Path.Combine(LocalData.Root, "benchmark.json");
        var supported = new[]
        {
            "hidden",
            "dashboard",
            "thin",
            "compact",
            "gaming",
            "work",
            "logging",
            "navigation",
            "combined",
        };
        if (!supported.Contains(scenario, StringComparer.Ordinal))
            throw new ArgumentException("Unknown benchmark scenario.");
        int seconds = int.TryParse(
            Environment.GetEnvironmentVariable("KVO_BENCH_SECONDS"),
            out int value
        )
            ? Math.Clamp(value, 9, 600)
            : 20;
        using var process = Process.GetCurrentProcess();
        process.Refresh();
        double launchMs = (DateTime.Now - process.StartTime).TotalMilliseconds;
        const double MiB = 1048576d;
        double initialWorkingMb = process.WorkingSet64 / MiB;
        double initialPrivateMb = process.PrivateMemorySize64 / MiB;
        double initialManagedMb = GC.GetTotalMemory(false) / MiB;
        var setup = Stopwatch.StartNew();
        measureMotion = scenario == "combined";
        motion = measureMotion;
        Window view = null;
        if (scenario is "dashboard" or "logging" or "navigation" or "combined")
            view = dashboard;
        else if (scenario != "hidden")
        {
            view = widget;
            widget.Height = scenario switch
            {
                "thin" => ThinWidgetHeight,
                "compact" => compactHeight,
                _ => fullHeight,
            };
            layout = scenario == "work" ? 0 : 1;
            LayoutHud();
        }
        if (view != null)
        {
            view.ShowActivated = false;
            view.WindowStartupLocation = WindowStartupLocation.Manual;
            view.Left = -9000;
            view.Top = -9000;
            view.Show();
            view.UpdateLayout();
        }
        if (scenario == "combined")
        {
            widget.ShowActivated = false;
            widget.WindowStartupLocation = WindowStartupLocation.Manual;
            widget.Left = widget.Top = -9000;
            widget.Height = fullHeight;
            LayoutHud();
            widget.Show();
            widget.UpdateLayout();
        }
        if (scenario is "logging" or "combined")
            DiagnosticsLog.Enable(true);
        alerts = false;

        Refresh();
        PaintWidget();
        UpdateMood();
        dashboard.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
        setup.Stop();

        var watch = Stopwatch.StartNew();
        var frame = new DispatcherFrame();
        var updates = new List<double>();
        var delays = new List<double>();
        const int Warmup = 6;
        int ticks = 0;
        double previousTickMs = 0;
        long peakWorking = 0;
        long peakPrivate = 0;
        TimeSpan cpu = default;
        double start = 0;
        long allocated = 0;
        uint? faults = null;
        int[] route = [0, 4, 7, 6, 2, 5];
        int navigations = 0;
        bool measuring = false;
        Exception failure = null;

        void Tick(object sender, EventArgs e)
        {
            try
            {
                double now = watch.Elapsed.TotalMilliseconds;
                if (!measuring && now >= Warmup * 1000)
                {
                    process.Refresh();
                    cpu = process.TotalProcessorTime;
                    if (WindowsProcessMetrics.SelfSampled)
                        faults = WindowsProcessMetrics.SelfHardFaults;
                    allocated = GC.GetTotalAllocatedBytes(false);
                    peakWorking = process.WorkingSet64;
                    peakPrivate = process.PrivateMemorySize64;
                    start = now;
                    measuring = true;
                }
                if (measuring)
                    delays.Add(
                        Math.Max(0, now - previousTickMs - timer.Interval.TotalMilliseconds)
                    );
                previousTickMs = now;
                WidgetTick();
                if (++ticks % 12 == 0)
                {
                    long tick = Stopwatch.GetTimestamp();
                    Sample();
                    DiagnosticsLog.Queue(data, null);
                    Detect();
                    TrackIssues();
                    RecordChart();
                    if (scenario is "navigation" or "combined")
                    {
                        int destination = route[navigations++ % route.Length];
                        Tab(destination);
                        dashboard.UpdateLayout();
                        if (page != destination)
                            throw new InvalidOperationException("Navigation failed");
                    }
                    if (dashboard.IsVisible)
                        Refresh();
                    PaintWidget();
                    UpdateMood();
                    if (measuring)
                    {
                        updates.Add(Stopwatch.GetElapsedTime(tick).TotalMilliseconds);
                        process.Refresh();
                        peakWorking = Math.Max(peakWorking, process.WorkingSet64);
                        peakPrivate = Math.Max(peakPrivate, process.PrivateMemorySize64);
                    }
                }
                if (measuring && now >= start + seconds * 1000)
                    frame.Continue = false;
            }
            catch (Exception error)
            {
                failure = error;
                frame.Continue = false;
            }
        }

        timer.Tick += Tick;
        timer.Start();
        try
        {
            Dispatcher.PushFrame(frame);
        }
        finally
        {
            timer.Stop();
            timer.Tick -= Tick;
            view?.Hide();
            if (scenario == "combined")
                widget.Hide();
        }
        if (failure != null)
            throw new InvalidOperationException("Benchmark update failed.", failure);
        double elapsed = (watch.Elapsed.TotalMilliseconds - start) / 1000;
        process.Refresh();
        double cpuMs = (process.TotalProcessorTime - cpu).TotalMilliseconds;
        var result = new
        {
            Scenario = scenario,
            Animations = CanAnimate,
            ResidentBudgetActive = ResidentBudget.Active,
            ObservedHardFaults = WindowsProcessMetrics.SelfHardFaults - faults,
            TimestampUtc = DateTime.UtcNow,
            OsVersion = Environment.OSVersion.Version.ToString(),
            Version = typeof(Desktop).Assembly.GetName().Version?.ToString(),
            LogicalProcessors = Environment.ProcessorCount,
            WarmupSeconds = Warmup,
            MeasuredSeconds = elapsed,
            StartupMilliseconds = launchMs,
            ViewSetupMilliseconds = setup.Elapsed.TotalMilliseconds,
            StartupWorkingMiB = initialWorkingMb,
            StartupPrivateMiB = initialPrivateMb,
            StartupManagedEstimateMiB = initialManagedMb,
            EndWorkingMiB = process.WorkingSet64 / MiB,
            EndPrivateMiB = process.PrivateMemorySize64 / MiB,
            PeakSampledWorkingMiB = Math.Max(peakWorking, process.WorkingSet64) / MiB,
            PeakSampledPrivateMiB = Math.Max(peakPrivate, process.PrivateMemorySize64) / MiB,
            LifetimePeakWorkingMiB = process.PeakWorkingSet64 / MiB,
            EndManagedEstimateMiB = GC.GetTotalMemory(false) / MiB,
            EndGcCommittedMiB = GC.GetGCMemoryInfo().TotalCommittedBytes / MiB,
            ManagedAllocationMiBPerSecond = (GC.GetTotalAllocatedBytes(false) - allocated)
                / (MiB * elapsed),
            CpuPercent = cpuMs / (10 * elapsed * Environment.ProcessorCount),
            NavigationSteps = navigations,
            UiUpdates = updates.Count,
            UiUpdateP95Milliseconds = BenchmarkP95(updates),
            TimerDelayP95Milliseconds = BenchmarkP95(delays),
            Logging = scenario is "logging" or "combined",
            Offscreen = true,
        };
        File.WriteAllText(
            output,
            JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true })
        );
    }

    static double? BenchmarkP95(List<double> values)
    {
        if (values.Count == 0)
            return null;
        values.Sort();
        return values[(int)Math.Ceiling(values.Count * .95) - 1];
    }
}
