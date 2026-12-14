using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace KvoStava;

internal static partial class Desktop
{
    // A compact layout may need more height than an expanded one when ten readings
    // are enabled. Associate its intent with the fitted height, never the row count.
    static WidgetPresentation? fittedPresentation;
    static double fittedHeight;
    static bool largeWidgetText;
    static string WidgetSizingPath => Path.Combine(LocalData.Root, "WidgetSizing.txt");

    static WidgetPresentation InferPresentation(double height) =>
        height < CompactWidgetMinimum ? WidgetPresentation.Thin
        : height < ExpandedWidgetMinimum ? WidgetPresentation.Compact
        : WidgetPresentation.Expanded;

    static (WidgetPresentation View, bool Large) ReadWidgetSizing(string text, int height)
    {
        string[] fields = text.Split('|');
        if (fields.Length != 4 || fields[0] != "v1" || fields[3] is not ("1" or "0"))
            return (InferPresentation(height), false);
        var view =
            int.TryParse(fields[1], out int saved)
            && height == saved
            && Enum.TryParse<WidgetPresentation>(fields[2], out var preset)
            && Enum.IsDefined(preset)
                ? preset
                : InferPresentation(height);
        return (view, fields[3] == "1");
    }

    static void RestoreWidgetSizing()
    {
        if (testing || !File.Exists(WidgetSizingPath))
            return;
        try
        {
            var stored = ReadWidgetSizing(
                File.ReadAllText(WidgetSizingPath),
                (int)Math.Round(widget.Height)
            );
            largeWidgetText = stored.Large;
            fittedPresentation = stored.View;
            fittedHeight = widget.Height;
            ArrangeWidgetModules();
            FitWidgetContentHeight(stored.View);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log(error.Message);
            Notify(
                L(
                    "Widget size unavailable. Reapply your layout in Settings.",
                    "Размерът на уиджета е недостъпен. Приложете оформлението отново от Настройки."
                )
            );
        }
    }

    static void SaveWidgetSizing()
    {
        if (testing)
            return;
        string text =
            $"v1|{(int)Math.Round(widget.Height)}|{WidgetView}|{(largeWidgetText ? 1 : 0)}";
        var temp = WidgetSizingPath + ".tmp";
        File.WriteAllText(temp, text);
        File.Move(temp, WidgetSizingPath, true);
    }

    static double WidgetMinimumFor(WidgetPresentation view, int count, double width, bool large)
    {
        int columns = Math.Max(1, (int)((width - 18) / (large ? 140 : 74)));
        int extra = Math.Max(0, (count - 1) / columns);
        double height = view switch
        {
            WidgetPresentation.Thin => ThinWidgetHeight,
            WidgetPresentation.Compact => CompactWidgetMinimum,
            _ => ExpandedWidgetMinimum,
        };
        return height + extra * (large ? 70 : 56) + (large ? 20 : 0);
    }

    static double ClampWidgetSpan(
        double proposed,
        double minimum,
        double maximum,
        double edge,
        double origin,
        double scale
    ) => Clamp(proposed, minimum, Math.Min(maximum, (edge - origin) / scale));

    static void ResizeWidget(double dx, double dy)
    {
        var handle = new WindowInteropHelper(widget).Handle;
        var area = Forms.Screen.FromHandle(handle).WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(widget);
        var origin = widget.PointToScreen(new Point());
        var view = WidgetView;
        widget.Width = ClampWidgetSpan(
            widget.Width + dx,
            widget.MinWidth,
            widget.MaxWidth,
            area.Right,
            origin.X,
            dpi.DpiScaleX
        );
        double height = ClampWidgetSpan(
            widget.Height + dy,
            widget.MinHeight,
            widget.MaxHeight,
            area.Bottom,
            origin.Y,
            dpi.DpiScaleY
        );
        if (dy != 0)
            view = InferPresentation(height);
        fittedPresentation = view;
        fittedHeight = height;
        widget.Height = height;
    }

    static void FinishWidgetResize()
    {
        FitWidgetContentHeight(WidgetView);
        ClampWidgetToScreen();
        Later();
    }

    static void ClampWidgetToScreen()
    {
        if (!widget.IsVisible)
            return;
        var handle = new WindowInteropHelper(widget).Handle;
        var area = Forms.Screen.FromHandle(handle).WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(widget);
        var origin = widget.PointToScreen(new Point());
        var view = WidgetView;
        widget.Width = Clamp(widget.Width, widget.MinWidth, area.Width / dpi.DpiScaleX);
        fittedPresentation = view;
        fittedHeight = Clamp(widget.Height, widget.MinHeight, area.Height / dpi.DpiScaleY);
        widget.Height = fittedHeight;
        int left = (int)Clamp(
            origin.X,
            area.Left,
            area.Right - Math.Ceiling(widget.Width * dpi.DpiScaleX)
        );
        int top = (int)Clamp(
            origin.Y,
            area.Top,
            area.Bottom - Math.Ceiling(widget.Height * dpi.DpiScaleY)
        );
        if (origin.X != left || origin.Y != top)
            SetWindowPos(handle, IntPtr.Zero, left, top, 0, 0, 0x15);
    }

    static void SetLargeWidgetText(bool large)
    {
        largeWidgetText = large;
        var view = WidgetView;
        ArrangeWidgetModules();
        ApplyWidgetView(view);
    }

    static void ApplyWidgetOpacity()
    {
        // Keep text fully opaque over bright desktops. Apply the user's opacity
        // to the shell and add a separate scrim below the content at low opacity.
        widget.Opacity = 1;
        double alpha = SystemParameters.HighContrast ? 1 : opacity / 100d;
        WidgetControl<Border>("ShellFill").Opacity = alpha;
        WidgetControl<Border>("Scrim").Opacity = alpha < .85 ? (.85 - alpha) / (1 - alpha) : 0;
    }

    static void PaintWidgetFrames(PlayState state, bool gameFocus, bool hasIssue)
    {
        bool measured =
            gameFocus && state == PlayState.Playing && widgetTiming is { Reliable: true };
        WidgetVisible("FrameStats", measured);
        if (!gameFocus)
            return;
        // A warning takes over the header, so repeat the title in the context
        // panel only in that case. The launch cap and measured result stay separate.
        WidgetVisible("PlayingHeader", hasIssue);
        if (!measured)
            return;
        WidgetVisible("WNote", !string.IsNullOrEmpty(advice) && !bulgarian);
        Write("MeasuredFps", $"{widgetTiming.Fps:0}");
        Write("MeasuredLow", $"{widgetTiming.Low:0}");
        Write("MeasuredP99", $"{widgetTiming.P99:0.#}");
        Write("LowLabel", L("1% low", "1% ниски"));
        WidgetControl<System.Windows.Controls.Primitives.UniformGrid>("FrameStats").ToolTip =
            WidgetFrameDetail();
        System.Windows.Automation.AutomationProperties.SetName(
            WidgetControl<TextBlock>("MeasuredFps"),
            WidgetFrameDetail()
        );
    }
}
