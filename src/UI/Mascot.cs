using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Image = System.Windows.Controls.Image;

namespace KvoStava;

internal static class Mascot
{
    static readonly string[] files = ["calm", "wonder", "stress", "blown"];
    public static readonly string[] States = ["Calm", "Curious", "Under load", "Mind blown"];
    static readonly Dictionary<int, Icon> icons = new();

    static Stream Resource(int index, string extension) =>
        typeof(Mascot).Assembly.GetManifestResourceStream(files[index] + extension);

    public static Icon IconFor(int index)
    {
        if (!icons.TryGetValue(index, out var icon))
        {
            using var stream = Resource(index, ".ico");
            using var source = new Icon(stream, 32, 32);
            icons[index] = icon = (Icon)source.Clone();
        }
        return icon;
    }

    public static BitmapImage ImageFor(int index)
    {
        using var stream = Resource(index, ".png");
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }
}

internal static partial class Desktop
{
    static readonly Report report = new();
    static int previous = -1,
        candidate = -1,
        repeat;

    static void UpdateMood()
    {
        int level = Pressure.Level(data);
        if (level == candidate)
            repeat++;
        else
        {
            candidate = level;
            repeat = 1;
        }
        // Require two consecutive samples so the tray icon does not flicker.
        if (previous == level || previous >= 0 && repeat < 2)
            return;
        previous = level;
        tray.Icon = Mascot.IconFor(level);
        tray.Text = "KVO STAVA · " + Mascot.States[level];
        var picture = Mascot.ImageFor(level);
        Control<Image>("Mascot").Source =
            WidgetControl<Image>("TinyMascot").Source =
            dashboard.Icon =
                picture;
        Text("Mood", Mascot.States[level]);
        Fade(Control<Image>("Mascot"));
    }
}
