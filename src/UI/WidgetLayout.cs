using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace KvoStava;

internal static partial class Desktop
{
    enum WidgetPresentation
    {
        Thin,
        Compact,
        Expanded,
    }

    const double ThinWidgetHeight = 86;
    const double CompactWidgetMinimum = 192;
    const double ExpandedWidgetMinimum = 370;
    static double compactHeight = 220;
    static WidgetPresentation? lastWidgetView;

    static WidgetPresentation WidgetView =>
        fittedPresentation is { } view && Math.Abs(widget.Height - fittedHeight) < .5
            ? view
            : InferPresentation(widget.Height);

    static Forms.Screen ScreenFor(string m)
    {
        try
        {
            var found = Panel
                .All()
                .FirstOrDefault(p => p.model == m || p.device == m || p.Identity == m);
            if (found != null)
                return Forms.Screen.AllScreens.FirstOrDefault(x => x.DeviceName == found.device);
        }
        catch (Exception error)
        {
            System.Diagnostics.Trace.WriteLine(error.Message);
        }
        return Forms.Screen.AllScreens.FirstOrDefault(x => x.DeviceName == m);
    }

    static string NameFor(Forms.Screen scr)
    {
        try
        {
            var panels = Panel.All().ToArray();
            var p = panels.FirstOrDefault(v => v.device == scr.DeviceName);
            if (p != null)
                return
                    string.IsNullOrWhiteSpace(p.model) || panels.Count(x => x.model == p.model) > 1
                    ? p.Identity
                    : p.model;
        }
        catch (Exception error)
        {
            System.Diagnostics.Trace.WriteLine(error.Message);
        }
        return scr.DeviceName;
    }

    static string Friendly(string s)
    {
        if (s.Length == 16 && s.All(Uri.IsHexDigit))
            return "Display " + (ScreenFor(s)?.DeviceName.LastOrDefault().ToString() ?? "");
        return s.Length > 10 ? s.Substring(0, 9) + "…" : s;
    }

    static double Clamp(double x, double min, double max)
    {
        return Math.Max(min, Math.Min(max, x));
    }

    // Round both conversions. Truncating the offset in either direction causes drift on every restart.
    static int ToPixels(double span, int offset) =>
        (int)Math.Round(Math.Max(0, span) * offset / 1000);

    static int ToOffset(double span, double pixels) =>
        (int)Math.Round(Clamp(1000 * pixels / Math.Max(1, span), 0, 1000));

    static void Place()
    {
        if (!enabled)
            return;
        placing = true;
        try
        {
            var scr = ScreenFor(model)
                ?? Forms.Screen.AllScreens.FirstOrDefault(display => !display.Primary)
                ?? Forms.Screen.PrimaryScreen;
            var a = scr.WorkingArea;
            var hw = new WindowInteropHelper(widget);
            hw.EnsureHandle();
            var transform = HwndSource.FromHwnd(hw.Handle).CompositionTarget.TransformToDevice;
            double sx = transform.M11,
                sy = transform.M22;
            widget.Width = Clamp(widget.Width, widget.MinWidth, (a.Width - 12) / sx);
            FitWidgetContentHeight(WidgetView);
            fittedHeight = Clamp(widget.Height, widget.MinHeight, (a.Height - 12) / sy);
            widget.Height = fittedHeight;
            int x = a.Left + ToPixels(a.Width - widget.Width * sx, offsetX);
            int y = a.Top + ToPixels(a.Height - widget.Height * sy, offsetY);
            widget.Left = x / sx;
            widget.Top = y / sy;
            if (!widget.IsVisible)
                widget.Show();
            SetWindowPos(hw.Handle, IntPtr.Zero, x, y, 0, 0, 0x15);
            ClampWidgetToScreen();
            LayoutHud();
        }
        finally
        {
            placing = false;
        }
    }

