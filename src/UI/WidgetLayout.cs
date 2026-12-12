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
        return null;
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
            widget.Height = Clamp(widget.Height, widget.MinHeight, (a.Height - 12) / sy);
            int x = a.Left + ToPixels(a.Width - widget.Width * sx, offsetX);
            int y = a.Top + ToPixels(a.Height - widget.Height * sy, offsetY);
            widget.Left = x / sx;
            widget.Top = y / sy;
            if (!widget.IsVisible)
                widget.Show();
            SetWindowPos(hw.Handle, IntPtr.Zero, x, y, 0, 0, 0x15);
            WidgetButton("Move").Content = Friendly(NameFor(scr)) + "  →";
            LayoutHud();
            PaintWidget();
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
                widget.Left * trans.M11 - a.Left
            );
            offsetY = ToOffset(
                a.Height - widget.Height * trans.M22,
                widget.Top * trans.M22 - a.Top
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
        WidgetControl<StackPanel>("Controls").Visibility = Compact
            ? Visibility.Collapsed
            : Visibility.Visible;
        WidgetButton("Fold").Content = Compact ? "+" : "−";
        if (Compact)
            WidgetControl<Border>("WPicker").Visibility = Visibility.Collapsed;
        double scale = Clamp(
            Math.Min(widget.Width / 345, (widget.Height - 25) / (Compact ? 170 : 402)),
            1,
            1.65
        );
        WidgetControl<Grid>("Body").LayoutTransform = new ScaleTransform(scale, scale);
        if (!Compact)
            fullHeight = widget.Height;
        if (widgetRanks != null && widget.IsVisible)
            Safe(PaintWidget);
    }

    static void Fold()
    {
        if (!Compact)
            fullHeight = widget.Height;
        widget.Height = Compact ? fullHeight : 201;
        LayoutHud();
        Place();
        if (!Compact)
            Fade(WidgetControl<StackPanel>("Controls"));
        Remember(true);
    }
}
