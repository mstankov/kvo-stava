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

partial class Meter
{
    [DllImport("nvml.dll")]
    static extern int nvmlInit_v2();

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

    static IntPtr handle;
    static long idle,
        total;
    public int Unity,
        Blender,
        Builds,
        GPU,
        CPU,
        Watts;
    public double Free,
        Ram,
        TotalRam,
        Capacity;
    public bool Valid;

    static Process[] FindProcesses(string name)
    {
        try
        {
            return Process.GetProcessesByName(name);
        }
        catch (Exception e)
            when (e
                    is UnauthorizedAccessException
                        or System.Security.SecurityException
                        or System.ComponentModel.Win32Exception
                        or InvalidOperationException
            )
        {
            System.Diagnostics.Trace.WriteLine(e.Message);
            return [];
        }
    }

    public static int Count(string name)
    {
        var all = FindProcesses(name);
        foreach (var p in all)
            p.Dispose();
        return all.Length;
    }

    public static Meter Sample()
    {
        var x = new Meter();
        x.Detail = Workload.Latest;
        foreach (var p in FindProcesses("Unity"))
            using (p)
            {
                try
                {
                    if (
                        p.MainWindowHandle != IntPtr.Zero
                        && p.MainModule.FileName.EndsWith(
                            @"\Editor\Unity.exe",
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                        x.Unity++;
                }
                catch (Exception error)
                {
                    System.Diagnostics.Trace.WriteLine(error.Message);
                }
            }
        x.Blender = Count("blender");
        x.Builds = Count("UnityShaderCompiler");
        long i,
            k,
            u;
        if (GetSystemTimes(out i, out k, out u))
        {
            long delta = k + u - total;
            if (total > 0 && delta > 0)
                x.CPU = (int)Math.Max(0, 100 - 100 * (i - idle) / delta);
            total = k + u;
            idle = i;
        }
        var bytes = new byte[64];
        bytes[0] = 64;
        if (GlobalMemoryStatusEx(bytes))
        {
            x.Ram = BitConverter.ToUInt64(bytes, 16) / 1073741824.0;
            x.TotalRam = BitConverter.ToUInt64(bytes, 8) / 1073741824.0;
        }
        try
        {
            if (handle == IntPtr.Zero)
            {
                nvmlInit_v2();
                nvmlDeviceGetHandleByIndex_v2(0, out handle);
            }
            Mem m;
            Rates r;
            uint w;
            if (
                handle != IntPtr.Zero
                && nvmlDeviceGetMemoryInfo(handle, out m) == 0
                && nvmlDeviceGetUtilizationRates(handle, out r) == 0
            )
            {
                x.Valid = true;
                uint temp;
                if (nvmlDeviceGetTemperature(handle, 0, out temp) == 0)
                    x.Temp = (int)temp;
                x.Free = m.free / 1073741824.0;
                x.Capacity = m.total / 1073741824.0;
                x.GPU = (int)r.gpu;
                if (nvmlDeviceGetPowerUsage(handle, out w) == 0)
                    x.Watts = (int)(w / 1000);
            }
            else
                handle = IntPtr.Zero;
        }
        catch (Exception error)
        {
            System.Diagnostics.Trace.WriteLine(error.Message);
        }
        return x;
    }

    public static string[] Names = { "Maximum", "Shared", "Heavy load" };

    public int Tier(Title t)
    {
        if (!Valid)
            return CPU >= 85 || Ram < 4 ? 2 : 1;
        if (
            Temp >= 85
            || Detail.Hot >= 3
            || GPU >= 65
            || CPU >= 85
            || Free < Math.Max(2, t.Need * .45)
            || Ram < 4
        )
            return 2;
        if (
            Temp >= 80
            || Detail.Hot >= 1
            || Detail.CreativeGPU >= 18
            || Detail.CreativeCPU >= 18
            || GPU >= 25
            || CPU >= 60
            || Free < t.Need + 1
            || Ram < 8
        )
            return 1;
        return 0;
    }

    public string Reason(Title t)
    {
        if (!Valid)
            return "GPU sensor unavailable · using CPU and memory only";
        if (Temp >= 85)
            return "GPU temperature is " + Temp + " °C";
        if (Detail.Hot >= 3)
            return "Several CPU threads are busy";
        if (GPU >= 65)
            return "GPU load is already at " + GPU + "%";
        if (CPU >= 85)
            return "CPU load is already at " + CPU + "%";
        if (Free < Math.Max(2, t.Need * .45))
            return "Only " + Free.ToString("0.0") + " GiB of video memory is free";
        if (Ram < 4)
            return "Less than 4 GiB of system memory is free";
        if (Temp >= 80)
            return "GPU temperature is " + Temp + " °C";
        if (Detail.Hot > 0)
            return "Sustained load on logical processors";
        if (Detail.CreativeGPU >= 18 || Detail.CreativeCPU >= 18)
            return "Active development workload";
        if (Ram < 8)
            return "Limited system memory";
        if (Free < t.Need + 1)
            return "Reduced VRAM headroom for this title";
        if (GPU >= 25 || CPU >= 60)
            return "Other apps are using the CPU or GPU";
        return "Enough headroom for the higher cap";
    }

    public static Meter Average(IEnumerable<Meter> history)
    {
        var a = history.ToArray();
        var x = (Meter)a.Last().MemberwiseClone();
        x.CPU = (int)a.Average(v => v.CPU);
        if (a.All(v => v.Valid))
        {
            x.GPU = (int)a.Average(v => v.GPU);
            x.Free = Math.Min(x.Free, a.Average(v => v.Free));
        }
        return x;
    }
}
