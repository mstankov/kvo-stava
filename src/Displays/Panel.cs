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
            d.model = Encoding.Unicode.GetString(d.Info(2, 420), 36, 128).TrimEnd('\0');
            int source = BitConverter.ToInt32(d.path, 12);
            if (source >= 0 && source < m)
            {
                d.Width = BitConverter.ToInt32(mo, source * 64 + 16);
                d.Height = BitConverter.ToInt32(mo, source * 64 + 20);
            }
            d.device = Encoding.Unicode.GetString(d.Info(1, 84), 20, 64).TrimEnd('\0');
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
    public string Identity =>
        Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(Info(2, 420).AsSpan(164, 256))
        )[..16];
    public bool HDR
    {
        get { return (Info(9, 32)[20] & 2) != 0; }
    }
    public int White
    {
        get { return (int)Math.Round(BitConverter.ToInt32(Info(11, 24), 20) * 0.08); }
    }

    public void SetWhite(int nits)
    {
        if (nits < 80 || nits > 300 || !HDR)
            throw new IOException("HDR white unavailable");
        byte[] b = Info(-18, 28, true);
        BitConverter.GetBytes((int)Math.Round(nits * 12.5)).CopyTo(b, 20);
        b[24] = 1;
        int err = DisplayConfigSetDeviceInfo(b);
        if (err != 0)
            throw new IOException("Windows white level error " + err);
    }

    public int Ddc(int value = -1)
    {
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
            if (!GetVCPFeatureAndVCPFeatureReply(h, 16, out k, out cur, out max) || max != 100)
                throw new IOException("Brightness unavailable");
            if (value >= 0 && value <= 100 && cur != value && !SetVCPFeature(h, 16, (uint)value))
                throw new IOException("Brightness refused");
            return (int)cur;
        }
        finally
        {
            DestroyPhysicalMonitor(h);
        }
    }
}
