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
    static int displayRevision;

    static string ScheduleSummary()
    {
        if (!brightness.Profiles.Any(p => p.Enabled))
            return L(
                "Select Set up next to a compatible monitor.",
                "Изберете настройване за съвместим монитор."
            );
        if (paused)
            return L(
                "Paused at current levels · Select Automatic to resume",
                "Пауза · Изберете Автоматично за продължаване"
            );
        if (displayIssue.Length > 0)
            return displayIssue;
        if (manual.Length > 0)
            return L(
                "Holding " + manual + " until you switch back to Automatic",
                "Задържане на " + Translate(manual) + " до връщане на Автоматично"
            );
        var now = DateTime.Now;
        int n = Period(now.Hour * 60 + now.Minute, out var label, out _);
        var next = Row((n + 1) % 4);
        return L(
            $"Automatic · {label} now · {next[1]} starts at {next[0]}",
            $"Автоматично · {Translate(label)} · {Translate(next[1])} от {next[0]}"
        );
    }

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
        var revision = displayRevision;
        var refresh = ButtonNamed("ReadDisplays");
        refresh.IsEnabled = false;
        try
        {
            var screens = DisplayInventory.Connected();
            // One DDC request may be slow. Never poll on the UI thread during normal use.
            var levels = testing
                ? screens.Select(ReadLevel).ToArray()
                : await Task.Run(() => screens.Select(ReadLevel).ToArray());
            if (revision != displayRevision || page != 1)
                return;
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
                Line(screen.model, 16, Theme.Brush("TextBrush"), true);
                Line(
                    $"{screen.Width} × {screen.Height}"
                        + (screen.RefreshHz > 0 ? $"   ·   {screen.RefreshHz} Hz" : ""),
                    12,
                    Theme.Brush("Muted")
                );
                Line(
                    screen.HDR ? L("SDR white level", "Бяло за SDR") : L("Brightness", "Яркост"),
                    13,
                    Theme.Brush("Muted")
                );
                Line(
                    Translate(levels[i]),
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
                Line(Translate(target), 13, Theme.Brush("Muted"));
                if (screen.CanManage)
                {
                    var jump = new Button
                    {
                        Content =
                            profile?.Enabled == true
                                ? L("Edit schedule", "График")
                                : L("Set up", "Настройване"),
                        Height = 34,
                        FontSize = 13,
                        Margin = new Thickness(0, 7, 0, 0),
                    };
                    jump.Click += (_, _) =>
                    {
                        var match = Control<StackPanel>("DisplayRows")
                            .Children.OfType<DockPanel>()
                            .FirstOrDefault(row => Equals(row.Tag, (screen.Identity, screen.HDR)));
                        if (match == null)
                        {
                            Notify("Display changed. Refresh the list.");
                            return;
                        }
                        match.BringIntoView();
                        if (
                            profile?.Enabled == true
                            && sliders.TryGetValue(profile, out var slider)
                        )
                            slider.Focus();
                        else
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
                    new TextBlock
                    {
                        Text = L(
                            "No active displays reported. Try Refresh.",
                            "Няма открити дисплеи. Опреснете."
                        ),
                    }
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
            nextMonitorRead =
                revision == displayRevision ? DateTime.UtcNow.AddSeconds(15) : DateTime.MinValue;
        }
    }
}
