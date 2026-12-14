using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace KvoStava;

internal static partial class Desktop
{
    static bool motion = true,
        alerts = true,
        starOnly,
        recentOnly,
        pass;
    static int layout;
    static string prefs = Path.Combine(LocalData.Root, "Interface.txt");
    static HashSet<string> favorites = new HashSet<string>();
    static Dictionary<string, ImageBrush> art = new Dictionary<string, ImageBrush>();

    static void ChangeInterface(
        bool nextMotion,
        bool nextAlerts,
        int nextLayout,
        Action save = null
    )
    {
        var previous = (motion, alerts, layout);
        (motion, alerts, layout) = (nextMotion, nextAlerts, nextLayout);
        try
        {
            (save ?? SaveUI)();
        }
        catch
        {
            (motion, alerts, layout) = previous;
            UpdateShell();
            throw;
        }
    }

    static void SaveUI()
    {
        if (!testing)
            SafeSave.Lines(
                prefs,
                new[] { motion ? "1" : "0", alerts ? "1" : "0", layout.ToString() }.Concat(
                    favorites
                )
            );
        UpdateShell();
    }

    static void Fade(UIElement element)
    {
        if (element is { IsVisible: true } && CanAnimate)
            element.BeginAnimation(
                UIElement.OpacityProperty,
                new DoubleAnimation(.72, 1, TimeSpan.FromMilliseconds(170))
                {
                    FillBehavior = FillBehavior.Stop,
                }
            );
    }

    static void SwitchState(string name, bool active)
    {
        var button = ButtonNamed(name);
        string state = active ? "On" : "Off";
        if (
            button.Tag is string old
            && old != state
            && button.IsVisible
            && CanAnimate
            && button.Template?.FindName("Dot", button) is FrameworkElement knob
        )
        {
            var slide = new TranslateTransform();
            knob.RenderTransform = slide;
            slide.BeginAnimation(TranslateTransform.XProperty, Ease(active ? -22 : 22, 0, 170));
        }
        button.Tag = state;
        button.Content = active ? L("On", "Вкл.") : L("Off", "Изкл.");
        System.Windows.Automation.AutomationProperties.SetItemStatus(
            button,
            (string)button.Content
        );
    }

    static void UpdateShell()
    {
        ButtonNamed("Widget").Content =
            pass ? L("Unlock widget", "Отключи")
            : widget.IsVisible ? L("Focus widget", "Към уиджета")
            : L("Show widget", "Уиджет");
        if (page == 0)
        {
            var displayed = tracked ?? running ?? selected;
            Text("GameName", displayed.Name);
            var brush = displayed.Installed ? Cover(displayed, true) : null;
            Control<Border>("Poster").Background = brush ?? fallback;
            Text("Initial", brush == null ? Initials(displayed) : "");
            Text(
                "CapLabel",
                tracked != null ? "LAUNCH CAP"
                    : LauncherOnly(selected) ? "SUGGESTION"
                    : "NEXT LAUNCH CAP"
            );
            PaintHealth(ButtonNamed("PowerAction"), Control<TextBlock>("Power"), false);
        }
        if (page == 1)
        {
            Highlight("Schedule", !paused && manual == "");
            Highlight("Pause", paused);
            Highlight("Hold", !paused && manual != "");
            Text("ScheduleState", ScheduleSummary());
        }
        if (page == 7)
        {
            performanceRanks.Paint(data.Detail);
        }
        if (page != 5)
            return;
        Text(
            "WidgetState",
            (enabled ? Friendly(model) : L("Hidden", "Скрит"))
                + "   ·   "
                + (int)widget.Width
                + " × "
                + (int)widget.Height
                + "   ·   "
                + opacity
                + L("% opacity", "% непрозрачност")
        );
        ButtonNamed("Backend").Content =
            PresentMon.Enabled ? "Disconnect PresentMon"
            : File.Exists(Timing.Client) ? "FrameView · Change"
            : "Connect PresentMon";
        SwitchState("VisibilityToggle", enabled);
        SwitchState("PinWidget", widget.Topmost);
        ButtonNamed("SizeChoice").Content = WidgetSizeLabel(WidgetView);
        SwitchState("Pass", pass);
        ButtonNamed("AlphaWidget").Content = opacity + "%";
        foreach (var n in new[] { "MoveWidget", "PinWidget", "SizeChoice", "AlphaWidget", "Pass" })
            ButtonNamed(n).IsEnabled = enabled;
        ButtonNamed("MoveWidget").IsEnabled = enabled && Forms.Screen.AllScreens.Length > 1;
        SwitchState("Alerts", alerts);
        SwitchState("CriticalSound", criticalSound);
        SwitchState("Logging", DiagnosticsLog.Enabled);
        SwitchState("MemoryBudget", preferBudget);
        Text("MemoryHint", MemoryHint());
        SwitchState("Motion", motion);
        for (int i = 0; i < 3; i++)
            Highlight(new[] { "Adaptive", "Gaming", "WorkMode" }[i], layout == i);
    }

