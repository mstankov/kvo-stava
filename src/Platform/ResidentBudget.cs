using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace KvoStava;

// Bound physical residency, not allocations. Preserve the existing Windows minimum
// and leave any administrator-supplied hard ceiling alone.
internal static class ResidentBudget
{
    internal const int TargetBytes = 138 * 1024 * 1024;
    const uint HardMaximum = 4;
    static readonly IntPtr Self = new(-1);
    internal static bool Active { get; private set; }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetProcessWorkingSetSizeEx(
        IntPtr process,
        out nuint minimum,
        out nuint maximum,
        out uint flags
    );

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetProcessWorkingSetSizeEx(
        IntPtr process,
        nuint minimum,
        nuint maximum,
        uint flags
    );

    internal static bool Eligible(nuint minimum, uint flags) =>
        minimum < TargetBytes && (flags & HardMaximum) == 0;

    internal static void Apply()
    {
        if (Environment.GetEnvironmentVariable("KVO_SYSTEM_WORKING_SET") == "1")
            return;
        if (
            !GetProcessWorkingSetSizeEx(Self, out var minimum, out _, out uint flags)
            || !Eligible(minimum, flags)
        )
            return;
        Active = SetProcessWorkingSetSizeEx(Self, minimum, TargetBytes, HardMaximum);
        if (!Active)
            Trace.WriteLine(
                $"Windows retained its working set policy ({Marshal.GetLastWin32Error()})."
            );
    }
}
