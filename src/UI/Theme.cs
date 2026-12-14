using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace KvoStava;

// Shared brushes keep both windows and dynamically created controls in sync.
internal static class Theme
{
    static readonly string[] keys =
    [
        "CanvasBrush",
        "Rail",
        "Surface",
        "ControlFill",
        "SelectedFill",
        "Accent",
        "Secondary",
    ];
    static readonly string[][] palettes =
    [
        ["111419", "16191F", "1A1E25", "22272F", "213932", "63EFCB", "B2A1FF"],
        ["10151B", "161E26", "1C2631", "283542", "213E49", "7DE7CF", "ACC5FF"],
        ["161020", "201831", "281F3B", "392C50", "422E60", "D3AEFF", "FFAFCF"],
        ["1A1518", "241D22", "30252A", "403039", "523131", "FFCF94", "FFACB4"],
        ["100F19", "1B1728", "241C31", "332640", "512343", "FF98D7", "8EDCFF"],
    ];

    static readonly System.Collections.Generic.Dictionary<string, SolidColorBrush> sources = new();

    public static SolidColorBrush Brush(string key) =>
        (SolidColorBrush)Application.Current.Resources[key];

    static readonly (string Key, string Hex)[] semantic =
    [
        ("Gpu", "60E7C7"),
        ("Cpu", "B2A1FF"),
        ("Vram", "FFBF69"),
        ("Ram", "82BFFC"),
        ("TrackBrush", "373D47"),
        ("Rule", "30353D"),
        ("Ink", "08241C"),
        ("Advisory", "FFBF69"),
        ("Critical", "FF858B"),
        ("TextBrush", "F5F7FB"),
        ("Muted", "A8B2C0"),
    ];

    public static void Apply(int set, bool animate)
    {
        var hc = SystemParameters.HighContrast;
        foreach (var (name, hex) in semantic)
        {
            var color = hc
                ? (
                    name switch
                    {
                        "Ink" => SystemColors.WindowColor,
                        "TrackBrush" => SystemColors.ControlDarkColor,
                        _ => SystemColors.WindowTextColor,
                    }
                )
                : (Color)ColorConverter.ConvertFromString("#" + hex);
            ApplyBrush(name, color, false);
        }
        for (int i = 0; i < keys.Length; i++)
        {
            string key = keys[i];
            var target = hc
                ? (
                    key switch
                    {
                        "Accent" or "Secondary" => SystemColors.WindowTextColor,
                        "SelectedFill" => SystemColors.ControlColor,
                        _ => SystemColors.WindowColor,
                    }
                )
                : (Color)ColorConverter.ConvertFromString("#" + palettes[set][i]);
            ApplyBrush(key, target, animate);
        }
    }

    static void ApplyBrush(string key, Color target, bool animate)
    {
        if (!sources.TryGetValue(key, out var brush))
        {
            // WPF freezes plain brushes stored in application resources. Bind to a separate animation source.
            sources[key] = new SolidColorBrush(target);
            var surface = new SolidColorBrush();
            System.Windows.Data.BindingOperations.SetBinding(
                surface,
                SolidColorBrush.ColorProperty,
                new System.Windows.Data.Binding("Color")
                {
                    Source = sources[key],
                    Mode = System.Windows.Data.BindingMode.OneWay,
                }
            );
            Application.Current.Resources[key] = surface;
            return;
        }
        if (brush.Color == target && !brush.HasAnimatedProperties)
            return;
        var from = brush.Color;
        brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
        brush.Color = target;
        if (
            animate
            && !SystemParameters.HighContrast
            && SystemParameters.ClientAreaAnimation
            && from != target
        )
            brush.BeginAnimation(
                SolidColorBrush.ColorProperty,
                new ColorAnimation(from, target, TimeSpan.FromMilliseconds(160))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut },
                    FillBehavior = FillBehavior.Stop,
                }
            );
    }
}
