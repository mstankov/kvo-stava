using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace KvoStava;

internal static partial class Desktop
{
    static DateTime nextMonitorRead;
    static bool readingDisplays;

    static void ShowPrimary()
    {
        var primary = DisplayInventory
            .Connected()
            .FirstOrDefault(p => p.device == Forms.Screen.PrimaryScreen?.DeviceName);
        Text(
            "PrimarySpec",
            primary == null
                ? "Primary display unavailable"
                : "Primary   ·   " + DisplayInventory.Describe(primary)
        );
    }

    static string ReadLevel(Panel p)
    {
        try
        {
            if (!p.CanManage)
                return "Unavailable";
            return p.HDR ? p.White + " nits" : p.Ddc() + "%";
        }
        catch (Exception e)
            when (e
                    is IOException
                        or UnauthorizedAccessException
                        or InvalidOperationException
                        or System.ComponentModel.Win32Exception
                        or System.Security.SecurityException
                        or NotSupportedException
            )
        {
            return p.HDR ? "White unavailable" : "DDC unavailable";
        }
    }

    static async void ReadDisplays()
    {
        if (readingDisplays)
            return;
        readingDisplays = true;
        var refresh = ButtonNamed("ReadDisplays");
        refresh.IsEnabled = false;
        try
        {
            var screens = DisplayInventory.Connected();
            // One DDC request may be slow. Never poll on the UI thread during normal use.
            var levels = testing
                ? screens.Select(ReadLevel).ToArray()
                : await Task.Run(() => screens.Select(ReadLevel).ToArray());
            var host = Control<UniformGrid>("MonitorCards");
            host.Children.Clear();
            host.Columns = Math.Clamp(screens.Count, 1, 3);
            int index = Period(DateTime.Now.Hour * 60 + DateTime.Now.Minute, out var label, out _);
            for (int i = 0; i < screens.Count; i++)
            {
                var screen = screens[i];
                var profile = brightness.Find(screen);
                bool main = screen.device == Forms.Screen.PrimaryScreen?.DeviceName;
                var content = new StackPanel();
                void Line(string text, double size, Brush ink, bool bold = false)
                {
                    content.Children.Add(
                        new TextBlock
                        {
                            Text = text,
                            ToolTip = text,
                            FontSize = size,
                            Foreground = ink,
                            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                            Margin = new Thickness(0, 1, 0, 1),
                            TextTrimming = TextTrimming.CharacterEllipsis,
                        }
                    );
                }
                Line(
                    (main ? L("PRIMARY ", "ОСНОВЕН ") : L("DISPLAY ", "ЕКРАН "))
                        + (i + 1)
                        + (
                            !screen.ModeKnown ? ""
                            : screen.HDR ? "    HDR"
                            : "    SDR"
                        ),
                    11,
                    Theme.Brush("Secondary"),
                    true
                );
                Line(screen.model, 15, Brushes.White, true);
                Line(
                    $"{screen.Width} × {screen.Height}"
                        + (screen.RefreshHz > 0 ? $"   ·   {screen.RefreshHz} Hz" : ""),
                    12,
                    Brushes.LightSteelBlue
                );
                Line(
                    levels[i],
                    levels[i].Contains("unavailable", StringComparison.OrdinalIgnoreCase) ? 14 : 20,
                    Theme.Brush("Accent"),
                    true
                );
                string target =
                    !screen.CanManage ? "Read only"
                    : profile?.Enabled != true ? "Unmanaged"
                    : paused ? "Paused"
                    : label
                        + " target   "
                        + Math.Min(
                            screen.HDR ? 300 : 100,
                            profile.Levels[index]
                                + (
                                    screen.HDR
                                    && running != null
                                    && profile.GameBoost?.TryGetValue(running.ID, out int boost)
                                        == true
                                        ? boost
                                        : 0
                                )
                        )
                        + (screen.HDR ? " nits" : "%");
                Line(target, 12, Brushes.LightSteelBlue);
                if (screen.CanManage)
                {
                    var jump = new Button
                    {
                        Content =
                            profile?.Enabled == true
                                ? L("Edit schedule", "График")
                                : L("Find setup", "Настройване"),
                        Height = 28,
                        FontSize = 13,
                        Margin = new Thickness(0, 7, 0, 0),
                    };
                    jump.Click += (_, _) =>
                    {
                        var match = Control<StackPanel>("DisplayRows")
                            .Children.OfType<DockPanel>()
                            .FirstOrDefault(row => Equals(row.Tag, screen.device));
                        if (match == null)
                        {
                            Notify("Display changed. Refresh the list.");
                            return;
                        }
                        match.BringIntoView();
                        match.Children.OfType<Button>().FirstOrDefault()?.Focus();
                        Fade(match);
                    };
                    content.Children.Add(jump);
                }
                host.Children.Add(
                    new Border
                    {
                        Background = Theme.Brush("CanvasBrush"),
                        BorderBrush = Theme.Brush(main ? "Accent" : "ControlFill"),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(10),
                        Margin = new Thickness(4),
                        Padding = new Thickness(12, 9, 12, 9),
                        Child = content,
                    }
                );
            }
            if (screens.Count == 0)
                host.Children.Add(
                    new TextBlock { Text = "No active displays reported. Try Refresh." }
                );
        }
        catch (Exception error)
        {
            Notify("Display readings unavailable. Try Refresh.");
            System.Diagnostics.Trace.WriteLine(error);
        }
        finally
        {
            readingDisplays = false;
            refresh.IsEnabled = true;
            nextMonitorRead = DateTime.UtcNow.AddSeconds(15);
        }
    }
}
