using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace KvoStava;

internal static partial class Desktop
{
    static string[] Row(int idx)
    {
        return lines()[idx].Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
    }

    static void Fill()
    {
        var now = DateTime.Now;
        string label;
        Period(now.Hour * 60 + now.Minute, out label, out _);
        for (int i = 0; i < 4; i++)
            if (label == Row(i)[1])
                slot = i;
        EditPeriod(slot);
    }

    static void EditPeriod(int n)
    {
        slot = n;
        for (int i = 0; i < 4; i++)
        {
            var r = Row(i);
            ButtonNamed("Slot" + i).Content = Translate(r[1]) + "   " + r[0];
            Highlight("Slot" + i, slot == i);
        }
        var row = Row(slot);
        Text("SlotTitle", L(row[1] + " brightness", "Яркост · " + Translate(row[1])));
        Control<TextBox>("StartTime").Text = row[0];
        RenderScreens();
    }

    static void SaveLevels()
    {
        var a = lines();
        var row = Row(slot);
        if (
            !TimeSpan.TryParseExact(
                Control<TextBox>("StartTime").Text.Trim(),
                @"hh\:mm",
                System.Globalization.CultureInfo.InvariantCulture,
                out _
            )
        )
            throw new IOException("Enter a 24-hour time such as 23:30.");
        var times = Enumerable
            .Range(0, 4)
            .Select(i =>
                TimeSpan.ParseExact(
                    i == slot ? Control<TextBox>("StartTime").Text.Trim() : Row(i)[0],
                    @"hh\:mm",
                    System.Globalization.CultureInfo.InvariantCulture
                )
            )
            .ToArray();
        if (times.Distinct().Count() != 4 || !times.SequenceEqual(times.OrderBy(t => t)))
            throw new Exception("Keep the four start times in order, from morning to night.");
        a[slot] = times[slot].ToString(@"hh\:mm") + " " + row[1];
        if (sliders.Count > 0)
        {
            var screens = DisplayInventory.Connected();
            if (
                sliders.Keys.Any(p =>
                    screens.Count(s => s.Identity == p.Id) != 1
                    || !screens.Any(s => s.Identity == p.Id && s.HDR == p.Hdr && s.CanManage)
                )
            )
                throw new IOException(
                    L(
                        "The display changed. Reconnect it or discard this draft and refresh.",
                        "Дисплеят се промени. Свържете го отново или отхвърлете промените и опреснете."
                    )
                );
        }
        var original = sliders.Keys.ToDictionary(p => p, p => p.Levels[slot]);
        File.WriteAllLines(schedule + ".tmp", a);
        bool saved = false;
        try
        {
            foreach (var pair in sliders)
                pair.Key.Levels[slot] = (int)pair.Value.Value;
            brightness.Save();
            saved = true;
            File.Replace(schedule + ".tmp", schedule, null);
            periods = a;
        }
        catch
        {
            foreach (var pair in original)
                pair.Key.Levels[slot] = pair.Value;
            if (saved)
                brightness.Save();
            throw;
        }
        Tick(true);
        EditPeriod(slot);
        Notify("Saved " + row[1] + "  ·  " + status);
    }
}
