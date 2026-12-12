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

    static string[] lines() => File.ReadAllLines(schedule);

    static void SetupDisplays()
    {
        if (!File.Exists(schedule))
            File.WriteAllLines(
                schedule,
                ["07:00 Morning", "12:00 Afternoon", "18:00 Evening", "23:00 Night"]
            );
        try
        {
            brightness.Load();
        }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException)
        {
            Notify("Check saved brightness profiles.");
            paused = true;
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
        var host = Control<StackPanel>("DisplayRows");
        host.Children.Clear();
        sliders.Clear();
        var screens = DisplayInventory.Connected();
        if (screens.Count == 0)
            host.Children.Add(new TextBlock { Text = "No compatible displays detected." });
        foreach (var screen in screens)
        {
            var profile = brightness.Find(screen);
            var row = new DockPanel { Margin = new Thickness(0, 6, 0, 4) };
            var toggle = new Button
            {
                Content = profile?.Enabled == true ? "Stop managing" : "Set up",
                Width = 142,
            };
            DockPanel.SetDock(toggle, Dock.Right);
            row.Children.Add(toggle);
            row.Children.Add(
                new TextBlock
                {
                    Text = DisplayInventory.Describe(screen),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                }
            );
            host.Children.Add(row);
            toggle.Click += (s, e) =>
                Safe(() =>
                {
                    if (profile?.Enabled == true)
                    {
                        profile.Enabled = false;
                        brightness.Save();
                    }
                    else
                        brightness.Probe(screen);
                    RenderScreens();
                    Notify("Brightness controls updated. Edit a period and save to apply.");
                });
            if (profile?.Enabled != true)
                continue;
            var line = new DockPanel();
            var label = new TextBlock { Width = 84 };
            line.Children.Add(label);
            var slider = new Slider
            {
                Minimum = profile.Hdr ? 80 : 0,
                Maximum = profile.Hdr ? 300 : 100,
                IsSnapToTickEnabled = true,
                Value = profile.Levels[slot],
            };
            void Update() => label.Text = slider.Value + (profile.Hdr ? " nits" : "%");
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

        status = label + "  " + brightness.Apply(period, elapsed, gameId: running?.ID);
    }

    static void Restore()
    {
        var error = brightness.Apply(0, 0, true);
        if (error.Length > 0)
            Log(error);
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
            return k != null && (string)k.GetValue(valueName) == command;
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
                throw new Exception("Another KVO STAVA installation is registered.");
        }
    }
}
