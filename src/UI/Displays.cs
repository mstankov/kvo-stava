using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace KvoStava;

internal static partial class Desktop
{
    static readonly BrightnessService brightness = new();
    static readonly Dictionary<DisplayProfile, Slider> sliders = new();
    static readonly string schedule = Path.Combine(LocalData.Root, "Schedule.txt");
    static string manual = "",
        status = "";
    static bool paused;
    static System.Windows.Forms.NotifyIcon tray;
    static EventWaitHandle show,
        stop;

    static readonly string[] defaults =
    [
        "07:00 Morning",
        "12:00 Afternoon",
        "18:00 Evening",
        "23:00 Night",
    ];
    static string[] periods = defaults;

    static string[] lines() => periods.ToArray();

    static bool ValidSchedule(string[] rows)
    {
        if (rows.Length != 4)
            return false;
        int previousTime = -1;
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            var parts = row.Split(' ');
            if (
                parts.Length != 2
                || string.IsNullOrWhiteSpace(parts[1])
                || !names.Add(parts[1])
                || !TimeSpan.TryParseExact(
                    parts[0],
                    @"hh\:mm",
                    CultureInfo.InvariantCulture,
                    out var time
                )
                || time.TotalMinutes <= previousTime
            )
                return false;
            previousTime = (int)time.TotalMinutes;
        }
        return true;
    }

    static void SetupDisplays()
    {
        try
        {
            if (!File.Exists(schedule))
                SafeSave.Lines(schedule, defaults);
            var saved = File.ReadAllLines(schedule);
            if (!ValidSchedule(saved))
            {
                File.Copy(schedule, schedule + "." + DateTime.UtcNow.Ticks + ".bak");
                SafeSave.Lines(schedule, defaults);
                paused = true;
                Notify(
                    "Schedule damaged. A backup was kept. Review Displays and choose Automatic when ready."
                );
            }
            else
                periods = saved;
            brightness.Load();
        }
        catch (Exception e)
            when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            paused = true;
            Notify("Brightness paused. Check your saved display settings.");
            Log(e.Message);
        }
    }

    static int Period(int now, out string name, out int minutes)
    {
        var times = lines()
            .Select(l =>
                (int)
                    TimeSpan
                        .ParseExact(l.Split(' ')[0], @"hh\:mm", CultureInfo.InvariantCulture)
                        .TotalMinutes
            )
            .ToArray();
        int index = Array.FindLastIndex(times, t => t <= now);
        if (index < 0)
            index = 3;
        if (manual != "")
            index = Array.FindIndex(lines(), l =>
                l.EndsWith(" " + manual, StringComparison.Ordinal)
            );
        minutes = manual == "" ? (now - times[index] + 1440) % 1440 : 30;
        name = Row(index)[1];
        return index;
    }

    static void RenderScreens()
    {
        displayRevision++;
        var host = Control<StackPanel>("DisplayRows");
        host.Children.Clear();
        sliders.Clear();
        var screens = DisplayInventory.Connected();
        ReadDisplays();
        if (screens.Count == 0)
            host.Children.Add(new TextBlock { Text = "No compatible displays detected." });
        foreach (var screen in screens)
        {
            var profile = brightness.Find(screen);
            var row = new DockPanel
            {
                Tag = (screen.Identity, screen.HDR),
                Margin = new Thickness(0, 6, 0, 4),
            };
            var toggle = new Button
            {
                Content =
                    !screen.CanManage ? L("Read only", "Само четене")
                    : profile?.Enabled == true ? L("Stop managing", "Спри управление")
                    : L("Set up", "Настройване"),
                IsEnabled =
                    screen.CanManage && screens.Count(x => x.Identity == screen.Identity) == 1,
                Background = Theme.Brush("ControlFill"),
                Foreground = Theme.Brush("Accent"),
                FontSize = 13,
                Width = 142,
            };
            DockPanel.SetDock(toggle, Dock.Right);
            row.Children.Add(toggle);
            row.Children.Add(
                new TextBlock
                {
                    Text = (screens.IndexOf(screen) + 1) + "   " + screen.model,
                    FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                }
            );
            host.Children.Add(row);
            toggle.Click += (s, e) =>
                Safe(() =>
                {
                    if (PeriodDirty() && !ResolveEdits())
                        return;
                    var matching = DisplayInventory
                        .Connected()
                        .Where(x => x.Identity == screen.Identity)
                        .ToArray();
                    if (
                        matching.Length != 1
                        || !matching[0].CanManage
                        || matching[0].HDR != screen.HDR
                    )
                    {
                        Notify(
                            L(
                                "Display changed. Refresh before editing.",
                                "Екранът е променен. Опреснете преди редактиране."
                            )
                        );
                        return;
                    }
                    if (profile?.Enabled == true)
                    {
                        profile.Enabled = false;
                        try
                        {
                            brightness.Save();
                        }
                        catch
                        {
                            profile.Enabled = true;
                            throw;
                        }
                    }
                    else
                        brightness.Probe(matching[0]);
                    lastMinute = -1;
                    RenderScreens();
                    Refresh();
                    PaintWidget();
                    Notify("Brightness controls updated. Edit a period and save to apply.");
                });
            if (profile?.Enabled != true)
                continue;
            var line = new DockPanel();
            var label = new TextBlock
            {
                Width = 84,
                Foreground = Theme.Brush("Accent"),
                FontWeight = FontWeights.SemiBold,
            };
            line.Children.Add(label);
            var slider = new Slider
            {
                Minimum = profile.Hdr ? 80 : 0,
                Maximum = profile.Hdr ? 300 : 100,
                IsSnapToTickEnabled = true,
                Value = profile.Levels[slot],
            };
            void Update()
            {
                label.Text =
                    slider.Value
                    + (profile.Hdr ? " nits" : "%")
                    + (slider.Value != profile.Levels[slot] ? " *" : "");
                label.ToolTip =
                    slider.Value != profile.Levels[slot]
                        ? "Unsaved · Save this period to apply"
                        : "Saved target for this period";
            }
            System.Windows.Automation.AutomationProperties.SetName(
                slider,
                screen.model
                    + " · "
                    + Translate(Row(slot)[1])
                    + (
                        profile.Hdr
                            ? L(" · SDR white, nits", " · Бяло за SDR, нита")
                            : L(" · Brightness, percent", " · Яркост, проценти")
                    )
            );
            slider.ValueChanged += (s, e) => Update();
            Update();
            sliders[profile] = slider;
            line.Children.Add(slider);
            host.Children.Add(line);
        }
    }

    static void Tick(bool force)
    {
        if (paused)
            return;
        var now = DateTime.Now;
        var period = Period(now.Hour * 60 + now.Minute, out var label, out var elapsed);

        status = label;
        if (
            !force
            && lastMinute == now.Hour * 60 + now.Minute
            && lastGame == running?.ID
            && displayIssue == ""
        )
            return;
        nextMonitorRead = DateTime.MinValue;
        displayIssue = brightness.Apply(period, elapsed, gameId: running?.ID, force: force);
        lastMinute = now.Hour * 60 + now.Minute;
        lastGame = running?.ID;
    }

    static string displayIssue = "",
        lastGame;
    static int lastMinute = -1;

    static void Restore()
    {
        var error = brightness.Apply(0, 0, true);
        if (error.Length > 0)
            error = brightness.Apply(0, 0, true);
        if (error.Length > 0)
        {
            Log("Display restore · " + error);
            if (!testing && alerts)
                tray.ShowBalloonTip(
                    4500,
                    "Display restore incomplete",
                    error,
                    System.Windows.Forms.ToolTipIcon.Warning
                );
        }
        Quit();
    }

    const string runKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string valueName = "KvoStava";
    static string command
    {
        get { return "\"" + System.Windows.Forms.Application.ExecutablePath + "\" /startup"; }
    }

    static bool Startup()
    {
        using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(runKey))
        {
            return k != null && (k.GetValue(valueName) as string) == command;
        }
    }

    static void Toggle()
    {
        using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(runKey))
        {
            if (Startup())
                k.DeleteValue(valueName);
            else if (k.GetValue(valueName) == null)
                k.SetValue(valueName, command);
            else
                throw new Exception("Another WHAT NOW installation is registered.");
        }
    }
}
