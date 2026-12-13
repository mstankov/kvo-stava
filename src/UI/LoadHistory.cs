using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace KvoStava;

internal static partial class Desktop
{
    static readonly Queue<DateTime> chartTimes = new();
    static LoadHistory mainHistory,
        widgetHistory;

    // Both charts share one sample clock. A missing counter clears only its own trace.
    sealed class LoadHistory
    {
        readonly Grid host;
        readonly Polyline cpu,
            gpu;
        readonly Polygon area = new() { IsHitTestVisible = false };
        readonly Line cursor = new() { Stroke = Brushes.LightSteelBlue, StrokeThickness = 1 };
        readonly Ellipse cpuPoint,
            gpuPoint;
        readonly TextBlock reading = new()
        {
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White,
        };
        readonly Border bubble;
        int selected = -1;

        double X(int index) => 4 + Math.Max(0, host.ActualWidth - 8) * index / 30;

        double Y(int value) => 4 + Math.Max(0, host.ActualHeight - 8) * (1 - value * .01);

        public LoadHistory(Grid surface, Polyline processor, Polyline graphics)
        {
            host = surface;
            cpu = processor;
            gpu = graphics;
            host.Background = Brushes.Transparent;
            host.Cursor = Cursors.Cross;
            area.Fill = gpu.Stroke;
            area.Opacity = .12;
            area.OpacityMask = new LinearGradientBrush(Colors.White, Colors.Transparent, 90);
            host.Children.Insert(0, area);
            var overlay = new Canvas { IsHitTestVisible = false };
            host.Children.Add(overlay);
            overlay.Children.Add(cursor);
            Ellipse Dot(Brush color)
            {
                var point = new Ellipse
                {
                    Width = 7,
                    Height = 7,
                    Fill = color,
                    Stroke = Theme.Brush("CanvasBrush"),
                    StrokeThickness = 1,
                };
                overlay.Children.Add(point);
                return point;
            }
            cpuPoint = Dot(cpu.Stroke);
            gpuPoint = Dot(gpu.Stroke);
            bubble = new Border
            {
                Child = reading,
                Background = Theme.Brush("CanvasBrush"),
                Padding = new Thickness(6, 2, 6, 2),
                CornerRadius = new CornerRadius(5),
            };
            overlay.Children.Add(bubble);
            host.Focusable = true;
            host.GotKeyboardFocus += (_, _) => Move(Key.End);
            host.LostKeyboardFocus += (_, _) => Mark(-1);
            host.KeyDown += (_, e) => e.Handled = Move(e.Key);
            host.MouseMove += (_, e) => Inspect(e.GetPosition(host).X);
            host.MouseLeave += (_, _) =>
            {
                if (!host.IsKeyboardFocused)
                    Mark(-1);
            };
            Draw();
        }

        public void Draw()
        {
            PointCollection Points(Queue<int> series)
            {
                var result = new PointCollection(series.Count);
                int i = 31 - series.Count;
                foreach (var value in series)
                    result.Add(new Point(X(i++), Y(value)));
                return result;
            }
            cpu.Points = Points(cpus);
            gpu.Points = Points(gpus);
            var fill = gpu.Points.Clone();
            if (fill.Count > 1)
            {
                fill.Add(new Point(X(30), host.ActualHeight));
                fill.Add(new Point(fill[0].X, host.ActualHeight));
            }
            area.Points = fill;
            if (host.IsKeyboardFocused && selected >= 0)
                Mark(FirstIndex > 30 ? -1 : Math.Max(FirstIndex, selected));
            else if (host.IsMouseOver)
                Inspect(Mouse.GetPosition(host).X);
            else
                Mark(-1);
        }

        static int FirstIndex => 31 - Math.Max(cpus.Count, gpus.Count);

        internal int Selected => selected;

        internal bool Move(Key key)
        {
            if (FirstIndex > 30 || key is not (Key.Home or Key.End or Key.Left or Key.Right))
                return false;
            int next = key switch
            {
                Key.Home => FirstIndex,
                Key.Left when selected >= 0 => selected - 1,
                Key.Right when selected >= 0 => selected + 1,
                _ => 30,
            };
            Mark(Math.Clamp(next, FirstIndex, 30));
            return true;
        }

        void Inspect(double x)
        {
            int index = Math.Clamp(
                (int)Math.Round((x - 4) * 30 / Math.Max(1, host.ActualWidth - 8)),
                0,
                30
            );
            int next = index < FirstIndex ? -1 : index;
            if (selected != next)
                Mark(next);
        }

        void Mark(int index)
        {
            selected = index;
            bool inspect = selected >= 0;
            int offset = inspect ? 30 - selected : 0;
            double x = X(30 - offset);
            string Place(Ellipse point, Queue<int> values)
            {
                point.Visibility =
                    offset < values.Count ? Visibility.Visible : Visibility.Collapsed;
                if (offset >= values.Count)
                    return "—";
                int v = values.ElementAt(values.Count - offset - 1);
                Canvas.SetLeft(point, x - 3.5);
                Canvas.SetTop(point, Y(v) - 3.5);
                return v + "%";
            }
            var c = Place(cpuPoint, cpus);
            var g = Place(gpuPoint, gpus);
            cursor.Visibility = bubble.Visibility = inspect
                ? Visibility.Visible
                : Visibility.Collapsed;
            if (!inspect)
            {
                System.Windows.Automation.AutomationProperties.SetItemStatus(host, "");
                return;
            }
            cursor.X1 = cursor.X2 = x;
            cursor.Y2 = host.ActualHeight;
            string time =
                offset < chartTimes.Count
                    ? chartTimes.ElementAt(chartTimes.Count - offset - 1).ToString("HH:mm:ss")
                    : "";
            reading.Text = $"{time}   CPU {c}   GPU {g}";
            System.Windows.Automation.AutomationProperties.SetItemStatus(host, reading.Text);
            bubble.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(
                bubble,
                Math.Clamp(
                    x - bubble.DesiredSize.Width / 2,
                    0,
                    Math.Max(0, host.ActualWidth - bubble.DesiredSize.Width)
                )
            );
        }
    }

    static void Plot()
    {
        mainHistory ??= new LoadHistory(
            Control<Grid>("Plot"),
            Control<Polyline>("TrendC"),
            Control<Polyline>("TrendG")
        );
        mainHistory.Draw();
    }

    static void Graph()
    {
        widgetHistory ??= new LoadHistory(
            WidgetControl<Grid>("ChartSurface"),
            WidgetControl<Polyline>("LineC"),
            WidgetControl<Polyline>("LineG")
        );
        widgetHistory.Draw();
    }
}
