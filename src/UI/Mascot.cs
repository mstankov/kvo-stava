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
    static readonly Dictionary<int, BitmapImage> pictures = new();

    public static readonly string[] Names =
    [
        "Gamer",
        "Sweaty gamer",
        "Violet",
        "Silver fox",
        "Goth gamer",
    ];
    static readonly string[] prefixes = ["", "sweaty-", "violet-", "fox-", "goth-"];
    public static int Selected { get; set; }

    static Stream Resource(int index, string extension) =>
        typeof(Mascot).Assembly.GetManifestResourceStream(
            prefixes[index / 4] + files[index % 4] + extension
        );

    public static Icon IconFor(int index)
    {
        index += 4 * Selected;
        if (!icons.TryGetValue(index, out var icon))
        {
            using var stream = Resource(index, ".ico");
            using var source = new Icon(stream, 32, 32);
            icons[index] = icon = (Icon)source.Clone();
        }
        return icon;
    }

    public static BitmapImage ImageFor(int index, int? set = null)
    {
        index += 4 * (set ?? Selected);
        if (pictures.TryGetValue(index, out var cached))
            return cached;
        using var stream = Resource(index, ".png");
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return pictures[index] = image;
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
        var (level, reason) = Pressure.Describe(data);
        if (level == candidate)
            repeat++;
        else
        {
            candidate = level;
            repeat = 1;
        }
        // Require two consecutive samples so the tray icon does not flicker.
        if (previous >= 0 && previous != level && repeat < 2)
            return;
        Text("LoadReason", reason);
        tray.Text = "KVO STAVA · " + Mascot.States[level] + " · " + reason;
        if (previous == level)
            return;
        previous = level;
        ApplyMood(level);
    }

    static void ApplyMood(int level)
    {
        Tint(level);
        tray.Icon = Mascot.IconFor(level);

        var picture = Mascot.ImageFor(level);
        Control<Image>("Mascot").Source = WidgetControl<Image>("TinyMascot").Source = picture;
        Text("Mood", Mascot.States[level]);
        Fade(Control<Image>("Mascot"));
    }
}
