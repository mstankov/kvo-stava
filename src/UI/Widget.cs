using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace KvoStava;

internal static partial class Desktop
{
    static Window widget;
    static string widgetPath = Path.Combine(LocalData.Root, "Widget.txt"),
        model = "";
    static bool enabled = false,
        placing,
        chooseGame;
    static int opacity = 100,
        offsetX = 980,
        offsetY = 35;
    static double fullHeight = 432;
    static DateTime saveAt = DateTime.MaxValue;
    static volatile bool rehome;
    static Queue<int> cpus = new Queue<int>(),
        gpus = new Queue<int>();

    static T WidgetControl<T>(string id)
        where T : class
    {
        return (T)widget.FindName(id);
    }

    static Button WidgetButton(string id)
    {
        return WidgetControl<Button>(id);
    }

    static void Write(string id, string v)
    {
        WidgetControl<TextBlock>(id).Text = v;
    }

    static void On(string id, Action a)
    {
        WidgetButton(id).Click += (s, e) =>
            Safe(() =>
            {
                a();
                PaintWidget();
            });
    }

    static bool Compact
    {
        get { return widget.Height < 388; }
    }

    static void RecordChart()
    {
        cpus.Enqueue(data.CPU);
        if (data.Valid)
            gpus.Enqueue(data.GPU);
        else
            gpus.Clear();
        while (cpus.Count > 31)
        {
            cpus.Dequeue();
            if (gpus.Count > 31)
                gpus.Dequeue();
        }
    }

    static void Graph(string id, Queue<int> points)
    {
        var b = WidgetControl<Border>("Chart");
        double width = Math.Max(0, b.ActualWidth - 6),
            height = Math.Max(0, b.ActualHeight - 8);
        var pts = new PointCollection();
        int k = 31 - points.Count;
        foreach (var v in points)
            pts.Add(new Point(3 + width * k++ / 30, 4 + height * (1 - v * .01)));
        WidgetControl<System.Windows.Shapes.Polyline>(id).Points = pts;
    }

