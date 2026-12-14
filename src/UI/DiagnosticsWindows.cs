using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace KvoStava;

internal static partial class Desktop
{
    static SystemIncident pendingRestart;
    static Window timelineWindow;
    static Window trendsWindow;

    internal static string IncidentNotice =>
        pendingRestart == null ? null : "Review the unexpected restart recorded by Windows";

    static async void BindDiagnostics()
    {
        Wire("Timeline", OpenTimeline);
        Wire("Trends", OpenTrends);
        if (!testing)
        {
            var restart = await Task.Run(IncidentHistory.PendingRestart).ConfigureAwait(false);
            if (!dashboard.Dispatcher.HasShutdownStarted)
                _ = dashboard.Dispatcher.InvokeAsync(() => pendingRestart = restart);
        }
    }

    static Window NewDiagnosticsWindow(string title, double height, out DockPanel body)
    {
        var owner =
            dashboard.IsVisible ? dashboard
            : widget is { IsVisible: true } ? widget
            : null;
        var window = new Window
        {
            Title = Translate(title),
            Width = 740,
            Height = Math.Min(height, SystemParameters.WorkArea.Height),
            MinWidth = 390,
            MinHeight = 450,
            Owner = owner,
            ShowInTaskbar = owner == null,
            Icon = dashboard.Icon,
            Background = Theme.Brush("CanvasBrush"),
            Foreground = Theme.Brush("TextBrush"),
            FontSize = 14,
            WindowStartupLocation =
                owner == null
                    ? WindowStartupLocation.CenterScreen
                    : WindowStartupLocation.CenterOwner,
        };
        window.Resources[typeof(Button)] = dashboard.FindResource(typeof(Button));
        window.MaxWidth = Math.Max(window.MinWidth, SystemParameters.WorkArea.Width);
        window.Width = Math.Min(window.Width, window.MaxWidth);
        window.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                window.Close();
        };
        body = new DockPanel { Margin = new Thickness(18) };
        window.Content = body;
        return window;
    }

    static TextBlock DiagnosticsText(string text, double size = 14) =>
        new()
        {
            Text = Translate(text),
            FontSize = size,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10),
        };

    static Button DiagnosticsButton(string label, Action click = null)
    {
        var button = new Button
        {
            Content = Translate(label),
            MinHeight = 30,
            Padding = new Thickness(12, 4, 12, 4),
            Margin = new Thickness(0, 0, 8, 8),
        };
        if (click != null)
            button.Click += (_, _) => click();
        return button;
    }

    static void DockDiagnostics(DockPanel panel, FrameworkElement child, Dock edge)
    {
        DockPanel.SetDock(child, edge);
        panel.Children.Add(child);
    }

    internal static void OpenTimeline()
    {
        if (timelineWindow != null)
        {
            timelineWindow.Activate();
            return;
        }
        var window = NewDiagnosticsWindow("Incident timeline", 590, out var panel);
        timelineWindow = window;
        window.Closed += (_, _) => timelineWindow = null;
        var title = DiagnosticsText("Incident timeline", 24);
        title.FontWeight = FontWeights.SemiBold;
        DockDiagnostics(panel, title, Dock.Top);
        DockDiagnostics(
            panel,
            DiagnosticsText(
                "Windows events from the last seven days. An unexpected restart is recorded at the next boot. These events and readings do not establish cause."
            ),
            Dock.Top
        );
        var buttons = new WrapPanel();
        var refresh = DiagnosticsButton("_Refresh");
        buttons.Children.Add(refresh);
        buttons.Children.Add(DiagnosticsButton("_Close", window.Close));
        DockDiagnostics(panel, buttons, Dock.Top);
        var events = new ListBox
        {
            Background = Theme.Brush("Surface"),
            Foreground = Theme.Brush("TextBrush"),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(8),
            DisplayMemberPath = nameof(IncidentEntry.Label),
            MaxHeight = 180,
            MinHeight = 70,
        };
        AutomationProperties.SetName(events, "Windows events");
        ScrollViewer.SetHorizontalScrollBarVisibility(events, ScrollBarVisibility.Auto);
        DockDiagnostics(panel, events, Dock.Top);
        var note = DiagnosticsText("");
        note.Margin = new Thickness(0, 12, 0, 6);
        DockDiagnostics(panel, note, Dock.Top);
        var readings = new ListBox
        {
            Background = Theme.Brush("Surface"),
            Foreground = Theme.Brush("TextBrush"),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(8),
            DisplayMemberPath = nameof(IncidentSampleOption.Label),
            Visibility = Visibility.Collapsed,
            MinHeight = 65,
            MaxHeight = 130,
        };
        AutomationProperties.SetName(readings, "Earlier sensor readings");
        DockDiagnostics(panel, readings, Dock.Top);
        var detail = DiagnosticsText("");
        detail.Margin = new Thickness(0, 10, 0, 0);
        panel.Children.Add(
            new ScrollViewer
            {
                Content = detail,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            }
        );

        readings.SelectionChanged += (_, _) =>
            detail.Text = readings.SelectedItem is IncidentSampleOption reading
                ? IncidentSampleDetails(reading.Reading)
                : "";
        events.SelectionChanged += (_, _) =>
        {
            readings.ItemsSource = null;
            readings.Visibility = Visibility.Collapsed;
            if (events.SelectedItem is not IncidentEntry entry)
                return;
            note.Text =
                entry.Before.Length == 0
                    ? L(
                        "No earlier readings. Enable local sensor history in Settings to collect future readings.",
                        "Няма по-ранни данни. Включете локалната история в Настройки за бъдещи показания."
                    )
                    : L(
                        $"{entry.Before.Length} earlier readings · choose a sample to see the details",
                        $"{entry.Before.Length} по-ранни показания · изберете за подробности"
                    );
            readings.Visibility =
                entry.Before.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            readings.ItemsSource = entry
                .Before.Select(row => new IncidentSampleOption(entry.Event, row))
                .ToArray();
            readings.SelectedIndex = 0;
            if (
                pendingRestart is { } pending
                && entry.Event.RecordId == pending.RecordId
                && entry.Event.Time == pending.Time
            )
            {
                try
                {
                    IncidentHistory.Acknowledge(pending);
                    pendingRestart = null;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    note.Text += " Windows review could not be saved.";
                }
            }
        };

        async Task Load()
        {
            refresh.IsEnabled = false;
            note.Text = L("Reading local events…", "Четене на събития…");
            try
            {
                var result = await Task.Run(IncidentHistory.Timeline);
                if (timelineWindow != window)
                    return;
                events.ItemsSource = result.Entries;
                var pending = Array.FindIndex(result.Entries, x =>
                    pendingRestart != null
                    && x.Event.RecordId == pendingRestart.RecordId
                    && x.Event.Time == pendingRestart.Time
                );
                events.SelectedIndex = pending < 0 ? 0 : pending;
                if (result.Note != null)
                    note.Text = result.Note;
                refresh.IsEnabled = true;
                if (result.Entries.Length > 0)
                    events.Focus();
                else
                    refresh.Focus();
            }
            catch (Exception error)
            {
                if (timelineWindow == window)
                {
                    note.Text = L(
                        "Event history unavailable. Refresh to retry.",
                        "Няма достъп до историята. Опреснете отново."
                    );
                    System.Diagnostics.Trace.WriteLine(error.Message);
                }
            }
            finally
            {
                refresh.IsEnabled = true;
            }
        }
        refresh.Click += async (_, _) => await Load();
        window.Loaded += async (_, _) => await Load();
        window.Show();
    }

    sealed record IncidentSampleOption(SystemIncident Event, IncidentReading Reading)
    {
        public string Label =>
            $"{Reading.Time.LocalDateTime:HH:mm:ss} · {(Event.Time - Reading.Time).TotalSeconds:0} seconds before the Windows event";
    }

    internal static string IncidentSampleDetails(IncidentReading row)
    {
        var items = new System.Collections.Generic.List<string>();
        if (row.CpuPercent is int cpu)
            items.Add($"CPU {cpu}%");
        if (row.FreeRamGiB is double ram)
            items.Add($"RAM free {ram:0.0} GiB");
        if (row.GpuPercent is int gpu)
            items.Add($"GPU {gpu}%");
        if (row.FreeVramGiB is double vram)
            items.Add($"Dedicated VRAM free {vram:0.0} GiB");
        if (row.GpuC is int c)
            items.Add(
                row.GpuTemperatureSource is { } source
                    ? $"GPU temperature {c} °C ({source})"
                    : $"GPU temperature {c} °C"
            );
        if (row.GpuWatts is int w)
            items.Add($"GPU power {w} W");
        if (row.Sensors?.GraphicsMHz is uint graphics)
            items.Add($"Graphics clock {graphics} MHz");
        if (row.Sensors?.MemoryMHz is uint memory)
            items.Add($"Memory clock {memory} MHz");
        if (row.Sensors?.WindowsFanRpm is uint speed)
            items.Add($"Main fan {speed} RPM (Windows)");
        if (row.Sensors?.ClockReasons is > 0 and var reason)
            items.Add(ClockReason(reason));
        if (row.CoolingAlert != null)
            items.Add("Cooling warning was active");
        if (row.SystemContext?.Battery is { } battery)
            items.Add(
                battery.OnAc is true ? "Plugged in"
                : battery.OnAc is false ? "On battery"
                : "Power source unavailable"
            );
        var adapter = string.Join(
            " · ",
            new[]
            {
                row.AdapterName,
                row.DriverVersion is { } driver ? $"Driver {driver}" : null,
            }.Where(value => !string.IsNullOrWhiteSpace(value))
        );
        return (adapter.Length > 0 ? adapter + "\n" : "")
            + (
                items.Count > 0
                    ? string.Join(" · ", items)
                    : "This sample has no supported readings."
            );
    }

    internal static string ClockReason(ulong flags)
    {
        // NVIDIA NVML clocks event reason bits represent a snapshot of driver state.
        (ulong Bit, string Label)[] reasons =
        [
            (0x1, "idle"),
            (0x2, "application clocks"),
            (0x4, "power limit"),
            (0x8, "hardware slowdown"),
            (0x10, "sync boost"),
            (0x20, "software thermal limit"),
            (0x40, "hardware thermal limit"),
            (0x80, "hardware power brake"),
            (0x100, "display clock settings"),
        ];
        var reported = reasons
            .Where(reason => (flags & reason.Bit) != 0)
            .Select(reason => reason.Label)
            .ToList();
        if ((flags & ~0x1FFUL) != 0)
            reported.Add($"additional flags 0x{flags & ~0x1FFUL:X}");
        return "Clock status from NVIDIA · " + string.Join(", ", reported);
    }

    static void OpenTrends()
    {
        if (trendsWindow != null)
        {
            trendsWindow.Activate();
            return;
        }
        var window = NewDiagnosticsWindow("Historical trends", 510, out var panel);
        trendsWindow = window;
        window.Closed += (_, _) => trendsWindow = null;
        var title = DiagnosticsText("Historical trends", 24);
        title.FontWeight = FontWeights.SemiBold;
        DockDiagnostics(panel, title, Dock.Top);
        DockDiagnostics(
            panel,
            DiagnosticsText(
                "Past seven complete UTC days compared with the previous seven. Each sampled day has equal weight. GPU comparisons match driver and power range."
            ),
            Dock.Top
        );
        var buttons = new WrapPanel();
        var refresh = DiagnosticsButton("_Refresh");
        buttons.Children.Add(refresh);
        buttons.Children.Add(DiagnosticsButton("_Close", window.Close));
        DockDiagnostics(panel, buttons, Dock.Top);
        var results = new StackPanel();
        panel.Children.Add(
            new ScrollViewer
            {
                Content = results,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            }
        );
        async Task Load()
        {
            refresh.IsEnabled = false;
            results.Children.Clear();
            results.Children.Add(DiagnosticsText("Reading daily sensor summaries…"));
            try
            {
                var trend = await Task.Run(() => DiagnosticsTrends.Read(DateTimeOffset.Now));
                if (trendsWindow != window)
                    return;
                results.Children.Clear();
                if (trend.Length == 0)
                    results.Children.Add(
                        DiagnosticsText(
                            DiagnosticsLog.Enabled
                                ? "Waiting for at least two sampled days with 20 readings each in both weeks."
                                : "No comparable weeks in local history. Enable local sensor logging to start a baseline."
                        )
                    );
                foreach (var row in trend)
                {
                    var heading = DiagnosticsText(row.Label, 16);
                    heading.FontWeight = FontWeights.SemiBold;
                    heading.Margin = new Thickness(0, 8, 0, 4);
                    results.Children.Add(heading);
                    results.Children.Add(DiagnosticsText(row.Detail));
                }
            }
            catch (Exception error)
            {
                if (trendsWindow == window)
                {
                    results.Children.Clear();
                    results.Children.Add(
                        DiagnosticsText(
                            L(
                                "Trends unavailable. Refresh to retry.",
                                "Няма достъп до тенденциите. Опреснете отново."
                            )
                        )
                    );
                    System.Diagnostics.Trace.WriteLine(error.Message);
                }
            }
            finally
            {
                refresh.IsEnabled = true;
            }
        }
        refresh.Click += async (_, _) => await Load();
        window.Loaded += async (_, _) => await Load();
        window.Show();
    }
}
