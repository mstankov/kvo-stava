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
                            && ProcessIcons.ImagePath(proc.Id) is string path
                            && string.Equals(
                                path,
                                Environment.ProcessPath,
                                StringComparison.OrdinalIgnoreCase
                            )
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
            if (page == 2 || page == 4 || page == 5 || page == 6)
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

    static void Capture(string name) => CaptureWindow(dashboard, name);

    internal static void CaptureWindow(Window window, string name)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
        window.UpdateLayout();
        var bmp = new RenderTargetBitmap(
            (int)((FrameworkElement)window.Content).ActualWidth,
            (int)((FrameworkElement)window.Content).ActualHeight,
            96,
            96,
            PixelFormats.Pbgra32
        );
        bmp.Render((Visual)window.Content);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using (var f = File.Create(Path.Combine(LocalData.Root, name + ".png")))
            png.Save(f);
    }

    internal static void Run(string[] args)
    {
        if (args.Contains("/inspect"))
        {
            Inspection.Write();
            return;
        }
        bool created;
        testing = args.Contains("/test");
        bool benchmark = testing && args.Contains("/benchmark");
        string suffix =
            benchmark ? "Benchmark"
            : testing ? "Test"
            : "";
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
            initialBudget = preferBudget = !File.Exists(PrefFlag("windows-memory"));
            if (preferBudget)
                ResidentBudget.Apply();
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            BindMotion();
            Theme.Apply(0, false);
            using (var choices = typeof(Desktop).Assembly.GetManifestResourceStream("Choices.xaml"))
                app.Resources.MergedDictionaries.Add(
                    (ResourceDictionary)System.Windows.Markup.XamlReader.Load(choices)
                );
            SystemParameters.StaticPropertyChanged += (_, change) =>
            {
                if (change.PropertyName == nameof(SystemParameters.HighContrast))
                    Theme.Apply(Mascot.Selected, false);
            };
            using (
                var stream = typeof(Desktop).Assembly.GetManifestResourceStream("Dashboard.xaml")
            )
                dashboard = (Window)System.Windows.Markup.XamlReader.Load(stream);
            tray = new Forms.NotifyIcon
            {
                Icon = Mascot.IconFor(1),
                Text = "WHAT NOW",
                Visible = !testing,
            };
            SetupDisplays();
            Bind();
            BindWidget();
            BindRanks();
            BindReadings();
            BindAppearance();
            Safe(RestoreLastGame);
            SetupWelcome();
            Sample();
            Tab(0);
            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            if (benchmark)
            {
                RunBenchmark();
                tray.Dispose();
                return;
            }
            if (testing)
            {
                dashboard.ShowActivated = false;
                UpdateMood();
                for (int i = 0; i < 12; i++)
                {
                    Thread.Sleep(430);
                    Sample();
                    RecordChart();
                    UpdateMood();
                }
                dashboard.WindowStartupLocation = WindowStartupLocation.Manual;
                dashboard.Left = -9000;
                dashboard.Top = -9000;
                dashboard.Show();
                dashboard.UpdateLayout();
                Sample();
                Refresh();
                Capture("Play");
                StartSetup();
                Capture("Setup");
                Tab(0);
                OpenProcesses(dashboard, 0);
                processWindow?.Preview();
                dashboard.Width = 910;
                Capture("SmallPlay");
                dashboard.Height = 620;
                Capture("HomeMinimum");
                dashboard.Height = 800;
                dashboard.Width = 1120;
                Tab(4);
                Capture("Games");
                Tab(5);
                Capture("Settings");
                dashboard.Width = 910;
                SelectAvatar(2);
                Capture("Narrow");
                SelectAvatar(3);
                Capture("Fox");
                SelectAvatar(4);
                Capture("Goth");
                Control<ScrollViewer>("Scroll").ScrollToBottom();
                Capture("LowerSettings");
                SelectAvatar(0);
                noticeTill = DateTime.MinValue;
                dashboard.Width = 1120;
                Tab(1);
                Capture("Screens");
                dashboard.Width = 910;
                Capture("SmallScreens");
                dashboard.Width = 1120;
                Tab(2);
                Capture("Activity");
                selected = Title.All[1];
                Tab(3);
                Capture("Performance");
                Tab(7);
                Capture("Monitor");
                Tab(6);
                Capture("Health");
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
            ResumeSession();
            Safe(Detect);
            Refresh();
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
                    Safe(WidgetTick);
                    if (++ticks % 12 == 0)
                    {
                        Sample();
                        Safe(Detect);
                        Safe(CheckModes);
                        Safe(TrackIssues);
                        Safe(CoolingAlert);
                        Safe(PerformanceTick);
                        Safe(RefreshProcesses);
                        Safe(() => reviewPanel?.Update());
                        if (!testing)
                            Safe(() => Tick(false));
                        RecordChart();
                        if (dashboard.IsVisible)
                            Safe(Refresh);
                        Safe(PaintWidget);
                        UpdateMood();
                    }
                });
            timer.Start();
            if (args.Contains("/restore") && !Session.Active)
            {
                Restore();
                return;
            }
            if (!args.Contains("/quiet") && !args.Contains("/startup"))
            {
                Safe(Show);
                if (
                    !File.Exists(WelcomeFlag)
                    && CurrentState is PlayState.Empty or PlayState.Ready
                    && ActiveIssue().Severity < 3
                )
                    Safe(StartSetup);
            }
            app.Run();
        }
    }
}