    static void PaintWidget()
    {
        if (widget == null || !widget.IsVisible)
            return;
        PaintDials(smallDials);
        Write("WG", data.Valid ? data.GPU + "%" : "—");
        Write("WC", samples.Count > 1 ? data.CPU + "%" : "…");
        Write("WM", data.Valid ? data.Free.ToString("0.0") + " GiB" : "—");
        PaintHealth(WidgetButton("ThermalAction"), WidgetControl<TextBlock>("Thermal"), true);
        var state = CurrentState;
        bool gaming = layout == 1 || (layout == 0 && (tracked != null || running != null));
        string activeApps = data.Detail.Processes.Summary(2);
        Write(
            "Work",
            state is PlayState.Closing or PlayState.Recovery or PlayState.Waiting
                    ? StateAction(state, tracked ?? selected)
                : gaming
                    ? (
                        Compact && owner != null ? frameLine
                        : tracked != null ? sessionCap + " FPS cap"
                        : running != null ? (Compact ? running.Name : activeApps)
                        : "Ready to play"
                    )
                : activeApps
        );
        WidgetControl<TextBlock>("Work").ToolTip =
            SessionMessage(state) == ""
                ? WidgetControl<TextBlock>("Work").Text
                : SessionMessage(state);
        Graph("LineC", cpus);
        Graph("LineG", gpus);
        WidgetButton("Move").ToolTip = "Move to the next monitor · " + model;
        WidgetButton("Move").IsEnabled = Forms.Screen.AllScreens.Length > 1;
        WidgetButton("Pin").Content = widget.Topmost ? "Pinned" : "Pin";
        WidgetButton("Pin").Background = widget.Topmost
            ? Theme.Brush("SelectedFill")
            : Brushes.Transparent;
        WidgetButton("Alpha").Content = opacity + "%";
        widget.Opacity = opacity / 100.0;
        var title = tracked ?? running ?? selected;
        LayoutRanks(state, title.Name);
        WidgetButton("Choose").ToolTip = title.Name;
        var cfg = settings[title.ID];
        int tier = overrideMode < 0 ? cfg.Tier(data, title) : overrideMode;
        WidgetButton("Choose").Content = !title.Installed
            ? "Choose game in dashboard"
            : title.Name + (running == null && tracked == null ? "   ▾" : "");

        bool ready = state == PlayState.Ready;
        WidgetButton("Choose").IsEnabled = ready && title.Installed;
        WidgetButton("Go").IsEnabled = ready || state is PlayState.Empty or PlayState.Recovery;
        for (int i = 0; i < 4; i++)
        {
            var b = WidgetButton("M" + i);
            b.IsEnabled = ready;
            b.Background =
                overrideMode == i - 1 ? Theme.Brush("SelectedFill") : Brushes.Transparent;
        }
        WidgetButton("Go").Content = StateAction(state, title);
        Write(
            "Predict",
            state is PlayState.Recovery or PlayState.Closing or PlayState.Waiting
                    ? state switch
                    {
                        PlayState.Waiting => "Prepared · " + sessionCap + " FPS",
                        PlayState.Closing => "Game closed",
                        _ => "Restore settings in Activity",
                    }
                : !title.Installed ? "System monitoring"
                : layout == 2 ? "Work  ·  " + data.Ram.ToString("0.0") + " GiB RAM free"
                : tracked != null ? (seen ? frameLine : "Prepared  ·  " + sessionCap + " FPS")
                : running != null ? "External launch  ·  monitoring only"
                : Meter.Names[tier]
                    + "  ·  "
                    + Limit(title, tier)
                    + " FPS"
                    + (title.Preview ? " suggested" : " ceiling")
        );
        string reason = overrideMode < 0 ? data.Reason(title) : "Manual mode for the next launch";
        if (cfg.Eco)
            reason = "Energy saver enabled";
        else if (overrideMode < 0 && !cfg.Protect && tier == 0)
            reason = "Work protection disabled";
        if (overrideMode < 0 && Limit(title, tier) < cfg.Cap(title, tier, 0))
            reason = "Adjusted from previous sessions";
        if (data.Free < 3 && data.Valid)
            reason = "Low VRAM. A cap cannot release editor memory.";
        if (DateTime.UtcNow < noticeTill)
            reason = Control<TextBlock>("Note").Text;
        else if (tracked != null)
            reason = advice != "" ? advice : tracked.Name + "  ·  " + sessionCap + " FPS cap";
        else if (running != null)
            reason = "Game settings are unchanged.";
        else if (Session.Active)
            reason = "Restore pending settings in Activity.";
        if (!title.Installed)
            reason = "Add a game in the dashboard.";
        Write(
            "WNote",
            state is PlayState.Closing or PlayState.Recovery or PlayState.Waiting
                    ? SessionMessage(state)
                : layout == 2 && DateTime.UtcNow >= noticeTill && data.Valid
                    ? (
                        "Background CPU "
                        + data.Detail.BackgroundCPU
                        + "%   ·   GPU "
                        + (data.Detail.BackgroundGPU < 0 ? "—" : data.Detail.BackgroundGPU + "%")
                        + "   ·   "
                        + data.Detail.Processes.Summary(1)
                    )
                : reason
        );
        WidgetControl<TextBlock>("Predict").ToolTip = WidgetControl<TextBlock>("Predict").Text;
        WidgetControl<TextBlock>("WNote").ToolTip = WidgetControl<TextBlock>("WNote").Text;
        string time = "";
        try
        {
            Period(DateTime.Now.Hour * 60 + DateTime.Now.Minute, out time, out _);
        }
        catch
        {
            time = "Check schedule";
        }
        WidgetButton("Light").Content =
            !brightness.Profiles.Any(p => p.Enabled) ? "Set up displays"
            : paused ? "Brightness paused  ▾"
            : (manual == "" ? "Auto  ·  " : "Hold  ·  ") + time + "  ▾";
    }

