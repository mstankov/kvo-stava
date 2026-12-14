using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace KvoStava;

internal static partial class Desktop
{
    // A compact snapshot avoids keeping process trees and native providers alive.
    readonly record struct SamplePoint(
        long Tick,
        DateTime Time,
        VideoAdapterId? Adapter,
        string Source,
        MeterReading Gpu,
        MeterReading Cpu,
        MeterReading Vram,
        MeterReading Ram,
        string GpuProvider = null,
        string VramProvider = null
    )
    {
        internal MeterReading At(int index) =>
            index switch
            {
                0 => Gpu,
                1 => Cpu,
                2 => Vram,
                _ => Ram,
            };

        internal bool Connects(SamplePoint previous, int index) =>
            Tick - previous.Tick is >= 0 and <= 6000
            && At(index).Total == previous.At(index).Total
            && (
                index is 1 or 3
                || (
                    Adapter == previous.Adapter
                    && Source == previous.Source
                    && (
                        index == 0
                            ? GpuProvider == previous.GpuProvider
                            : VramProvider == previous.VramProvider
                    )
                )
            );
    }

    static Queue<SamplePoint> historySamples = new();
    static LoadHistory mainHistory,
        widgetHistory;

    static void RecordChart()
    {
        var tick = Environment.TickCount64;
        historySamples.Enqueue(
            new(
                tick,
                DateTime.Now,
                data.Adapter?.Luid,
                data.Adapter?.Name,
                ReadMeter(0),
                ReadMeter(1),
                ReadMeter(2),
                ReadMeter(3),
                CurrentReading.GpuSource,
                CurrentReading.VramSource
            )
        );
        while (historySamples.Count > 301 || tick - historySamples.Peek().Tick > 900000)
            historySamples.Dequeue();
    }

    static void SelectMetric(int index)
    {
        if (page != 7)
            Tab(7);
        if (page != 7)
            return;
        Plot();
        mainHistory.Select(index);
        Control<Grid>("Plot").BringIntoView();
        Control<Grid>("Plot").Focus();
    }

    sealed class LoadHistory : FrameworkElement
    {
        readonly Grid host;
        readonly bool compact;
        readonly Button[] choices = new Button[4];
        readonly Button live;
        readonly TextBlock summary;
        readonly ComboBox range;
        readonly TextBlock legend;
        readonly TextBlock usage;
        int seconds = 90,
            metric,
            selected = -1;
        bool pinned;
        SamplePoint[] points = [];
        internal int Selected => selected;
        internal bool Pinned => pinned;

