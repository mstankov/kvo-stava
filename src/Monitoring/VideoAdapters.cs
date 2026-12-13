using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace KvoStava;

internal readonly record struct VideoAdapterId(uint High, uint Low);

internal sealed record VideoAdapter(
    VideoAdapterId? Luid,
    string Name,
    uint VendorId,
    ulong DedicatedBytes,
    bool? Integrated,
    string DriverVersion = null,
    uint DeviceId = 0
);

internal static partial class VideoAdapters
{
    internal const uint Nvidia = 0x10DE;
    internal const double GiB = 1073741824d;

    [StructLayout(LayoutKind.Sequential)]
    struct Luid
    {
        public uint Low;
        public uint High;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct AdapterDescription
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Description;
        public uint VendorId,
            DeviceId,
            SubSystemId,
            Revision;
        public UIntPtr DedicatedVideoMemory,
            DedicatedSystemMemory,
            SharedSystemMemory;
        public Luid AdapterLuid;
        public uint Flags;
    }

    [DllImport("dxgi.dll", ExactSpelling = true)]
    static extern int CreateDXGIFactory1(in Guid iid, out IntPtr factory);

    [DllImport("dxcore.dll", ExactSpelling = true)]
    static extern int DXCoreCreateAdapterFactory(in Guid iid, out IntPtr factory);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int EnumAdapters1(IntPtr self, uint index, out IntPtr adapter);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int GetDesc1(IntPtr self, out AdapterDescription description);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int GetAdapterByLuid(IntPtr self, in Luid luid, in Guid iid, out IntPtr adapter);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int GetCoreProperty(IntPtr self, uint property, UIntPtr size, out byte value);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int GetCoreVersion(IntPtr self, uint property, UIntPtr size, out ulong value);

    static T Method<T>(IntPtr self, int slot)
        where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(
            Marshal.ReadIntPtr(Marshal.ReadIntPtr(self), slot * IntPtr.Size)
        );

    internal static VideoAdapter[] Discover()
    {
        var dxgiFactoryId = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        var coreFactoryId = new Guid("78ee5945-c36e-4b13-a669-005dd11c0f06");
        IntPtr dxgi = IntPtr.Zero;
        IntPtr core = IntPtr.Zero;
        var found = new List<VideoAdapter>();
        try
        {
            if (CreateDXGIFactory1(dxgiFactoryId, out dxgi) < 0)
                return [];
            try
            {
                DXCoreCreateAdapterFactory(coreFactoryId, out core);
            }
            catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
            {
                // Older Windows installations may only expose DXGI.
            }

            var enumerate = Method<EnumAdapters1>(dxgi, 12);
            for (uint index = 0; index < 64; index++)
            {
                if (enumerate(dxgi, index, out IntPtr adapter) < 0)
                    break;
                try
                {
                    if (
                        Method<GetDesc1>(adapter, 10)(adapter, out var description) < 0
                        || (description.Flags & 3) != 0
                        || description.VendorId == 0x1414
                    )
                        continue;
                    var luid = description.AdapterLuid;
                    var bytes = description.DedicatedVideoMemory.ToUInt64();
                    var hardware = CoreProperties(core, luid);
                    found.Add(
                        new VideoAdapter(
                            new VideoAdapterId(luid.High, luid.Low),
                            description.Description.Trim(),
                            description.VendorId,
                            bytes,
                            hardware.Integrated ?? (bytes == 0 ? true : null),
                            hardware.Version,
                            description.DeviceId
                        )
                    );
                }
                finally
                {
                    Marshal.Release(adapter);
                }
            }
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            System.Diagnostics.Trace.WriteLine(e.Message);
        }
        finally
        {
            if (dxgi != IntPtr.Zero)
                Marshal.Release(dxgi);
            if (core != IntPtr.Zero)
                Marshal.Release(core);
        }
        return found.ToArray();
    }

    static (bool? Integrated, string Version) CoreProperties(IntPtr factory, Luid luid)
    {
        var iid = new Guid("f0db4c7f-fe5a-42a2-bd62-f2a6cf6fc83e");
        if (
            factory == IntPtr.Zero
            || Method<GetAdapterByLuid>(factory, 4)(factory, luid, iid, out var adapter) < 0
        )
            return default;
        try
        {
            // IDXCoreAdapter::GetProperty(DXCoreAdapterProperty::IsIntegrated).
            bool? integrated =
                Method<GetCoreProperty>(adapter, 6)(adapter, 12, (UIntPtr)1, out byte value) >= 0
                    ? value != 0
                    : null;
            // DXCoreAdapterProperty::DriverVersion exposes four packed WORDs.
            string version =
                Method<GetCoreVersion>(adapter, 6)(adapter, 1, (UIntPtr)8, out ulong packed) >= 0
                    ? DecodeDriverVersion(packed)
                    : null;
            return (integrated, version);
        }
        finally
        {
            Marshal.Release(adapter);
        }
    }

    internal static string DecodeDriverVersion(ulong value) =>
        value == 0
            ? null
            : FormattableString.Invariant(
                $"{(ushort)(value >> 48)}.{(ushort)(value >> 32)}.{(ushort)(value >> 16)}.{(ushort)value}"
            );

    [GeneratedRegex(
        @"^(?:pid_(\d+)_)?luid_0x([0-9a-f]{1,8})_0x([0-9a-f]{1,8})_phys_(\d+)(?:_eng_(\d+)_engtype_.+)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex InstancePattern();

    internal static bool TryParseInstance(
        string value,
        out VideoAdapterId adapter,
        out int node,
        out int pid,
        out int engine
    )
    {
        var match = InstancePattern().Match(value);
        adapter = default;
        pid = engine = node = -1;
        if (
            !match.Success
            || !uint.TryParse(
                match.Groups[2].ValueSpan,
                NumberStyles.HexNumber,
                CultureInfo.InvariantCulture,
                out uint high
            )
            || !uint.TryParse(
                match.Groups[3].ValueSpan,
                NumberStyles.HexNumber,
                CultureInfo.InvariantCulture,
                out uint low
            )
            || !int.TryParse(match.Groups[4].ValueSpan, out node)
        )
            return false;
        if (
            (match.Groups[1].Success && !int.TryParse(match.Groups[1].ValueSpan, out pid))
            || (match.Groups[5].Success && !int.TryParse(match.Groups[5].ValueSpan, out engine))
        )
            return false;
        adapter = new VideoAdapterId(high, low);
        return true;
    }

    internal static VideoAdapter Select(
        VideoAdapter[] adapters,
        IReadOnlyDictionary<VideoAdapterId, double> gameLoads
    ) =>
        adapters
            .OrderByDescending(a =>
                a.Luid is { } id && gameLoads.TryGetValue(id, out double load) ? load : 0
            )
            .ThenBy(a => a.Integrated == true)
            .ThenByDescending(a => a.DedicatedBytes)
            .FirstOrDefault();

    internal static double? Headroom(VideoAdapter adapter, long? dedicatedUsage)
    {
        if (adapter is not { Integrated: false, DedicatedBytes: > 0 } || dedicatedUsage is not >= 0)
            return null;
        return Math.Max(0, (double)adapter.DedicatedBytes - dedicatedUsage.Value) / GiB;
    }
}