    static void Options(bool gameList)
    {
        chooseGame = gameList;
        var list = WidgetControl<ListBox>("Options");
        if (gameList)
        {
            list.ItemsSource = Title.All.Where(t => t.Installed).ToArray();
            list.SelectedItem = selected;
        }
        else
        {
            list.ItemsSource = new[] { "Automatic schedule" }
                .Concat(Enumerable.Range(0, 4).Select(i => "Hold " + Row(i)[1]))
                .Concat(new[] { "Pause brightness" })
                .ToArray();
            list.SelectedIndex = -1;
        }
        WidgetControl<Border>("WPicker").Visibility = Visibility.Visible;
        Fade(WidgetControl<Border>("WPicker"));
        list.Focus();
        if (list.SelectedItem != null)
            list.ScrollIntoView(list.SelectedItem);
    }

    static void PickOption()
    {
        var list = WidgetControl<ListBox>("Options");
        int k = list.SelectedIndex;
        if (k < 0)
            return;
        WidgetControl<Border>("WPicker").Visibility = Visibility.Collapsed;
        if (chooseGame)
        {
            if (tracked != null || running != null)
                return;
            if (!ResolveEdits())
                return;
            RememberGame((Title)list.SelectedItem);
            if (page == 3)
                FillPerformance();
        }
        else
        {
            if (page == 1 && !ResolveEdits())
                return;
            paused = k == 5;
            if (!paused)
            {
                manual = k == 0 ? "" : Row(k - 1)[1];
                Tick(true);
            }
            if (page == 1)
                Fill();
        }
        PaintWidget();
        Refresh();
    }

    static void HideWidget()
    {
        Unlock();
        enabled = false;
        Remember(true);
        widget.Hide();
        WidgetControl<Border>("WPicker").Visibility = Visibility.Collapsed;
    }

    static void OpenWidget()
    {
        enabled = true;
        Place();
        widget.Activate();
        Remember(true);
    }

    static void WidgetTick()
    {
        if (widget == null)
            return;
        if (rehome)
        {
            rehome = false;
            brightness.Recheck();
            if (page == 3)
                ShowPrimary();
            lastMinute = -1;
            if (page == 1 && !PeriodDirty())
                Safe(RenderScreens);
            if (enabled)
                Place();
        }
        if (DateTime.UtcNow > saveAt)
        {
            saveAt = DateTime.MaxValue;
            Remember(true);
        }
    }

