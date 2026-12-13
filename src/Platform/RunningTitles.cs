using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace KvoStava;

// Launch and restoration need a fresh list, even when the slower resource sampler is busy.
// A names-only snapshot avoids constructing hundreds of Process objects on every UI tick.
internal static class RunningTitles
{
    const uint SnapshotProcesses = 2;
    const int EndOfList = 18;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Entry
    {
        public uint Size,
            Usage,
            Id;
        public nuint Heap;
        public uint Module,
            Threads,
            Parent;
        public int Priority;
        public uint Flags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string File;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern SafeFileHandle CreateToolhelp32Snapshot(uint flags, uint pid);

    [DllImport("kernel32.dll", SetLastError = true, ExactSpelling = true)]
    static extern bool Process32FirstW(SafeFileHandle snapshot, ref Entry entry);

    [DllImport("kernel32.dll", SetLastError = true, ExactSpelling = true)]
    static extern bool Process32NextW(SafeFileHandle snapshot, ref Entry entry);

    internal static HashSet<string> Read()
    {
        try
        {
            return Snapshot();
        }
        catch (Exception e)
            when (e is Win32Exception or EntryPointNotFoundException or DllNotFoundException)
        {
            Trace.WriteLine(e.Message);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in Process.GetProcesses())
                using (p)
                {
                    try
                    {
                        names.Add(p.ProcessName);
                    }
                    catch (InvalidOperationException)
                    { /* Process exited. */
                    }
                }
            return names;
        }
    }

    internal static HashSet<string> Snapshot()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var snapshot = CreateToolhelp32Snapshot(SnapshotProcesses, 0);
        var entry = new Entry { Size = (uint)Marshal.SizeOf<Entry>() };
        if (snapshot.IsInvalid || !Process32FirstW(snapshot, ref entry))
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        do
        {
            if (entry.Id != 0 && !string.IsNullOrEmpty(entry.File))
                names.Add(Path.GetFileNameWithoutExtension(entry.File));
        } while (Process32NextW(snapshot, ref entry));
        int error = Marshal.GetLastPInvokeError();
        if (error != EndOfList)
            throw new Win32Exception(error);
        return names;
    }
}
