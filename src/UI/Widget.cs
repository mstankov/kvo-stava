using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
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
        placing;
    static int opacity = 100,
        offsetX = 980,
        offsetY = 35;
    static double fullHeight = 432;
    static DateTime saveAt = DateTime.MaxValue;
    static volatile bool rehome;
    static (string Key, int Severity, int Count) lastWidgetIssue;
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

    static bool Compact => WidgetView != WidgetPresentation.Expanded;

    static void RecordChart()
    {
        chartTimes.Enqueue(DateTime.Now);
        if (chartTimes.Count > 31)
            chartTimes.Dequeue();
        if (data.CpuAvailable)
            cpus.Enqueue(data.CPU);
        else
            cpus.Clear();
        if (data.Valid)
            gpus.Enqueue(data.GPU);
        else
            gpus.Clear();
        if (cpus.Count > 31)
            cpus.Dequeue();
        if (gpus.Count > 31)
            gpus.Dequeue();
    }

    static void WidgetReading(string id, int index, string value, string description)
    {
        var text = WidgetControl<TextBlock>(id);
        text.Text = value;
        AutomationProperties.SetName(text, description);
        WidgetControl<Border>("Metric" + index).ToolTip = description;
    }

    static void PaintWidget()
    {
        if (widget == null || !widget.IsVisible)
            return;
        UpdateLevel(0, data.Valid ? data.GPU / 100d : -1);
        UpdateLevel(1, data.CpuAvailable ? data.CPU / 100d : -1);
        UpdateLevel(2, data.VramAvailable ? data.Free / data.Capacity : -1);
        UpdateLevel(3, data.RamAvailable ? data.Ram / data.TotalRam : -1);
        if (WidgetView != WidgetPresentation.Thin && WidgetMetricsHaveDials)
            PaintDials(smallDials);
        WidgetReading(
            "WG",
            0,
            data.Valid ? data.GPU + "%" : "—",
            data.Valid
                ? L($"GPU {data.GPU}% in use", $"Натоварване на GPU {data.GPU}%")
                : L("GPU utilization unavailable", "Няма данни за натоварването на GPU")
        );
        WidgetReading(
            "WC",
            1,
            data.CpuAvailable ? data.CPU + "%" : "—",
            data.CpuAvailable
                ? L($"CPU {data.CPU}% in use", $"Натоварване на CPU {data.CPU}%")
                : L("CPU utilization unavailable", "Няма данни за натоварването на CPU")
        );
        WidgetReading(
            "WM",
            2,
            data.VramAvailable ? $"{data.Free:0.0} GiB" : "—",
            data.VramAvailable
                ? L(
                    $"{data.Free:0.0} of {data.Capacity:0.0} GiB dedicated VRAM free",
                    $"{data.Free:0.0} от {data.Capacity:0.0} GiB свободна видеопамет"
                )
                : L("Dedicated VRAM unavailable", "Няма данни за собствената видеопамет")
        );
        WidgetReading(
            "WR",
            3,
            data.TotalRam > 0 ? $"{data.Ram:0.0} GiB" : "—",
            data.TotalRam > 0
                ? L(
                    $"{data.Ram:0.0} of {data.TotalRam:0.0} GiB RAM available",
                    $"{data.Ram:0.0} от {data.TotalRam:0.0} GiB налична RAM"
                )
                : L("System memory unavailable", "Няма данни за системната памет")
        );
        PaintOptionalWidgetReadings();

        var issue = ActiveIssue();
        PaintWidgetIssue(issue);
        PaintHealth(WidgetButton("ThermalAction"), WidgetControl<TextBlock>("Thermal"), true);
        WidgetButton("WidgetReview").Content =
            L("Review", "Преглед") + (review.Count > 0 ? $" · {review.Count}" : "");
        AutomationProperties.SetName(
            WidgetButton("WidgetReview"),
            L("Review resource usage", "Преглед на натоварването")
        );
        if (bulgarian)
        {
            SetWidgetButtonLabel("ThermalAction", L("Cooling details", "Данни за охлаждането"));
            WidgetButton("WidgetReview").ToolTip =
                "Преглед на натоварването на процесора, видеокартата и паметта";
        }
        WidgetButton("ThermalAction").Visibility =
            issue.Severity < 2
            && WidgetControl<TextBlock>("ThermalBadge").Visibility != Visibility.Visible
            && !WidgetControl<TextBlock>("Thermal")
                .Text.StartsWith("GPU ", StringComparison.Ordinal)
                ? Visibility.Visible
                : Visibility.Collapsed;
        WidgetVisible("WidgetReview", issue.Severity < 2);

        var state = CurrentState;
        var title = tracked ?? running ?? selected;
        bool playing = state is PlayState.Playing or PlayState.External;
        bool session =
            state
            is PlayState.Preparing
                or PlayState.Waiting
                or PlayState.Closing
                or PlayState.Recovery;
        bool work = !playing && !session && layout != 1;
        var apps = data.Detail.Processes;
        string activeApps =
            !bulgarian || apps.Background.Length > 0 ? apps.Summary(2)
            : apps.Rows.Length == 0 ? "Измерване на приложенията…"
            : "Слабо фоново натоварване";
        string workState =
            session ? WidgetStateAction(state, title)
            : playing && Compact ? title.Name
            : state == PlayState.Playing ? L("Smart Launch active", "Умно стартиране е активно")
            : state == PlayState.External ? L("Game in progress", "Играта е активна")
            : layout == 1 && title.Installed ? title.Name
            : layout == 1 ? L("No game selected", "Няма избрана игра")
            : activeApps;
        Write("Work", workState);
        var details = WidgetSessionDetails(state);
        WidgetControl<TextBlock>("Work").ToolTip = details.Length > 0 ? details : workState;
        Write(
            "ThinStatus",
            session || playing ? workState
                : data.SystemContext.Battery is { OnAc: false, Percent: int percent }
                    ? L($"Battery {percent}%", $"Батерия {percent}%")
                : ""
        );
        WidgetControl<TextBlock>("ThinStatus").ToolTip = details.Length > 0 ? details : null;

        PaintWidgetContext(state, title, playing, session, work);
        if (WidgetControl<Border>("MonitorPanel").IsVisible)
        {
            LayoutRanks(state, work);
            LocalizeWidgetRankTabs();
            if (WidgetControl<Border>("Chart").IsVisible)
            {
                Graph();
            }
        }
        widget.Opacity = opacity / 100.0;
    }

    static readonly Brush[] widgetIssueFills =
    [
        Brushes.Transparent,
        new SolidColorBrush(Color.FromRgb(38, 58, 81)),
        new SolidColorBrush(Color.FromRgb(85, 64, 34)),
        new SolidColorBrush(Color.FromRgb(107, 67, 25)),
        new SolidColorBrush(Color.FromRgb(128, 40, 55)),
    ];

    static void PaintWidgetIssue(IssueInfo issue)
    {
        bool active = issue.Severity > 0;
        var button = WidgetButton("WidgetIssue");
        if (!active && button.IsKeyboardFocusWithin)
            WidgetButton("WidgetMenu").Focus();
        WidgetVisible("WidgetIdentity", !active);
        WidgetVisible("WidgetIssue", active);
        WidgetVisible("IssueDrag", active);
        if (!active)
        {
            lastWidgetIssue = default;
            return;
        }
        button.Background = SystemParameters.HighContrast
            ? SystemColors.HighlightBrush
            : widgetIssueFills[Math.Clamp(issue.Severity, 0, widgetIssueFills.Length - 1)];
        button.Foreground = SystemParameters.HighContrast
            ? SystemColors.HighlightTextBrush
            : Brushes.White;
        int additional = Math.Max(0, issue.Count - 1);
        string others = additional > 0 ? $" +{additional}" : "";
        string label = WidgetIssueLabel(issue);
        string detail = WidgetIssueDetail(issue);
        string heading = L(issue.Title, label);
        Write("IssueShort", label);
        Write("IssueCount", others);
        Write("IssueGlyph", issue.Severity >= 2 ? "⚠" : "ⓘ");
        button.ToolTip = $"{heading}{others}\n{detail}";
        AutomationProperties.SetName(
            button,
            heading + (additional > 0 ? L($" and {additional} more", $" и още {additional}") : "")
        );
        AutomationProperties.SetHelpText(button, detail);
        var identity = (issue.Key, issue.Severity, issue.Count);
        if (identity != lastWidgetIssue)
        {
            lastWidgetIssue = identity;
            AutomationProperties.SetLiveSetting(
                button,
                issue.Severity >= 3 ? AutomationLiveSetting.Assertive : AutomationLiveSetting.Polite
            );
            UIElementAutomationPeer
                .FromElement(button)
                ?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }

    static void PaintWidgetContext(
        PlayState state,
        Title title,
        bool playing,
        bool session,
        bool work
    )
    {
        var cfg = settings[title.ID];
        int tier = overrideMode < 0 ? cfg.Tier(data, title) : overrideMode;
        bool ready = state == PlayState.Ready;
        WidgetButton("Go").IsEnabled = ready || state is PlayState.Empty or PlayState.Recovery;
        WidgetButton("Go").Content = WidgetStateAction(state, title);

        string prediction = state switch
        {
            PlayState.Playing => L($"{sessionCap} FPS cap", $"Лимит {sessionCap} FPS"),
            PlayState.External => L("External session", "Външна сесия"),
            PlayState.Waiting => L(
                $"Prepared · {sessionCap} FPS cap",
                $"Готово · лимит {sessionCap} FPS"
            ),
            PlayState.Preparing => L(
                "Preparing temporary settings",
                "Подготовка на временните настройки"
            ),
            PlayState.Closing => L("Game closed", "Играта е затворена"),
            PlayState.Recovery => L("Restore in History", "Възстановяване от „История“"),
            _ when work => WidgetWorkHeadline(),
            _ when !title.Installed => L("System monitoring", "Системен мониторинг"),
            _ when LauncherOnly(title) => L("Launcher only", "Само стартиране"),
            _ => L(
                Meter.Names[tier],
                tier switch
                {
                    0 => "Максимум",
                    1 => "Споделен",
                    _ => "Висок товар",
                }
            )
                + " · "
                + Limit(title, tier)
                + L(" FPS ceiling", " FPS горна граница"),
        };

        string reason =
            overrideMode < 0
                ? L(data.Reason(title), "Избрано според текущото натоварване.")
                : L("Manual mode for the next launch", "Ръчен режим за следващото стартиране");
        if (cfg.Eco)
            reason = L("Energy saver enabled", "Енергоспестяващият режим е включен");
        else if (overrideMode < 0 && !cfg.Protect && tier == 0)
            reason = L("Work protection disabled", "Защитата на работните приложения е изключена");
        if (overrideMode < 0 && Limit(title, tier) < cfg.Cap(title, tier, 0))
            reason = L("Adjusted from previous sessions", "Настроено според предишни сесии");
        if (LauncherOnly(title))
            reason = L(
                "Opens the game with its existing settings.",
                "Отваря играта с текущите ѝ настройки."
            );
        string note =
            session ? WidgetSessionDetails(state)
            : state == PlayState.Playing
                ? (advice != "" && !bulgarian ? advice : WidgetFrameDetail())
            : state == PlayState.External
                ? L(
                    "Monitoring this game's resource use.",
                    "Наблюдава се натоварването от тази игра."
                )
            : !bulgarian && DateTime.UtcNow < noticeTill ? Control<TextBlock>("Note").Text
            : work ? WidgetWorkDetail()
            : title.Installed ? reason
            : L("Add a game in the dashboard.", "Добави игра от таблото.");
        if (state == PlayState.Playing && advice != "" && owner == tracked && !bulgarian)
            prediction += " · " + WidgetFrameDetail();

        Write("PlayingTitle", work ? L("System activity", "Системна активност") : title.Name);
        Write("Predict", prediction);
        Write("WNote", note);
        foreach (var id in new[] { "PlayingTitle", "Predict", "WNote" })
        {
            var element = WidgetControl<TextBlock>(id);
            element.ToolTip = element.Text;
        }

        var overview = WidgetButton("OpenOverview");
        overview.Content = work ? L("Monitor", "Мониторинг") : L("Games", "Игри");
        overview.Tag = work ? 7 : 4;
        WidgetVisible("OpenOverview", playing || work);
        WidgetVisible(
            "PlayingHeader",
            !session || !string.IsNullOrWhiteSpace(WidgetSessionDetails(state))
        );
        WidgetVisible("PlayActions", !playing && !work && state is not PlayState.Recovery);
        WidgetVisible("Go", !playing && !work);
        WidgetVisible("WNote", !string.IsNullOrWhiteSpace(note));
    }

    static string WidgetWorkDetail()
    {
        string cpu = data.CpuAvailable ? $"{data.Detail.BackgroundCPU}%" : "—";
        string gpu = data.Detail.BackgroundGPU >= 0 ? $"{data.Detail.BackgroundGPU}%" : "—";
        string battery = data.SystemContext.Battery is { OnAc: false, Percent: int percent }
            ? L($" · Battery {percent}%", $" · Батерия {percent}%")
            : "";
        return L("Background", "Фонов товар") + $" · CPU {cpu} · GPU {gpu}{battery}";
    }

    static string WidgetWorkHeadline()
    {
        var apps = data.Detail.Processes;
        int count = apps.Background.Length;
        return L("Work", "Работа")
            + " · "
            + (
                count > 0
                    ? L(
                        $"{count} active {(count == 1 ? "app" : "apps")}",
                        count == 1 ? "1 активно приложение" : $"{count} активни приложения"
                    )
                : apps.Rows.Length == 0 ? L("sampling apps", "измерване на приложенията")
                : L("light background load", "слабо фоново натоварване")
            );
    }

    static void WidgetVisible(string id, bool visible) =>
        WidgetControl<FrameworkElement>(id).Visibility = visible
            ? Visibility.Visible
            : Visibility.Collapsed;

    static void Options()
    {
        var list = WidgetControl<ListBox>("Options");
        list.ItemsSource = new[] { L("Automatic schedule", "Автоматичен график") }
            .Concat(Enumerable.Range(0, 4).Select(i => L("Hold ", "Задръж ") + Row(i)[1]))
            .Concat(new[] { L("Pause brightness", "Пауза на яркостта") })
            .ToArray();
        list.SelectedIndex = 0;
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
        DismissWidgetPicker();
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
        BindWidgetModules();
        LocalizeWidgetChrome();
        AutomationProperties.SetAcceleratorKey(WidgetButton("WidgetMenu"), "Shift+F10");
        AutomationProperties.SetAcceleratorKey(WidgetButton("WidgetIssue"), "Ctrl+I");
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
                    widget.Height = Clamp(int.Parse(a[5]), widget.MinHeight, widget.MaxHeight);
                    widget.Topmost = a[6] == "1";
                    opacity = (int)Clamp(int.Parse(a[7]), 55, 100);
                    fullHeight = Clamp(int.Parse(a[8]), ExpandedWidgetMinimum, widget.MaxHeight);
                    enabled = a[0] == "1";
                }
            }
            catch
            {
                enabled = false;
                Notify(
                    L(
                        "Could not read the widget layout. Use Show widget to start again.",
                        "Оформлението не може да бъде прочетено. Избери „Покажи уиджета“, за да започнеш отново."
                    )
                );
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
        On("Fold", () => EditWidgetSize(widget));
        On("Full", () =>
        {
            Show();
            Tab(4);
        });
        On("WidgetIssue", OpenIssue);
        On("WidgetReview", () => OpenReview(widget));
        On("ThermalAction", () => OpenHealth(WidgetButton("ThermalAction")));
        On("OpenOverview", () =>
        {
            Show();
            Tab(WidgetButton("OpenOverview").Tag is int target ? target : 0);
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
        On("Light", () =>
        {
            if (WidgetView == WidgetPresentation.Thin || !brightness.Profiles.Any(p => p.Enabled))
            {
                Show();
                Tab(1);
            }
            else
                Options();
        });
        On("Cancel", DismissWidgetPicker);
        BindWidgetMenu();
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
            if (e.Key is Key.Enter or Key.Space)
            {
                Safe(PickOption);
                e.Handled = true;
            }
        };
        widget.PreviewKeyDown += (s, e) =>
        {
            if (e.Key == Key.Escape && WidgetControl<Border>("WPicker").IsVisible)
            {
                DismissWidgetPicker();
                e.Handled = true;
            }
            else if (
                e.Key == Key.Apps
                || e.Key == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift
            )
            {
                if (WidgetControl<Border>("WPicker").IsVisible)
                    DismissWidgetPicker();
                WidgetButton("WidgetMenu").ContextMenu.IsOpen = true;
                e.Handled = true;
            }
            else if (e.Key == Key.I && Keyboard.Modifiers == ModifierKeys.Control)
            {
                Safe(OpenIssue);
                e.Handled = true;
            }
        };
        widget.Deactivated += (s, e) =>
            WidgetControl<Border>("WPicker").Visibility = Visibility.Collapsed;
        WidgetControl<Grid>("Grab").MouseLeftButtonDown += (s, e) =>
            Safe(() =>
            {
                if (e.ClickCount == 2)
                    Fold();
                else if (e.LeftButton == MouseButtonState.Pressed)
                {
                    widget.DragMove();
                    Remember(true);
                }
            });
        var grip = WidgetControl<Thumb>("Grip");
        grip.DragDelta += (s, e) =>
        {
            var handle = new WindowInteropHelper(widget).Handle;
            var area = Forms.Screen.FromHandle(handle).WorkingArea;
            var dpi = VisualTreeHelper.GetDpi(widget);
            widget.Width = Clamp(
                widget.Width + e.HorizontalChange,
                widget.MinWidth,
                Math.Min(widget.MaxWidth, area.Width / dpi.DpiScaleX)
            );
            widget.Height = Clamp(
                widget.Height + e.VerticalChange,
                widget.MinHeight,
                Math.Min(widget.MaxHeight, area.Height / dpi.DpiScaleY)
            );
        };
        grip.DragCompleted += (s, e) =>
        {
            FitWidgetContentHeight(WidgetView);
            Later();
        };
        widget.SizeChanged += (s, e) =>
        {
            LayoutHud();
            Later();
        };
        WidgetControl<Grid>("ChartSurface").SizeChanged += (s, e) =>
        {
            Graph();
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
        widget.DpiChanged += (s, e) =>
        {
            if (enabled && !placing)
                rehome = true;
        };
    }

    static void DismissWidgetPicker()
    {
        WidgetControl<Border>("WPicker").Visibility = Visibility.Collapsed;
        WidgetButton("WidgetMenu").Focus();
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
