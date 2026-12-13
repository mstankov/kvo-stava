using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace KvoStava;

// A short dip during loading should never become a persistent warning.
internal sealed class MemoryPressure
{
    DateTime? since;
    DateTime last;
    internal bool Active { get; private set; }

    internal void Update(DateTime time, double free, double total)
    {
        if (
            time < last
            || (time - last).TotalSeconds > 12
            || !(total > 0 && free >= 0 && free <= total)
            || free >= Math.Min(total * .08, 2)
        )
        {
            Active = false;
            since = null;
        }
        last = time;
        if (!(total > 0 && free >= 0 && free < Math.Min(total * .05, 1)))
        {
            since = null;
            return;
        }
        since ??= time;
        Active |= (time - since.Value).TotalSeconds >= 15;
    }
}

internal static partial class Desktop
{
    static readonly Brush cautionFill = new SolidColorBrush(Color.FromRgb(90, 60, 18));
    static readonly MemoryPressure ramPressure = new(),
        vramPressure = new();

    static string HealthReading(CoolingView cooling)
    {
        if (cooling?.Current.Celsius is not int c)
            return GpuDetails(data);
        return cooling.Current.Watts is int w ? $"{c} °C · {w} W" : $"{c} °C";
    }

    static void PaintHealth(Button button, TextBlock reading, bool compact)
    {
        var cooling = FreshCooling();
        var fan = cooling?.StoppedFan == true;
        var heat = cooling?.Warning != null;
        int metric =
            heat ? -1
            : ramPressure.Active ? 3
            : vramPressure.Active ? 2
            : -1;
        string label =
            fan ? "⚠ Fan"
            : heat ? "⚠ Heat"
            : metric == 3 ? "⚠ Low RAM"
            : metric == 2 ? "⚠ Low VRAM"
            : "";
        string detail =
            metric == 3
                ? $"Only {data.Ram:0.00} GiB RAM available. Review memory use before starting another workload."
            : metric == 2
                ? $"Only {data.Free:0.00} GiB VRAM free. Review graphics memory use if frames stutter."
            : CoolingSummary();
        var telemetry = HealthReading(cooling);
        reading.Text = compact && telemetry == "GPU sensors unavailable" ? "GPU —" : telemetry;
        reading.Foreground = label == "" ? Brushes.LightSteelBlue : Brushes.White;
        button.Tag = metric;
        button.Background =
            fan ? Brushes.Maroon
            : label != "" ? cautionFill
            : Brushes.Transparent;
        var badge = (TextBlock)Window.GetWindow(button).FindName(reading.Name + "Badge");
        badge.Text = label;
        badge.Visibility = label == "" ? Visibility.Collapsed : Visibility.Visible;
        badge.Foreground = fan ? Brushes.White : Brushes.PeachPuff;
        button.ToolTip =
            telemetry
            + "\n"
            + detail
            + "\n"
            + (metric < 0 ? "Open cooling history" : "View processes by memory use");
        AutomationProperties.SetName(button, button.ToolTip.ToString());
    }

    static void OpenHealth(Button button)
    {
        if (button.Tag is int metric && metric >= 0)
        {
            OpenProcesses(Window.GetWindow(button), metric, true);
            return;
        }
        Show();
        Tab(3);
        if (page != 3)
            return;
        Control<Expander>("CoolDetails").IsExpanded = true;
        PaintCooling();
        dashboard.UpdateLayout();
        Control<TextBlock>("CoolState").BringIntoView();
    }
}