    static void BindWidget()
    {
        using (var stream = typeof(Desktop).Assembly.GetManifestResourceStream("Widget.xaml"))
            widget = (Window)System.Windows.Markup.XamlReader.Load(stream);
        if (File.Exists(widgetPath) && !testing)
            try
            {
                var a = File.ReadAllText(widgetPath).Split('|');
                if (a.Length == 9)
                {
                    model = a[1];
                    offsetX = (int)Clamp(int.Parse(a[2]), 0, 1000);
                    offsetY = (int)Clamp(int.Parse(a[3]), 0, 1000);
                    widget.Width = Clamp(int.Parse(a[4]), 318, 900);
                    widget.Height = Clamp(int.Parse(a[5]), 192, 950);
                    widget.Topmost = a[6] == "1";
                    opacity = (int)Clamp(int.Parse(a[7]), 55, 100);
                    fullHeight = Clamp(int.Parse(a[8]), 388, 950);
                    enabled = a[0] == "1";
                }
            }
            catch
            {
                enabled = false;
                Notify("Could not read the widget layout. Use Show widget to start again.");
            }
        Wire("Widget", () =>
        {
            Unlock();
            OpenWidget();
            UpdateShell();
        });
        On("WX", () =>
        {
            HideWidget();
            UpdateShell();
        });
        On("Pin", () =>
        {
            widget.Topmost = !widget.Topmost;
            Remember(true);
        });
        On("Alpha", () =>
        {
            opacity =
                opacity == 100 ? 85
                : opacity == 85 ? 70
                : opacity == 70 ? 55
                : 100;
            Remember(true);
        });
        On("Fold", Fold);
        On("Full", Show);
        On("WidgetReview", () => OpenReview(widget));
        On("ThermalAction", () => OpenHealth(WidgetButton("ThermalAction")));
        On("OpenOverview", () =>
        {
            Show();
            Tab(0);
        });
        On("Move", () =>
        {
            var list = Forms.Screen.AllScreens;
            var current = Forms.Screen.FromHandle(new WindowInteropHelper(widget).Handle);
            var order = list.OrderBy(s => s.Primary ? 2 : 1).ToArray();
            int idx = Array.FindIndex(order, s => s.DeviceName == current.DeviceName);
            model = NameFor(order[(idx + 1) % order.Length]);
            Place();
            Remember(true);
        });
        On("Choose", () => Options(true));
        On("Light", () =>
        {
            if (!brightness.Profiles.Any(p => p.Enabled))
            {
                Show();
                Tab(1);
            }
            else
                Options(false);
        });
        On("Cancel", () => WidgetControl<Border>("WPicker").Visibility = Visibility.Collapsed);
        for (int i = 0; i < 4; i++)
        {
            int j = i;
            On("M" + i, () =>
            {
                overrideMode = j - 1;
                Refresh();
            });
        }
        On("Go", () =>
        {
            try
            {
                PrimaryAction();
            }
            finally
            {
                PaintWidget();
            }
        });
        var opt = WidgetControl<ListBox>("Options");
        opt.PreviewMouseLeftButtonUp += (s, e) =>
        {
            if (
                ItemsControl.ContainerFromElement(opt, e.OriginalSource as DependencyObject) != null
            )
                Safe(PickOption);
        };
        opt.KeyDown += (s, e) =>
        {
            if (e.Key == Key.Enter)
                Safe(PickOption);
        };
        widget.PreviewKeyDown += (s, e) =>
        {
            if (e.Key == Key.Escape)
                WidgetControl<Border>("WPicker").Visibility = Visibility.Collapsed;
        };
        widget.Deactivated += (s, e) =>
            WidgetControl<Border>("WPicker").Visibility = Visibility.Collapsed;
        WidgetControl<DockPanel>("Grab").MouseLeftButtonDown += (s, e) =>
            Safe(() =>
            {
                if (e.ClickCount == 2)
                    Fold();
                else if (e.LeftButton == MouseButtonState.Pressed)
                {
                    widget.DragMove();
                    Remember(true);
                    WidgetButton("Move").Content = Friendly(model) + "  →";
                }
            });
        var grip = WidgetControl<Thumb>("Grip");
        grip.DragDelta += (s, e) =>
        {
            widget.Width = Clamp(widget.Width + e.HorizontalChange, 318, 900);
            widget.Height = Clamp(widget.Height + e.VerticalChange, 192, 950);
        };
        grip.DragCompleted += (s, e) => Later();
        widget.SizeChanged += (s, e) =>
        {
            LayoutHud();
            Later();
        };
        WidgetControl<Border>("Chart").SizeChanged += (s, e) =>
        {
            Graph("LineG", gpus);
            Graph("LineC", cpus);
        };
        widget.Closing += (s, e) =>
        {
            if (!quitting)
            {
                e.Cancel = true;
                Safe(HideWidget);
            }
        };
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (s, e) => rehome = true;
        Microsoft.Win32.SystemEvents.PowerModeChanged += (s, e) => rehome = true;
    }

    static void WidgetPreview(string file = "Widget-preview.png")
    {
        widget.Left = -8000;
        widget.Top = -8000;
        widget.Show();
        LayoutHud();
        PaintWidget();
        widget.UpdateLayout();
        var bitmap = new RenderTargetBitmap(
            (int)widget.Width,
            (int)widget.Height,
            96,
            96,
            PixelFormats.Pbgra32
        );
        bitmap.Render((Visual)widget.Content);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using (var f = File.Create(Path.Combine(LocalData.Root, file)))
            png.Save(f);
        widget.Hide();
    }
}
