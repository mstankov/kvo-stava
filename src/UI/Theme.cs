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
        ["0A101C", "101A2B", "162338", "233650", "234D63", "59E7D1", "B6ACFF"],
        ["10151B", "161E26", "1C2631", "283542", "305664", "7DE7CF", "ACC5FF"],
        ["161020", "201831", "281F3B", "392C50", "60438C", "D3AEFF", "FFAFCF"],
        ["1A1518", "241D22", "30252A", "403039", "78484A", "FFCF94", "FFACB4"],
        ["100F19", "1B1728", "241C31", "332640", "783568", "FF98D7", "8EDCFF"],
    ];

    static readonly SolidColorBrush[] sources = new SolidColorBrush[keys.Length];

    public static SolidColorBrush Brush(string key) =>
        (SolidColorBrush)Application.Current.Resources[key];

    static readonly string[] contrast =
    [
        "000000",
        "050505",
        "101010",
        "242424",
        "244F70",
        "74FFFF",
        "FFFF95",
    ];

    public static void Apply(int set, bool animate)
    {
        Application.Current.Resources["Muted"] = SystemParameters.HighContrast
            ? Brushes.White
            : Brushes.LightSteelBlue;
        for (int i = 0; i < keys.Length; i++)
        {
            string key = keys[i];
            var target = (Color)
                ColorConverter.ConvertFromString(
                    "#" + (SystemParameters.HighContrast ? contrast : palettes[set])[i]
                );
            var brush = sources[i];
            if (brush == null)
            {
                // WPF freezes plain brushes stored in application resources. Bind to a separate animation source.
                sources[i] = new SolidColorBrush(target);
                var surface = new SolidColorBrush();
                System.Windows.Data.BindingOperations.SetBinding(
                    surface,
                    SolidColorBrush.ColorProperty,
                    new System.Windows.Data.Binding("Color")
                    {
                        Source = sources[i],
                        Mode = System.Windows.Data.BindingMode.OneWay,
                    }
                );
                Application.Current.Resources[key] = surface;
                continue;
            }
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
                    new ColorAnimation(from, target, TimeSpan.FromMilliseconds(440))
                    {
                        EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut },
                        FillBehavior = FillBehavior.Stop,
                    }
                );
        }
    }
}
