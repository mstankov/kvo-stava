using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace KvoStava;

partial class Meter
{
    [DllImport("nvml.dll")]
    static extern int nvmlInit_v2();

    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetCount_v2(out uint count);

    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d);

    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetMemoryInfo(IntPtr d, out Mem m);

    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetUtilizationRates(IntPtr d, out Rates r);

    [DllImport("nvml.dll")]
    static extern int nvmlDeviceGetPowerUsage(IntPtr d, out uint mw);

    [DllImport("kernel32.dll")]
    static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    [DllImport("kernel32.dll")]
    static extern bool GlobalMemoryStatusEx([In, Out] byte[] bytes);

    struct Mem
    {
        public ulong total,
            free,
            used;
    }

    struct Rates
    {
        public uint gpu,
            mem;
    }

    static DateTime nextNvmlDiscovery;
    static IntPtr nvmlSingleDevice;
    static long idle,
        total;
    public int GPU,
        CPU,
        Watts;
    public double Free,
        Ram,
        TotalRam,
        Capacity;
    public bool Valid,
        CpuAvailable;
    internal VideoAdapter Adapter;
    internal int AdapterCount;
    internal string GpuSource;
    internal string VramSource;
    internal SystemContext SystemContext = new();
    internal bool RamAvailable => TotalRam > 0;
    internal bool VramAvailable => Capacity > 0;
    internal int? GpuTemperature => Temp > 0 ? Temp : null;
    internal string GpuTemperatureSource { get; private set; }
    internal int? GpuPower { get; private set; }
    internal IntPtr SensorDevice { get; private set; }

    public static Meter Sample()
    {
        var x = new Meter { Detail = Workload.Latest };
        x.Adapter = x.Detail.Adapter;
        x.AdapterCount = x.Detail.AdapterCount;
        if (DateTime.UtcNow - x.Detail.ReadAt < TimeSpan.FromSeconds(15))
        {
            x.SystemContext = x.Detail.SystemContext;
            x.ApplyWindows();
        }
        x.SystemContext = x.SystemContext with { Battery = SystemContext.ReadBattery() };
        long i,
            k,
            u;
        if (GetSystemTimes(out i, out k, out u))
        {
            long delta = k + u - total;
            x.CpuAvailable = total > 0 && delta > 0 && i >= idle;
            if (x.CpuAvailable)
                x.CPU = (int)Math.Clamp(100 - 100 * (i - idle) / delta, 0, 100);
            total = k + u;
            idle = i;
        }
        var bytes = new byte[64];
        bytes[0] = 64;
        if (GlobalMemoryStatusEx(bytes))
        {
            x.Ram = BitConverter.ToUInt64(bytes, 16) / VideoAdapters.GiB;
            x.TotalRam = BitConverter.ToUInt64(bytes, 8) / VideoAdapters.GiB;
        }
        x.ApplyNvml();
        var time = DateTimeOffset.Now;
        if (
            x.Temp == 0
            && WindowsGpuSensors.Current(x.Adapter?.Luid, time)?.Celsius is int temperature
        )
        {
            x.Temp = temperature;
            x.GpuTemperatureSource = "Windows";
        }
        var board = BoardSensors.Latest;
        if (
            x.Temp == 0
            && x.AdapterCount == 1
            && BoardSensors.SingleGpuTemperature(board, time) is int boardTemperature
        )
        {
            x.Temp = boardTemperature;
            x.GpuTemperatureSource = board?.Source;
        }
        return x;
    }

    void ApplyWindows()
    {
        if (Detail.AdapterGpu is double gpu)
        {
            GPU = (int)Math.Round(gpu);
            Valid = true;
            GpuSource = "Windows";
        }
        if (Detail.AdapterFree is double free)
        {
            Free = free;
            Capacity = Adapter.DedicatedBytes / VideoAdapters.GiB;
            VramSource = "Windows";
        }
    }

    static IntPtr SingleNvmlDevice()
    {
        if (DateTime.UtcNow < nextNvmlDiscovery)
            return nvmlSingleDevice;
        nextNvmlDiscovery = DateTime.UtcNow.AddSeconds(30);
        try
        {
            nvmlSingleDevice = IntPtr.Zero;
            if (!nvmlReady)
                nvmlReady = nvmlInit_v2() == 0;
            if (
                nvmlReady
                && nvmlDeviceGetCount_v2(out uint count) == 0
                && count == 1
                && nvmlDeviceGetHandleByIndex_v2(0, out var device) == 0
            )
                nvmlSingleDevice = device;
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException)
        {
            System.Diagnostics.Trace.WriteLine(error.Message);
        }
        return nvmlSingleDevice;
    }

    static bool nvmlReady;

    void ApplyNvml()
    {
        if (
            Adapter != null
            && (Adapter.VendorId != VideoAdapters.Nvidia || Detail.NvidiaAdapterCount != 1)
        )
            return;
        var device = SingleNvmlDevice();
        if (device == IntPtr.Zero)
            return;
        var name = AdapterName(device);
        // DXGI can omit a compute-only NVIDIA device. Match the names as well as the unique counts.
        if (
            Adapter is { } adapter
            && (
                string.IsNullOrEmpty(name)
                || !adapter.Name.Equals(name, StringComparison.OrdinalIgnoreCase)
            )
        )
            return;
        if (Adapter == null)
        {
            Adapter = new VideoAdapter(null, name ?? "NVIDIA GPU", VideoAdapters.Nvidia, 0, false);
            AdapterCount = 1;
        }
        SensorDevice = device;
        try
        {
            if (nvmlDeviceGetUtilizationRates(device, out Rates rates) == 0 && rates.gpu <= 100)
            {
                GPU = (int)rates.gpu;
                Valid = true;
                GpuSource = "NVML";
            }
            if (
                Adapter.Integrated != true
                && nvmlDeviceGetMemoryInfo(device, out Mem mem) == 0
                && mem.total > 0
                && mem.free <= mem.total
            )
            {
                Free = mem.free / VideoAdapters.GiB;
                Capacity = mem.total / VideoAdapters.GiB;
                VramSource = "NVML";
            }
            if (nvmlDeviceGetTemperature(device, 0, out uint temp) == 0 && temp is > 0 and < 150)
            {
                Temp = (int)temp;
                GpuTemperatureSource = "NVML";
            }
            if (nvmlDeviceGetPowerUsage(device, out uint power) == 0)
                GpuPower = Watts = (int)(power / 1000);
        }
        catch (EntryPointNotFoundException error)
        {
            System.Diagnostics.Trace.WriteLine(error.Message);
        }
    }

    public static string[] Names = { "Maximum", "Shared", "Heavy load" };

    public int Tier(Title t)
    {
        if (
            Temp >= 85
            || Detail.Hot >= 3
            || Valid && GPU >= 65
            || CpuAvailable && CPU >= 85
            || VramAvailable && Free < Math.Max(2, t.Need * .45)
            || RamAvailable && Ram < 4
        )
            return 2;
        if (
            Temp >= 80
            || Detail.Hot >= 1
            || Detail.BackgroundGPU >= 18
            || Detail.BackgroundCPU >= 18
            || Valid && GPU >= 25
            || CpuAvailable && CPU >= 60
            || VramAvailable && Free < t.Need + 1
            || RamAvailable && Ram < 8
            || !CpuAvailable
            || !RamAvailable
            || !Valid
            || !VramAvailable
        )
            return 1;
        return 0;
    }

    public string Reason(Title t)
    {
        if (Temp >= 85)
            return "GPU temperature is " + Temp + " °C";
        if (Detail.Hot >= 3)
            return "Several CPU threads are busy";
        if (Valid && GPU >= 65)
            return "GPU load is already at " + GPU + "%";
        if (CpuAvailable && CPU >= 85)
            return "CPU load is already at " + CPU + "%";
        if (VramAvailable && Free < Math.Max(2, t.Need * .45))
            return "Only " + Free.ToString("0.0") + " GiB of video memory is free";
        if (RamAvailable && Ram < 4)
            return "Less than 4 GiB of system memory is free";
        if (Temp >= 80)
            return "GPU temperature is " + Temp + " °C";
        if (Detail.Hot > 0)
            return "Sustained load on logical processors";
        if (Detail.BackgroundGPU >= 18 || Detail.BackgroundCPU >= 18)
            return "Busy background app";
        if (RamAvailable && Ram < 8)
            return "Limited system memory";
        if (VramAvailable && Free < t.Need + 1)
            return "Reduced VRAM headroom for this title";
        if (Valid && GPU >= 25 || CpuAvailable && CPU >= 60)
            return "Other apps are using the CPU or GPU";
        if (Adapter?.Integrated == true)
            return "Graphics shares system memory";
        if (!Valid)
            return "GPU load unavailable";
        if (!VramAvailable)
            return "Dedicated video memory headroom unavailable";
        if (!RamAvailable || !CpuAvailable)
            return "CPU or RAM reading unavailable";
        return "Enough headroom for the higher cap";
    }

    public static Meter Average(IEnumerable<Meter> history)
    {
        var a = history.ToArray();
        var x = (Meter)a.Last().MemberwiseClone();
        if (x.CpuAvailable)
            x.CPU = (int)a.Where(v => v.CpuAvailable).Average(v => v.CPU);
        if (x.Valid)
            x.GPU = (int)
                a.Where(v => v.Valid && v.Adapter == x.Adapter && v.GpuSource == x.GpuSource)
                    .Average(v => v.GPU);
        if (x.VramAvailable)
            x.Free = Math.Min(
                x.Free,
                a.Where(v =>
                        v.VramAvailable && v.Adapter == x.Adapter && v.VramSource == x.VramSource
                    )
                    .Average(v => v.Free)
            );
        return x;
    }
}
