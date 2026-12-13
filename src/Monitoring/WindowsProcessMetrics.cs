using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace KvoStava;

internal readonly record struct ProcessMetrics(
    int Id,
    string Name,
    long StartTicks,
    long CpuTicks,
    long WorkingSet
);

internal static class WindowsProcessMetrics
{
    const int SystemProcessInformation = 5;
    const int ResizeRequired = unchecked((int)0xC0000004);
    const int MaxBuffer = 64 * 1024 * 1024;
    internal static volatile uint SelfHardFaults;
    internal static volatile bool SelfSampled;
    static int bufferSize = 256 * 1024;

    // The Windows x64 process header. The variable thread block that follows is skipped.
    [StructLayout(LayoutKind.Explicit, Size = 152)]
    struct ProcessHeader
    {
        [FieldOffset(0)]
        public int Next;

        [FieldOffset(16)]
        public uint HardFaults;

        [FieldOffset(32)]
        public long CreateTime;

        [FieldOffset(40)]
        public long UserTime;

        [FieldOffset(48)]
        public long KernelTime;

        [FieldOffset(56)]
        public ushort ImageLength;

        [FieldOffset(64)]
        public IntPtr ImageName;

        [FieldOffset(80)]
        public long Pid;

        [FieldOffset(144)]
        public long WorkingSet;
    }

    [DllImport("ntdll.dll", ExactSpelling = true)]
    static extern int NtQuerySystemInformation(int resource, IntPtr buffer, int size, out int used);

    // Workload calls this on its single polling worker.
    internal static bool TryRead(List<ProcessMetrics> rows)
    {
        rows.Clear();
        if (RuntimeInformation.ProcessArchitecture != Architecture.X64)
            return false;
        while (bufferSize <= MaxBuffer)
        {
            IntPtr buffer = Marshal.AllocHGlobal(bufferSize);
            try
            {
                int status = NtQuerySystemInformation(
                    SystemProcessInformation,
                    buffer,
                    bufferSize,
                    out int used
                );
                if (status == ResizeRequired && used > bufferSize && used <= MaxBuffer)
                {
                    bufferSize = Math.Min(MaxBuffer, Math.Max(used, bufferSize * 2));
                    continue;
                }
                if (status < 0 || used < Marshal.SizeOf<ProcessHeader>() || used > bufferSize)
                    return false;
                if (ReadHeaders(buffer, used, rows))
                    return true;
                rows.Clear();
                return false;
            }
            catch (Exception e) when (e is EntryPointNotFoundException or DllNotFoundException)
            {
                return false;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        return false;
    }

    static bool ReadHeaders(IntPtr buffer, int used, List<ProcessMetrics> rows)
    {
        int size = Marshal.SizeOf<ProcessHeader>();
        long start = buffer.ToInt64();
        int offset = 0;
        bool sawSelf = false;
        int self = Environment.ProcessId;
        while (offset <= used - size)
        {
            var item = Marshal.PtrToStructure<ProcessHeader>(buffer + offset);
            if (
                item.Pid < 0
                || item.Pid > int.MaxValue
                || item.CreateTime < 0
                || item.KernelTime < 0
                || item.UserTime < 0
                || item.WorkingSet < 0
            )
                return false;
            if (item.Pid != 0)
            {
                int id = (int)item.Pid;
                string name;
                if (item.ImageLength > 0)
                {
                    long address = item.ImageName.ToInt64();
                    if (
                        (item.ImageLength & 1) != 0
                        || address < start
                        || address > start + used - item.ImageLength
                    )
                        return false;
                    name = ShortName(Marshal.PtrToStringUni(item.ImageName, item.ImageLength / 2));
                }
                else
                    name =
                        id == 4
                            ? "System"
                            : id.ToString(System.Globalization.CultureInfo.InvariantCulture);
                rows.Add(
                    new(id, name, item.CreateTime, item.KernelTime + item.UserTime, item.WorkingSet)
                );
                if (id == self)
                {
                    SelfHardFaults = item.HardFaults;
                    SelfSampled = true;
                    sawSelf = true;
                }
            }
            if (item.Next == 0)
                return sawSelf;
            if (item.Next < size || item.Next > used - offset - size || (item.Next & 7) != 0)
                return false;
            offset += item.Next;
        }
        return false;
    }

    internal static string ShortName(string image)
    {
        var name = image.AsSpan()[(image.LastIndexOf('\\') + 1)..];
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            name = name[..^4];
        return name.Length == image.Length ? image : name.ToString();
    }
}