    static void Remember(bool position)
    {
        if (widget == null || testing)
            return;
        if (position && widget.IsVisible)
        {
            var scr = Forms.Screen.FromHandle(new WindowInteropHelper(widget).Handle);
            var a = scr.WorkingArea;
            model = NameFor(scr);
            var trans = PresentationSource.FromVisual(widget).CompositionTarget.TransformToDevice;
            offsetX = ToOffset(
                a.Width - widget.Width * trans.M11,
                widget.PointToScreen(new Point()).X - a.Left
            );
            offsetY = ToOffset(
                a.Height - widget.Height * trans.M22,
                widget.PointToScreen(new Point()).Y - a.Top
            );
        }
        var temp = widgetPath + ".tmp";
        File.WriteAllText(
            temp,
            string.Join(
                "|",
                enabled ? 1 : 0,
                model,
                offsetX,
                offsetY,
                (int)Math.Round(widget.Width),
                (int)Math.Round(widget.Height),
                widget.Topmost ? 1 : 0,
                opacity,
                (int)fullHeight
            )
        );
        if (File.Exists(widgetPath))
            File.Replace(temp, widgetPath, null);
        else
            File.Move(temp, widgetPath);
        saveAt = DateTime.MaxValue;
        SaveWidgetSizing();
    }

    static void Later()
    {
        if (!placing && widget.IsVisible)
            saveAt = DateTime.UtcNow.AddMilliseconds(450);
    }

    static void LayoutHud()
    {
        if (widget == null)
            return;
        var view = WidgetView;
        bool thin = view == WidgetPresentation.Thin;
        bool expanded = view == WidgetPresentation.Expanded;
        LayoutWidgetModules(view);
        WidgetVisible("StatusRow", !thin);
        WidgetVisible("ThinStatus", thin);
        WidgetControl<Grid>("Body").Margin = thin
            ? new Thickness(7, 2, 7, 3)
            : new Thickness(10, 6, 10, 7);
        WidgetControl<DockPanel>("Header").Margin = new Thickness(1, 0, 1, thin ? 0 : 4);
        WidgetControl<Grid>("Readings").Margin = new Thickness(-2, 0, -2, thin ? 0 : 4);
        var status = WidgetControl<DockPanel>("StatusRow");
        status.Margin = new Thickness(0, 0, 0, expanded ? 5 : 2);
        status.Height = 30;
        for (int i = 0; i < metricTextIds.Length; i++)
        {
            var card = WidgetControl<Border>("Metric" + i);
            card.Padding = new Thickness(0, 0, 0, thin ? 4 : 6);
            WidgetControl<TextBlock>(metricTextIds[i]).FontSize =
                largeWidgetText ? 30
                : thin ? 19
                : expanded ? 22
                : 20;
        }
        if (view != lastWidgetView)
        {
            WidgetControl<Border>("WPicker").Visibility = Visibility.Collapsed;
            if (lastWidgetView.HasValue)
                Fade(WidgetControl<UIElement>(expanded ? "ContextCard" : "Readings"));
            lastWidgetView = view;
        }
        WidgetControl<ContentControl>("WidgetRanks").Margin =
            !thin && !expanded ? new Thickness(0, 0, 6, 0) : new Thickness();
        var toggle = WidgetButton("Fold");
        toggle.Content ??= new TextBlock
        {
            Text = "\uE740",
            FontFamily = new FontFamily("Segoe MDL2 Assets"),
        };
        AutomationProperties.SetName(toggle, toggle.ToolTip.ToString());
        AutomationProperties.SetItemStatus(toggle, WidgetSizeLabel(view));
        if (!placing)
        {
            if (expanded && widget.Height >= ExpandedWidgetMinimum)
                fullHeight = widget.Height;
            else if (!thin && widget.Height < ExpandedWidgetMinimum)
                compactHeight = widget.Height;
        }
        if (widgetRanks != null && widget.IsVisible)
            Safe(PaintWidget);
    }

    static void Fold() =>
        SetWidgetView(Compact ? WidgetPresentation.Expanded : WidgetPresentation.Compact);

    static void SetWidgetView(WidgetPresentation view)
    {
        if (WidgetView == view)
            return;
        ApplyWidgetView(view);
    }

    static double PreferredWidgetHeight(WidgetPresentation view) =>
        view switch
        {
            WidgetPresentation.Thin => ThinWidgetHeight,
            WidgetPresentation.Compact => compactHeight,
            _ => fullHeight,
        };

    static void ApplyWidgetView(WidgetPresentation view)
    {
        fittedPresentation = view;
        fittedHeight = PreferredWidgetHeight(view);
        widget.Height = fittedHeight;
        FitWidgetContentHeight(view);
        if (enabled)
            Place();
        else
            LayoutHud();
        Remember(true);
    }
}