    [DllImport("user32.dll")]
    static extern int GetWindowLong(IntPtr h, int index);

    [DllImport("user32.dll")]
    static extern int SetWindowLong(IntPtr h, int index, int value);

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr h, int n, ref int value, int size);

    static int savedStyle;

    static void Unlock()
    {
        if (pass)
        {
            SetWindowLong(new WindowInteropHelper(widget).Handle, -20, savedStyle);
            pass = false;
            PaintWidget();
        }
    }

    static void TogglePass()
    {
        if (pass)
            Unlock();
        else if (widget.IsVisible)
        {
            if (
                !testing
                && MessageBox.Show(
                    widget,
                    L(
                        "Pass clicks through the widget? To unlock, use Unlock widget in the dashboard or right-click WHAT NOW in the tray.",
                        "Да се пропускат ли кликванията? Отключете уиджета от таблото или от менюто на WHAT NOW в системната област."
                    ),
                    "WHAT NOW",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question,
                    MessageBoxResult.No
                ) != MessageBoxResult.Yes
            )
                return;
            var handle = new WindowInteropHelper(widget).Handle;
            savedStyle = GetWindowLong(handle, -20);
            WidgetControl<Border>("WPicker").Visibility = Visibility.Collapsed;
            SetWindowLong(handle, -20, savedStyle | 0x80020);
            if ((GetWindowLong(handle, -20) & 0x80020) != 0x80020)
            {
                SetWindowLong(handle, -20, savedStyle);
                throw new IOException("Click-through is unavailable on this window.");
            }
            pass = true;
            Notify("Clicks pass through. Right-click WHAT NOW in the tray to unlock.");
        }
        UpdateShell();
    }

    static void BindShell()
    {
        if (!testing && File.Exists(prefs))
            try
            {
                var lines = File.ReadAllLines(prefs);
                motion = lines[0] == "1";
                alerts = lines[1] == "1";
                layout = (int)Clamp(int.Parse(lines[2]), 0, 2);
                favorites = new HashSet<string>(lines.Skip(3));
            }
            catch (Exception error)
            {
                System.Diagnostics.Trace.WriteLine(error.Message);
            }
        dashboard.SourceInitialized += (s, e) =>
        {
            try
            {
                int one = 1;
                DwmSetWindowAttribute(new WindowInteropHelper(dashboard).Handle, 20, ref one, 4);
            }
            catch (Exception error)
            {
                System.Diagnostics.Trace.WriteLine(error.Message);
            }
        };
        dashboard.Icon = Imaging.CreateBitmapSourceFromHIcon(
            tray.Icon.Handle,
            Int32Rect.Empty,
            BitmapSizeOptions.FromEmptyOptions()
        );
        dashboard.PreviewKeyDown += (s, e) =>
            Safe(() =>
            {
                if (
                    Keyboard.Modifiers == ModifierKeys.Control
                    && (e.Key == Key.E || e.Key == Key.S && page is 1 or 3)
                )
                {
                    e.Handled = true;
                    if (e.IsRepeat)
                        return;
                    if (e.Key == Key.E)
                        OpenExports(page == 7 ? ExportKind.Csv : ExportKind.Incidents);
                    else if (page == 1)
                    {
                        if (PeriodDirty())
                            SaveLevels();
                        else
                            Notify(L("No changes to save.", "Няма промени за запис."));
                    }
                    else if (Session.Active || editTitle == null)
                        Notify(
                            L(
                                "Finish the current session before saving.",
                                "Приключете текущата сесия преди запис."
                            )
                        );
                    else if (ProfileDirty())
                        SavePreferences();
                    else
                        Notify(L("No changes to save.", "Няма промени за запис."));
                    return;
                }
                if (e.Key == Key.Escape)
                {
                    if (e.OriginalSource is ComboBox { IsDropDownOpen: true })
                        return;
                    if (page == 7 && mainHistory?.Pinned == true)
                    {
                        e.Handled = mainHistory.Move(Key.Escape);
                        return;
                    }
                    if (Control<StackPanel>("SetupPage").IsVisible)
                        Tab(0);
                    else if (page == 4 && Control<TextBox>("Search").Text != "")
                        Control<TextBox>("Search").Clear();
                    else
                        Hide();
                    e.Handled = true;
                }
                if (Keyboard.Modifiers == ModifierKeys.Control && e.Key is Key.H or Key.R)
                {
                    e.Handled = true;
                    if (!e.IsRepeat)
                    {
                        if (e.Key == Key.H)
                            Tab(6);
                        else
                            OpenReview(dashboard);
                    }
                    return;
                }
                if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
                {
                    Tab(4);
                    if (page != 4)
                        return;
                    Control<TextBox>("Search").Focus();
                    Control<TextBox>("Search").SelectAll();
                    e.Handled = true;
                }
            });
        Control<TextBox>("Search").TextChanged += (s, e) => Safe(Library);
        BindRail();
        Control<Grid>("Plot").SizeChanged += (s, e) => Plot();
        Wire("Backend", () =>
        {
            if (PresentMon.Enabled)
                PresentMon.Disconnect();
            else
            {
                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    Title = "Choose a trusted PresentMon console executable",
                    Filter = "PresentMon console|*PresentMon*.exe",
                };
                if (dialog.ShowDialog(dashboard) == true)
                    Confirm("Run this copy of PresentMon for future focused game samples?", () =>
                        PresentMon.Connect(dialog.FileName)
                    );
            }
            UpdateShell();
        });
        Wire("Rescan", () => ScanGames(null));
        Wire("AddGame", AddGame);
        Wire("Dismiss", DismissWelcome);
        Wire("Begin", StartSetup);
        Wire("ClearFilters", () =>
        {
            starOnly = recentOnly = false;
            Control<TextBox>("Search").Clear();
            Library();
            Control<TextBox>("Search").Focus();
        });
        Wire("Stars", () =>
        {
            starOnly = !starOnly;
            recentOnly = false;
            Library();
        });
        Wire("Recent", () =>
        {
            recentOnly = !recentOnly;
            starOnly = false;
            Library();
        });
        Wire("Alerts", () =>
        {
            ChangeInterface(motion, !alerts, layout);
        });
        Wire("Motion", () =>
        {
            ChangeInterface(!motion, alerts, layout);
        });
        Wire("VisibilityToggle", () =>
        {
            Unlock();
            if (enabled)
                HideWidget();
            else
                OpenWidget();
            UpdateShell();
        });
        Wire("Pass", TogglePass);
        foreach (var id in new[] { "Move", "Pin", "Alpha" })
            Wire(id + "Widget", () =>
            {
                WidgetButton(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                UpdateShell();
            });
        for (int i = 0; i < 3; i++)
        {
            int j = i;
            Wire(new[] { "Adaptive", "Gaming", "WorkMode" }[j], () =>
            {
                ChangeInterface(motion, alerts, j);
                PaintWidget();
            });
        }
        var menu = new Forms.ContextMenuStrip
        {
            ShowImageMargin = false,
            RenderMode = Forms.ToolStripRenderMode.System,
            BackColor = System.Drawing.SystemColors.Menu,
            ForeColor = System.Drawing.SystemColors.MenuText,
        };
        var trayLabels = new List<(Forms.ToolStripItem Item, string Label)>();
        Action<string, Action> add = (label, action) =>
            trayLabels.Add((menu.Items.Add(label, null, (s, e) => Safe(action)), label));
        menu.Opening += (_, _) =>
        {
            foreach (var (item, label) in trayLabels)
                item.Text = Translate(label);
        };
        add("Open WHAT NOW", Show);
        add("Show / unlock widget", () =>
        {
            Unlock();
            OpenWidget();
            UpdateShell();
        });
        add("Hide widget", () =>
        {
            Unlock();
            HideWidget();
            UpdateShell();
        });
        menu.Items.Add(new Forms.ToolStripSeparator());
        add("Displays", () =>
        {
            Tab(1);
            Show();
        });
        add("Automatic brightness", () =>
        {
            if (page == 1 && !ResolveEdits())
                return;
            paused = false;
            manual = "";
            Tick(true);
            if (page == 1)
                Fill();
            Refresh();
        });
        add("Game library", () =>
        {
            Tab(4);
            Show();
        });
        menu.Items.Add(new Forms.ToolStripSeparator());
        add("History and recovery", () =>
        {
            Show();
            Tab(2);
        });
        var record = new Forms.ToolStripMenuItem();
        menu.Opening += (_, _) =>
            record.Text = Translate(
                DiagnosticsLog.Enabled
                    ? DiagnosticsLog.Error == null
                        ? "Stop sensor logging"
                        : "Sensor log error · Stop logging"
                    : "Start local sensor logging"
            );
        record.Click += (_, _) =>
            Safe(() =>
            {
                if (DiagnosticsLog.Enabled)
                    DiagnosticsLog.Enable(false);
                else
                    Confirm(
                        "Save hardware readings, game and top background app names locally every 3 seconds? Two rolling files use about 8 MiB. Logging continues until stopped.",
                        () => DiagnosticsLog.Enable(true)
                    );
            });
        menu.Items.Add(record);
        add("Open sensor logs", () =>
        {
            Directory.CreateDirectory(DiagnosticsLog.Folder);
            System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo(DiagnosticsLog.Folder)
                {
                    UseShellExecute = true,
                }
            );
        });
        add("Restore displays and exit", RequestExit);
        tray.ContextMenuStrip = menu;
    }
}
