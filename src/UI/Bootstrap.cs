using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace KvoStava;

internal static partial class Desktop
{
    static bool quitting;

    static void Hide()
    {
        dashboard.Hide();
    }

    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr h);

    [DllImport("user32.dll")]
    static extern bool SetWindowPos(
        IntPtr h,
        IntPtr after,
        int x,
        int y,
        int cx,
        int cy,
        uint flags
    );

    [DllImport("user32.dll")]
    static extern bool AllowSetForegroundWindow(int pid);

    static void AllowExisting()
    {
        using (var self = Process.GetCurrentProcess())
            foreach (var proc in Process.GetProcessesByName(self.ProcessName))
                using (proc)
                {
                    try
                    {
                        if (
                            proc.Id != self.Id
                            && proc.MainModule.FileName == self.MainModule.FileName
                        )
                            AllowSetForegroundWindow(proc.Id);
                    }
                    catch (Exception error)
                    {
                        System.Diagnostics.Trace.WriteLine(error.Message);
                    }
                }
    }

    static void Show()
    {
        if (!dashboard.IsVisible)
        {
            Sample();
            if (page == 2 || page == 4 || page == 5)
                Tab(page);
            else
                Refresh();
            dashboard.Show();
        }
        if (dashboard.WindowState == WindowState.Minimized)
            dashboard.WindowState = WindowState.Normal;
        dashboard.Activate();
        SetForegroundWindow(new WindowInteropHelper(dashboard).Handle);
    }

    static void Quit()
    {
        quitting = true;
        if (widget != null && widget.IsVisible)
            Safe(() => Remember(true));
        timer.Stop();
        tray.Visible = false;
        tray.Dispose();
        Application.Current.Shutdown();
    }

    static void Capture(string name)
    {
        dashboard.UpdateLayout();
        var bmp = new RenderTargetBitmap(
            (int)((FrameworkElement)dashboard.Content).ActualWidth,
            (int)((FrameworkElement)dashboard.Content).ActualHeight,
            96,
            96,
            PixelFormats.Pbgra32
        );
        bmp.Render((Visual)dashboard.Content);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using (var f = File.Create(Path.Combine(LocalData.Root, name + ".png")))
            png.Save(f);
    }

    [STAThread]
    static void Main(string[] args)
    {
        if (args.Contains("/inspect"))
        {
            Inspection.Write();
            return;
        }
        bool created;
        testing = args.Contains("/test");
        string suffix = testing ? "Test" : "";
        using (var mutex = new Mutex(true, @"Local\KvoStavaDisplay1" + suffix, out created))
        {
            show = new EventWaitHandle(
                false,
                EventResetMode.AutoReset,
                @"Local\KvoStavaShow1" + suffix
            );
            stop = new EventWaitHandle(
                false,
                EventResetMode.AutoReset,
                @"Local\KvoStavaStop1" + suffix
            );
            if (!created)
            {
                if (args.Contains("/restore"))
                    stop.Set();
                else
                {
                    AllowExisting();
                    show.Set();
                }
                return;
            }
            try
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                using (
                    var stream = typeof(Desktop).Assembly.GetManifestResourceStream(
                        "Dashboard.xaml"
                    )
                )
                    dashboard = (Window)System.Windows.Markup.XamlReader.Load(stream);
                tray = new Forms.NotifyIcon
                {
                    Icon = Mascot.IconFor(1),
                    Text = "KVO STAVA",
                    Visible = !testing,
                };
                SetupDisplays();
                Bind();
                BindWidget();
                SetupWelcome();
                Sample();
                Tab(0);
                timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
                if (testing)
                {
                    dashboard.ShowActivated = false;
                    UpdateMood();
                    for (int i = 0; i < 12; i++)
                    {
                        Thread.Sleep(430);
                        Sample();
                        RecordChart();
                    }
                    dashboard.WindowStartupLocation = WindowStartupLocation.Manual;
                    dashboard.Left = -9000;
                    dashboard.Top = -9000;
                    dashboard.Show();
                    dashboard.UpdateLayout();
                    Sample();
                    Refresh();
                    Capture("Play");
                    Tab(4);
                    Capture("Games");
                    Tab(5);
                    Capture("Settings");
                    Tab(1);
                    Capture("Screens");
                    Tab(2);
                    Capture("Activity");
                    selected = Title.All[1];
                    Tab(3);
                    Capture("Performance");
                    dashboard.Hide();
                    WidgetPreview();
                    RunChecks();
                    tray.Dispose();
                    File.WriteAllText(
                        Path.Combine(AppContext.BaseDirectory, "test-result.log"),
                        LocalData.Root
                    );
                    return;
                }
                tray.MouseClick += (s, e) =>
                {
                    if (e.Button == Forms.MouseButtons.Left)
                        Safe(Show);
                };
                if (Session.Active)
                {
                    Safe(() =>
                    {
                        tracked = Session.Current;
                        selected = tracked;
                        seen = tracked.Running();
                        deadline = DateTime.UtcNow.AddMinutes(5);
                        sessionTier = Session.SavedTier;
                        sessionCap = Session.SavedCap;
                        BeginMetrics();
                        ResetTrack();
                        if (!seen)
                            EndSession();
                    });
                }
                Detect();
                if (!testing)
                    Safe(() => Tick(false));
                if (enabled)
                    Safe(Place);
                UpdateMood();
                timer.Tick += (s, e) =>
                    Safe(() =>
                    {
                        if (stop.WaitOne(0))
                        {
                            if (Session.Active)
                                Notify("Restore the session before exit.");
                            else if (!testing)
                                Restore();
                            else
                                Quit();
                            return;
                        }
                        if (show.WaitOne(0))
                            Show();
                        WidgetTick();
                        if (++ticks % 12 == 0)
                        {
                            Sample();
                            Detect();
                            PerformanceTick();
                            if (!testing)
                                Safe(() => Tick(false));
                            RecordChart();
                            if (dashboard.IsVisible)
                                Refresh();
                            PaintWidget();
                            UpdateMood();
                        }
                    });
                timer.Start();
                if (args.Contains("/restore"))
                {
                    if (!Session.Active)
                        Restore();
                    return;
                }
                if (!args.Contains("/quiet") && !args.Contains("/startup"))
                    Safe(Show);
                app.Run();
            }
            catch (Exception e)
            {
                Environment.ExitCode = 1;
                File.WriteAllText(
                    Path.Combine(testing ? AppContext.BaseDirectory : LocalData.Root, "Error.log"),
                    e.ToString()
                );
                if (!testing)
                    MessageBox.Show(e.Message, "KVO STAVA");
            }
        }
    }
}
