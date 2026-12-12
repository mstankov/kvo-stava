using System;
using System.IO;
using System.Runtime.InteropServices;

namespace KvoStava;

class Driver : IDisposable
{
    [DllImport("nvapi64.dll")]
    static extern IntPtr nvapi_QueryInterface(uint id);

    delegate int Init();
    delegate int Create(out IntPtr s);
    delegate int Session(IntPtr s);
    delegate int Profile(IntPtr s, out IntPtr p);
    delegate int Find(
        IntPtr s,
        [MarshalAs(UnmanagedType.LPWStr)] string app,
        out IntPtr p,
        [In, Out] byte[] a
    );
    delegate int Read(IntPtr s, IntPtr p, uint id, [In, Out] byte[] a);
    delegate int Write(IntPtr s, IntPtr p, byte[] a);
    delegate int Clear(IntPtr s, IntPtr p, uint id);

    static T Get<T>(uint id)
        where T : class
    {
        return (T)
            (object)Marshal.GetDelegateForFunctionPointer(nvapi_QueryInterface(id), typeof(T));
    }

    static void Check(int x)
    {
        if (x != 0)
            throw new IOException("NVIDIA profile error " + x);
    }

    static bool initialized;
    IntPtr s,
        p;
    public const uint Fps = 0x10835002,
        Background = 0x10835016;

    public Driver(string exe)
    {
        if (!initialized)
        {
            Check(Get<Init>(0x0150e828)());
            initialized = true;
        }
        Check(Get<Create>(0x0694d52e)(out s));
        try
        {
            Check(Get<Session>(0x375dbd6b)(s));
            var a = new byte[32768];
            BitConverter.GetBytes(12296 + 65536).CopyTo(a, 0);
            Check(Get<Find>(0xeee566b2)(s, exe + ".exe", out p, a));
            IntPtr b,
                g;
            Check(Get<Profile>(0xda8466a0)(s, out b));
            Check(Get<Profile>(0x617bff9f)(s, out g));
            if (p == IntPtr.Zero || p == g || p == b)
                throw new IOException("No individual profile");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    byte[] Data()
    {
        var a = new byte[12320];
        BitConverter.GetBytes(12320 + 65536).CopyTo(a, 0);
        return a;
    }

    public int Value(uint key)
    {
        var a = Data();
        int r = Get<Read>(0x73bf8338)(s, p, key, a);
        if (r == -160)
            return -1;
        Check(r);
        return BitConverter.ToInt32(a, 8220);
    }

    public void Update(uint key, int target)
    {
        if (key != Fps && key != Background)
            throw new IOException("Unsupported setting");
        if (target == -1)
        {
            Check(Get<Clear>(0xe4a26362)(s, p, key));
            return;
        }
        if (target < 20 || target > 240)
            throw new IOException("Invalid cap");
        var a = Data();
        BitConverter.GetBytes(key).CopyTo(a, 4100);
        BitConverter.GetBytes(target).CopyTo(a, 8220);
        Check(Get<Write>(0x577dd202)(s, p, a));
    }

    public void Save()
    {
        Check(Get<Session>(0xfcbc7e14)(s));
    }

    public void Dispose()
    {
        if (s != IntPtr.Zero)
        {
            Get<Session>(0xdad9cff8)(s);
            s = IntPtr.Zero;
        }
    }
}
