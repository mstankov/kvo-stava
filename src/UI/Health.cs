using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace KvoStava;

internal static partial class Desktop
{
    static readonly Brush cautionFill = new SolidColorBrush(Color.FromRgb(90, 60, 18));
    static readonly LoadReview review = new();
    static SustainedLoad ramPressure => review.Resources[2];
    static SustainedLoad vramPressure => review.Resources[3];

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
                ? $"Only {CurrentReading.Free:0.00} GiB VRAM free. Review graphics memory use if frames stutter."
            : CoolingSummary();
        var telemetry = HealthReading(cooling);
        reading.Text = compact && telemetry == "GPU sensors unavailable" ? "GPU —" : telemetry;
        reading.Foreground = label == "" ? Theme.Brush("Muted") : Theme.Brush("TextBrush");
        button.CommandParameter = metric;
        var action = compact ? WidgetButton("WidgetReview") : ButtonNamed("ReviewLoad");
        var current = ActiveIssue();
        action.Content =
            (compact ? L("Review", "Преглед") : L("Review load", "Преглед"))
            + (current.Count > 0 ? " · " + current.Count : "");
        bool normalGaming =
            CurrentState is PlayState.Playing or PlayState.External
            && review.Count == 1
            && review.Resources[1].Active;
        action.Background =
            current.Severity >= 2 && !normalGaming ? cautionFill : Theme.Brush("ControlFill");
        action.ToolTip =
            review.Count > 0
                ? "Sustained pressure · " + review.Summary
                : "Check CPU, GPU and memory pressure · Ctrl+R in the dashboard";
        button.Background =
            fan ? Brushes.Maroon
            : label != "" ? cautionFill
            : Brushes.Transparent;
        var badge = (TextBlock)Window.GetWindow(button).FindName(reading.Name + "Badge");
        badge.Text = label;
        badge.Visibility = label == "" ? Visibility.Collapsed : Visibility.Visible;
        badge.Foreground = fan ? Theme.Brush("TextBrush") : Theme.Brush("Advisory");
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
        if (button.CommandParameter is int metric && metric >= 0)
        {
            OpenProcesses(Window.GetWindow(button), metric, true);
            return;
        }
        Show();
        Tab(6);
        if (page != 6)
            return;
        Control<Expander>("CoolDetails").IsExpanded = true;
        PaintCooling();
        dashboard.UpdateLayout();
        Control<TextBlock>("CoolState").BringIntoView();
    }
}
