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
    static readonly string[] files = ["light", "moderate", "high", "heavy"];
    public static readonly string[] States =
    [
        "Light load",
        "Moderate load",
        "High load",
        "Heavy load",
    ];
    static readonly Dictionary<int, Icon> icons = new();
    static readonly Dictionary<int, BitmapImage> pictures = new();

    public static readonly string[] Names = ["Mint", "Ocean", "Violet", "Amber", "Rose"];

    // Preserve previous theme selections without rewriting the profile at startup.
    static readonly string[] legacyNames =
    [
        "Gamer",
        "Sweaty gamer",
        "Violet",
        "Silver fox",
        "Goth gamer",
    ];

    internal static int ThemeIndex(string name)
    {
        int index = Array.IndexOf(Names, name);
        return index >= 0 ? index : Math.Max(0, Array.IndexOf(legacyNames, name));
    }

    static readonly string[] prefixes = ["mint-", "ocean-", "violet-", "amber-", "rose-"];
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
        return pictures[index] = Decode(index, 256);
    }

    // The Settings grid displays 45 DIP thumbnails. Keep it separate from full-size avatars.
    internal static BitmapImage Preview(int mood, int set) => Decode(set * 4 + mood, 144);

    static BitmapImage Decode(int index, int width)
    {
        using var stream = Resource(index, ".png");
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.DecodePixelWidth = width;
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
        var (level, reason) = Pressure.Describe(data);
        var issue = ActiveIssue();
        if (issue.Count > 0)
        {
            level = Math.Min(3, issue.Severity);
            reason = WidgetIssueLabel(issue);
        }
        else if (
            CurrentState is PlayState.Playing or PlayState.External
            && reason.StartsWith("GPU ")
            && reason.EndsWith("%")
        )
        {
            level = 1;
            reason = "Playing";
        }
        if (level == candidate)
            repeat++;
        else
        {
            candidate = level;
            repeat = 1;
        }
        // Require two consecutive samples so the tray icon does not flicker.
        if (previous >= 0 && previous != level && repeat < 2 && issue.Severity < 3)
            return;
        Text("LoadReason", reason);
        tray.Text = "WHAT NOW · " + Translate(Mascot.States[level]) + " · " + reason;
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