        internal LoadHistory(Grid surface, bool mini = false)
        {
            host = surface;
            compact = mini;
            host.Children.Clear();
            host.Children.Add(this);
            host.Background = Brushes.Transparent;
            host.Cursor = Cursors.Cross;
            host.Focusable = true;
            host.GotKeyboardFocus += (_, _) =>
            {
                if (!pinned)
                    Move(Key.End);
            };
            host.LostKeyboardFocus += (_, _) =>
            {
                if (!pinned)
                    Mark(-1);
            };
            host.PreviewKeyDown += (_, e) => e.Handled = Move(e.Key);
            host.MouseMove += (_, e) =>
            {
                if (!pinned)
                    Inspect(e.GetPosition(host).X);
            };
            host.MouseLeftButtonDown += (_, e) =>
            {
                host.Focus();
                if (!pinned)
                    Inspect(e.GetPosition(host).X);
                TogglePin();
                e.Handled = true;
            };
            host.MouseLeave += (_, _) =>
            {
                if (!pinned && !host.IsKeyboardFocused)
                    Mark(-1);
            };
            if (compact)
                return;
            summary = Control<TextBlock>("ChartSummary");
            var toolbar = Control<WrapPanel>("ChartToolbar");
            usage = new TextBlock
            {
                FontWeight = FontWeights.SemiBold,
                FontSize = 18,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0),
            };
            toolbar.Children.Add(usage);
            var file = Path.Combine(LocalData.Root, "ChartRange.v1");
            if (!testing && File.Exists(file))
                Safe(() =>
                {
                    if (
                        int.TryParse(File.ReadAllText(file), out int saved)
                        && saved is 90 or 300 or 900
                    )
                        seconds = saved;
                    else
                        Notify(
                            L(
                                "Invalid chart range. Using 90 seconds.",
                                "Невалиден период. Използват се 90 секунди."
                            )
                        );
                });
            range = new ComboBox
            {
                ItemsSource = new[] { "90 s", "5 min", "15 min" },
                SelectedIndex =
                    seconds == 300 ? 1
                    : seconds == 900 ? 2
                    : 0,
                Height = 32,
                MinWidth = 86,
                Margin = new Thickness(0, 0, 12, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            range.SelectionChanged += (_, _) =>
            {
                int next = range.SelectedIndex switch
                {
                    1 => 300,
                    2 => 900,
                    _ => 90,
                };
                if (seconds == next)
                    return;
                if (!testing)
                {
                    try
                    {
                        SafeSave.Text(file, next.ToString(CultureInfo.InvariantCulture));
                    }
                    catch (Exception error)
                        when (error is IOException or UnauthorizedAccessException)
                    {
                        range.SelectedIndex =
                            seconds == 300 ? 1
                            : seconds == 900 ? 2
                            : 0;
                        Notify(
                            L(
                                "Cannot save the chart range. Check folder access.",
                                "Периодът не е записан. Проверете достъпа до папката."
                            )
                        );
                        return;
                    }
                }
                seconds = next;
                Reset();
            };
            toolbar.Children.Add(range);
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                choices[i] = new Button
                {
                    Content = new MeterReading(i, null, 0).Name,
                    MinWidth = 61,
                    Margin = new Thickness(2, 0, 2, 0),
                };
                choices[i].Click += (_, _) => Select(index);
                toolbar.Children.Add(choices[i]);
            }
            live = new Button { Margin = new Thickness(10, 0, 0, 0) };
            live.Click += (_, _) => TogglePin();
            toolbar.Children.Add(live);
            legend = new TextBlock
            {
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            toolbar.Children.Add(legend);
        }

        internal void Select(int index)
        {
            metric = index;
            performanceRanks.Select(index);
            Reset();
        }

        void Reset()
        {
            selected = -1;
            pinned = false;
            Draw();
        }

        void TogglePin()
        {
            if (pinned)
            {
                Reset();
                return;
            }
            if (points.Length == 0)
                return;
            pinned = true;
            Mark(selected < 0 ? points.Length - 1 : selected);
            Describe();
        }

        internal bool Move(Key key)
        {
            if (key == Key.Escape && pinned)
            {
                Reset();
                return true;
            }
            if (points.Length == 0)
                return false;
            if (key is Key.Enter or Key.Space)
            {
                TogglePin();
                return true;
            }
            if (key is not (Key.Home or Key.End or Key.Left or Key.Right))
                return false;
            int next = key switch
            {
                Key.Home => 0,
                Key.Left when selected >= 0 => selected - 1,
                Key.Right when selected >= 0 => selected + 1,
                _ => points.Length - 1,
            };
            Mark(Math.Clamp(next, 0, points.Length - 1));
            return true;
        }

        internal void Draw()
        {
            if (!pinned)
            {
                var cutoff =
                    historySamples.Count == 0 ? 0 : historySamples.Last().Tick - seconds * 1000L;
                points = historySamples.Where(p => p.Tick >= cutoff).ToArray();
                if (points.Length == 0)
                    Mark(-1);
                else if (host.IsMouseOver)
                    Inspect(Mouse.GetPosition(host).X);
                else if (host.IsKeyboardFocused)
                    Mark(selected < 0 ? points.Length - 1 : Math.Min(selected, points.Length - 1));
                else
                    Mark(-1);
            }
            Describe();
            InvalidateVisual();
        }

        void Describe()
        {
            if (compact)
            {
                var elapsed = points.Length < 2 ? 0 : (points[^1].Tick - points[0].Tick) / 1000;
                var label = pinned
                    ? L("Pinned · Esc", "Задържано · Esc")
                    : L($"{elapsed} seconds", $"{elapsed} секунди");
                if (host.Name == "ChartSurface")
                    Write("TrendLabel", label);
                AutomationProperties.SetName(
                    host,
                    L("GPU and CPU usage", "Натоварване на GPU и CPU") + " · " + label
                );
                return;
            }
            usage.Text = L("Usage", "Натоварване");
            AutomationProperties.SetName(range, L("Time range", "Период"));
            for (int i = 0; i < 4; i++)
            {
                choices[i].Foreground = ResourceBrush(i);
                choices[i].Background =
                    i == metric ? Theme.Brush("SelectedFill") : Brushes.Transparent;
                AutomationProperties.SetItemStatus(
                    choices[i],
                    i == metric ? L("Selected", "Избрано") : ""
                );
            }
            live.Content = pinned ? L("Return live", "На живо") : L("Pin sample", "Задръж");
            live.IsEnabled = points.Length > 0;
            string name = new MeterReading(metric, null, 0).Name;
            string unit = metric < 2 ? "%" : " GiB";
            legend.Text =
                metric < 2 ? "━ " + name + "  ┄ " + (metric == 0 ? "CPU" : "GPU") : name + unit;
            if (pinned)
                legend.Text += "  ·  " + L("Pinned", "Задържано");
            AutomationProperties.SetName(
                host,
                legend.Text
                    + " · "
                    + L(
                        "Arrow keys to inspect, Enter to pin",
                        "Стрелки за преглед, Enter за задържане"
                    )
            );
            var samples = points
                .Select(p => p.At(metric).Used)
                .Where(v => v.HasValue)
                .Select(v => v.Value)
                .ToArray();
            int coverage =
                points.Length > 0 ? (int)Math.Round((points[^1].Tick - points[0].Tick) / 1000d) : 0;
            string stats =
                samples.Length == 0
                    ? L("No readings", "Без данни")
                    : L(
                        $"Average {samples.Average():0.#}{unit}    Peak {samples.Max():0.#}{unit}",
                        $"Средно {samples.Average():0.#}{unit}    Пик {samples.Max():0.#}{unit}"
                    );
            summary.Text =
                stats
                + "    ·    "
                + L(
                    $"{samples.Length}/{points.Length} readings · {coverage} s",
                    $"{samples.Length}/{points.Length} отчета · {coverage} с"
                )
                + "    ·    "
                + (
                    pinned
                        ? L("App list remains live", "Списъкът е на живо")
                        : L("Inspect with ← →", "Преглед с ← →")
                );
        }

        double LeftMargin => compact ? 5 : 58;
        double RightEdge => Math.Max(LeftMargin + 1, ActualWidth - (compact ? 5 : 22));
        double BottomEdge => Math.Max(10, ActualHeight - (compact ? 5 : 27));

        double X(int i) =>
            RightEdge
            - (points[^1].Tick - points[i].Tick) * (RightEdge - LeftMargin) / (seconds * 1000d);

        void Inspect(double x)
        {
            if (points.Length == 0 || x < X(0) - 7)
            {
                Mark(-1);
                return;
            }
            int i = points.Length - 1;
            while (i > 0 && x < (X(i) + X(i - 1)) / 2)
                i--;
            Mark(Math.Abs(X(i) - x) > (RightEdge - LeftMargin) * 3.1 / seconds + 4 ? -1 : i);
        }

        string Reading(int i)
        {
            var p = points[i];
            return p.Time.ToString("HH:mm:ss")
                + "   "
                + (
                    metric < 2
                        ? $"CPU {p.Cpu.ValueText}   GPU {p.Gpu.ValueText}"
                        : p.At(metric).Description
                );
        }

        void Mark(int i)
        {
            selected = i;
            AutomationProperties.SetItemStatus(host, i < 0 ? "" : Reading(i));
            InvalidateVisual();
        }

        static readonly Typeface typeface = new("Segoe UI");

        protected override void OnRender(DrawingContext dc)
        {
            if (ActualWidth < 72 || ActualHeight < 24)
                return;
            var text = Theme.Brush("TextBrush");
            var grid = new Pen(Theme.Brush("Rule"), 1);
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            FormattedText Label(string label) =>
                new(
                    label,
                    CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    typeface,
                    compact ? 12 : 13,
                    text,
                    dpi
                );
            double top =
                metric < 2 ? 100 : points.Select(p => p.At(metric).Total).DefaultIfEmpty().Max();
            for (int i = 0; i <= 4; i++)
            {
                double y = BottomEdge - (BottomEdge - 8) * i / 4;
                dc.DrawLine(grid, new Point(LeftMargin, y), new Point(RightEdge, y));
                if (!compact && top > 0)
                    dc.DrawText(
                        Label((top * i / 4).ToString("0.#") + (metric < 2 ? "%" : "")),
                        new Point(0, y - 8)
                    );
            }
            if (!compact)
                for (int i = 0; i <= 3; i++)
                {
                    int delta = seconds * (3 - i) / 3;
                    var value = Label(
                        i == 3 ? (pinned ? L("End", "Край") : L("Now", "Сега"))
                        : delta >= 60 && delta % 60 == 0 ? $"−{delta / 60} min"
                        : $"−{delta} s"
                    );
                    dc.DrawText(
                        value,
                        new Point(
                            LeftMargin + (RightEdge - LeftMargin) * i / 3 - value.Width / 2,
                            BottomEdge + 5
                        )
                    );
                }
            if (points.Length == 0 || top <= 0)
                return;
            if (selected >= 0)
                dc.DrawLine(
                    new Pen(text, 1),
                    new Point(X(selected), 8),
                    new Point(X(selected), BottomEdge)
                );
            void Trace(int id, bool primary)
            {
                var brush = ResourceBrush(id);
                var pen = new Pen(brush, compact ? 1.7 : 2.4) { LineJoin = PenLineJoin.Round };
                if (!primary)
                    pen.DashStyle = DashStyles.Dash;
                double Y(double value) => BottomEdge - (BottomEdge - 8) * value / top;
                int first = 0;
                while (first < points.Length)
                {
                    if (points[first].At(id).Used == null)
                    {
                        first++;
                        continue;
                    }
                    int end = first;
                    while (
                        end + 1 < points.Length
                        && points[end + 1].At(id).Used.HasValue
                        && points[end + 1].Connects(points[end], id)
                    )
                        end++;
                    Point Location(int i) => new(X(i), Y(points[i].At(id).Used.Value));
                    var geometry = new StreamGeometry();
                    using (var path = geometry.Open())
                    {
                        path.BeginFigure(Location(first), primary, false);
                        for (int i = first + 1; i <= end; i++)
                            path.LineTo(Location(i), true, true);
                        if (primary)
                        {
                            path.LineTo(new Point(X(end), BottomEdge), false, false);
                            path.LineTo(new Point(X(first), BottomEdge), false, false);
                        }
                    }
                    geometry.Freeze();
                    if (primary && !SystemParameters.HighContrast)
                    {
                        dc.PushOpacity(.12);
                        dc.DrawGeometry(brush, null, geometry);
                        dc.Pop();
                    }
                    dc.DrawGeometry(null, pen, geometry);
                    dc.DrawEllipse(brush, null, Location(end), 3, 3);
                    if (selected >= first && selected <= end)
                        dc.DrawEllipse(brush, new Pen(text, 1), Location(selected), 4, 4);
                    first = end + 1;
                }
            }
            if (metric < 2)
                Trace(1 - metric, false);
            Trace(metric, true);
            if (selected >= 0)
            {
                var label = Label(Reading(selected));
                double left = Math.Clamp(
                    X(selected) - label.Width / 2,
                    0,
                    Math.Max(0, ActualWidth - label.Width - 12)
                );
                dc.DrawRoundedRectangle(
                    Theme.Brush("CanvasBrush"),
                    null,
                    new Rect(left, 0, label.Width + 12, label.Height + 6),
                    5,
                    5
                );
                dc.DrawText(label, new Point(left + 6, 3));
            }
        }
    }

    static void Plot()
    {
        mainHistory ??= new LoadHistory(Control<Grid>("Plot"));
        Control<Expander>("MonitorDiagnosticsPanel").Header = L(
            "Diagnostics and device details",
            "Диагностика и данни за устройствата"
        );
        mainHistory.Draw();
    }

    static void Graph()
    {
        widgetHistory ??= new LoadHistory(WidgetControl<Grid>("ChartSurface"), true);
        widgetHistory.Draw();
    }
}
