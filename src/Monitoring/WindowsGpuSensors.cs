using System;
using System.Runtime.InteropServices;

namespace KvoStava;

internal sealed record WindowsGpuReading(int? Celsius, uint? MemoryMHz, uint? MainFanRpm);

internal static class WindowsGpuSensors
{
    const uint PhysicalAdapterCount = 30;
    const uint AdapterPerfData = 62;
    const uint AdapterPerfCaps = 63;

    [StructLayout(LayoutKind.Sequential)]
    struct OpenAdapter
    {
        public uint LuidLow,
            LuidHigh,
            Handle;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Query
    {
        public uint Handle,
            Type;
        public IntPtr Buffer;
        public uint Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PerformanceData
    {
        public uint Node;
        public ulong MemoryHertz,
            MaxMemoryHertz,
            MaxOverclockMemoryHertz,
            MemoryBandwidth,
            PcieBandwidth;
        public uint FanRpm,
            PowerPercentageTenths,
            TemperatureTenths;
        public byte PowerState;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PerformanceCaps
    {
        public uint Node;
        public ulong MaxMemoryBandwidth,
            MaxPcieBandwidth;
        public uint MaxFanRpm,
            MaxTemperatureTenths,
            WarningTemperatureTenths;
    }

    [DllImport("gdi32.dll", ExactSpelling = true)]
    static extern int D3DKMTOpenAdapterFromLuid(ref OpenAdapter adapter);

    [DllImport("gdi32.dll", ExactSpelling = true)]
    static extern int D3DKMTQueryAdapterInfo(in Query query);

    [DllImport("gdi32.dll", ExactSpelling = true)]
    static extern int D3DKMTCloseAdapter(in uint handle);

    sealed record Sample(VideoAdapterId Id, DateTimeOffset Time, WindowsGpuReading Reading);

    static volatile Sample latest;

    internal static WindowsGpuReading Current(VideoAdapterId? id, DateTimeOffset time)
    {
        var sample = latest;
        return
            sample != null && id == sample.Id && (time - sample.Time).Duration().TotalSeconds < 12
            ? sample.Reading
            : null;
    }

    static T? Get<T>(uint handle, uint type, T input)
        where T : struct
    {
        int size = Marshal.SizeOf<T>();
        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(input, buffer, false);
            return
                D3DKMTQueryAdapterInfo(
                    new Query
                    {
                        Handle = handle,
                        Type = type,
                        Buffer = buffer,
                        Size = (uint)size,
                    }
                ) == 0
                ? Marshal.PtrToStructure<T>(buffer)
                : null;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    internal static WindowsGpuReading Read(VideoAdapterId id, DateTimeOffset time)
    {
        var previous = latest;
        if (
            previous != null
            && previous.Id == id
            && (time - previous.Time).Duration().TotalSeconds < (previous.Reading == null ? 45 : 5)
        )
            return previous.Reading;
        var reading = ReadAdapter(id);
        latest = new Sample(id, time, reading);
        return reading;
    }

    static WindowsGpuReading ReadAdapter(VideoAdapterId id)
    {
        var adapter = new OpenAdapter { LuidLow = id.Low, LuidHigh = id.High };
        try
        {
            if (D3DKMTOpenAdapterFromLuid(ref adapter) != 0)
                return null;
            try
            {
                if (
                    Get(adapter.Handle, PhysicalAdapterCount, 0u) != 1
                    || Get(adapter.Handle, AdapterPerfData, default(PerformanceData))
                        is not { } data
                )
                    return null;
                var caps = Get(adapter.Handle, AdapterPerfCaps, default(PerformanceCaps));
                return Decode(
                    data.TemperatureTenths,
                    data.MemoryHertz,
                    data.FanRpm,
                    caps is { MaxFanRpm: > 0 }
                );
            }
            finally
            {
                D3DKMTCloseAdapter(adapter.Handle);
            }
        }
        catch (Exception e) when (e is EntryPointNotFoundException or DllNotFoundException)
        {
            return null;
        }
    }

    internal static WindowsGpuReading Decode(
        uint tenths,
        ulong memoryHertz,
        uint fanRpm,
        bool fanAvailable
    )
    {
        int? celsius = tenths is >= 100 and < 1500 ? (int)Math.Round(tenths / 10d) : null;
        uint? memory = memoryHertz is >= 1000000 and <= 20000000000
            ? (uint)(memoryHertz / 1000000)
            : null;
        uint? fan = fanAvailable && fanRpm <= 12000 ? fanRpm : null;
        return celsius != null || memory != null || fan != null
            ? new WindowsGpuReading(celsius, memory, fan)
            : null;
    }
}
