using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace KvoStava;

class Panel
{
    [DllImport("user32.dll")]
    static extern int QueryDisplayConfig(
        int flags,
        ref int np,
        [Out] byte[] paths,
        ref int nm,
        [Out] byte[] modes,
        IntPtr t
    );

    [DllImport("user32.dll")]
    static extern int DisplayConfigGetDeviceInfo([In, Out] byte[] buf);

    [DllImport("user32.dll")]
    static extern int DisplayConfigSetDeviceInfo(byte[] buf);

    [DllImport("user32.dll")]
    static extern IntPtr MonitorFromPoint(long pt, int f);

    [DllImport("dxva2.dll")]
    static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr m, uint count, [Out] byte[] pm);

    [DllImport("dxva2.dll")]
    static extern bool DestroyPhysicalMonitor(IntPtr m);

    [DllImport("dxva2.dll")]
    static extern bool GetVCPFeatureAndVCPFeatureReply(
        IntPtr m,
        byte code,
        out int kind,
        out uint cur,
        out uint max
    );

    [DllImport("dxva2.dll")]
    static extern bool SetVCPFeature(IntPtr m, byte code, uint value);

    public string model,
        device;
    public int Width,
        Height;
    byte[] path;
    public bool CanManage { get; private set; }
    public bool ModeKnown { get; private set; }
    string identity;
    bool hdr;

    byte[] Info(int type, int size, bool write = false)
    {
        byte[] b = new byte[size];
        BitConverter.GetBytes(type).CopyTo(b, 0);
        BitConverter.GetBytes(size).CopyTo(b, 4);
        Array.Copy(path, type == 1 ? 0 : 20, b, 8, 12);
        if (!write && DisplayConfigGetDeviceInfo(b) != 0)
            throw new IOException("Display unavailable");
        return b;
    }

    public static IEnumerable<Panel> All()
    {
        int n = 64,
            m = 128;
        byte[] p = new byte[72 * n],
            mo = new byte[64 * m];
        if (QueryDisplayConfig(2, ref n, p, ref m, mo, IntPtr.Zero) != 0)
            throw new IOException("Display layout changing");
        for (int i = 0; i < n; i++)
        {
            var d = new Panel { path = p.Skip(i * 72).Take(72).ToArray() };
            try
            {
                var info = d.Info(2, 420);
                d.model = Encoding.Unicode.GetString(info, 36, 128).TrimEnd('\0');
                d.device = Encoding.Unicode.GetString(d.Info(1, 84), 20, 64).TrimEnd('\0');
                if (string.IsNullOrWhiteSpace(d.model))
                    d.model = "Display " + (i + 1);
                d.identity = Convert.ToHexString(
                    System.Security.Cryptography.SHA256.HashData(info.AsSpan(164, 256))
                )[..16];
                d.hdr = (d.Info(9, 32)[20] & 2) != 0;
                d.ModeKnown = true;
                d.CanManage = BitConverter.ToUInt16(info, 164) != 0;
            }
            catch (Exception e)
                when (e
                        is IOException
                            or UnauthorizedAccessException
                            or System.ComponentModel.Win32Exception
                )
            {
                System.Diagnostics.Trace.WriteLine(e.Message);
                d.model ??= "Display " + (i + 1);
                d.device ??= "";
                d.identity = "Unknown-" + i;
            }
            int source = BitConverter.ToInt32(d.path, 12);
            if (source >= 0 && source < m)
            {
                d.Width = BitConverter.ToInt32(mo, source * 64 + 16);
                d.Height = BitConverter.ToInt32(mo, source * 64 + 20);
            }
            yield return d;
        }
    }

    public int RefreshHz
    {
        get
        {
            uint denominator = BitConverter.ToUInt32(path, 52);
            return denominator == 0
                ? 0
                : (int)Math.Round(BitConverter.ToUInt32(path, 48) / (double)denominator);
        }
    }
    public string Identity => identity;
    public bool HDR => hdr;
    public int White
    {
        get { return (int)Math.Round(BitConverter.ToInt32(Info(11, 24), 20) * 0.08); }
    }

    public void SetWhite(int nits)
    {
        if (nits < 80 || nits > 300 || (Info(9, 32)[20] & 2) == 0)
            throw new IOException("HDR white unavailable");
        byte[] b = Info(-18, 28, true);
        BitConverter.GetBytes((int)Math.Round(nits * 12.5)).CopyTo(b, 20);
        b[24] = 1;
        int err = DisplayConfigSetDeviceInfo(b);
        if (err != 0)
            throw new IOException("Windows white level error " + err);
    }

    internal static int Percentage(uint current, uint max)
    {
        if (max == 0 || current > max)
            throw new IOException("Invalid brightness range.");
        return (int)Math.Round(current * 100d / max);
    }

    internal static uint HardwareLevel(int percent, uint max) =>
        (uint)Math.Round(Math.Clamp(percent, 0, 100) * max / 100d, MidpointRounding.AwayFromZero);

    static readonly object ddcGate = new();
    public uint BrightnessMax { get; private set; }

    public int Ddc(int value = -1)
    {
        lock (ddcGate)
            return AccessBrightness(value);
    }

    int AccessBrightness(int value)
    {
        if (!CanManage || HDR)
            throw new IOException("Display brightness control unavailable.");
        var s = Screen.AllScreens.Single(x => x.DeviceName == device).Bounds;
        long pt = ((long)(s.Top + s.Height / 2) << 32) | (uint)(s.Left + s.Width / 2);
        byte[] pm = new byte[264];
        if (!GetPhysicalMonitorsFromHMONITOR(MonitorFromPoint(pt, 0), 1, pm))
            throw new IOException("DDC unavailable");
        IntPtr h = new IntPtr(BitConverter.ToInt64(pm, 0));
        try
        {
            uint cur,
                max;
            int k;
            if (!GetVCPFeatureAndVCPFeatureReply(h, 16, out k, out cur, out max))
                throw new IOException("Brightness unavailable");
            int percent = Percentage(cur, max);
            BrightnessMax = max;
            uint raw = HardwareLevel(value, max);
            if (value >= 0 && value <= 100 && cur != raw && !SetVCPFeature(h, 16, raw))
                throw new IOException("Brightness refused");
            return percent;
        }
        finally
        {
            DestroyPhysicalMonitor(h);
        }
    }
}
