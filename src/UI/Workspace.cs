using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace KvoStava;

internal static partial class Desktop
{
    static readonly double[] pagePositions = new double[8];

    static void BindRail()
    {
        EventManager.RegisterClassHandler(
            typeof(Window),
            FrameworkElement.LoadedEvent,
            new RoutedEventHandler(
                (sender, _) =>
                {
                    if (sender is Window w && w != widget && w != dashboard && !testing)
                    {
                        var screen = Forms
                            .Screen.FromHandle(new WindowInteropHelper(w).Handle)
                            .WorkingArea;
                        var dpi = VisualTreeHelper.GetDpi(w);
                        w.MinWidth = Math.Min(w.MinWidth, screen.Width / dpi.DpiScaleX);
                        w.MinHeight = Math.Min(w.MinHeight, screen.Height / dpi.DpiScaleY);
                        w.MaxWidth = Math.Min(w.MaxWidth, screen.Width / dpi.DpiScaleX);
                        w.MaxHeight = Math.Min(w.MaxHeight, screen.Height / dpi.DpiScaleY);
                    }
                }
            )
        );
        Wire("ReviewTab", () => OpenReview(dashboard));
        Wire("WidgetTab", () => EditWidgetModules(dashboard));
        dashboard.SourceInitialized += (_, _) => FitDashboard();
        dashboard.SizeChanged += (_, _) => LayoutRail();
        dashboard.DpiChanged += (_, _) => dashboard.Dispatcher.InvokeAsync(FitDashboard);
        dashboard.LocationChanged += (_, _) => FitDashboard();
        LayoutRail();
    }

    static void FitDashboard()
    {
        if (testing)
            return;
        var handle = new WindowInteropHelper(dashboard).Handle;
        if (handle == IntPtr.Zero)
            return;
        var area = Forms.Screen.FromHandle(handle).WorkingArea;
        var scale = VisualTreeHelper.GetDpi(dashboard);
        var width = area.Width / scale.DpiScaleX;
        var height = area.Height / scale.DpiScaleY;
        dashboard.MinWidth = Math.Min(910, width);
        dashboard.MinHeight = Math.Min(620, height);
        if (dashboard.WindowState != WindowState.Normal)
            return;
        if (dashboard.Width > width)
            dashboard.Width = width;
        if (dashboard.Height > height)
            dashboard.Height = height;
    }

    static void LayoutRail()
    {
        var narrow = dashboard.ActualWidth is > 0 and < 1030;
        var brief = dashboard.ActualHeight is > 0 and < 700;
        var labels = narrow ? Visibility.Collapsed : Visibility.Visible;
        Control<Grid>("Workspace").ColumnDefinitions[0].Width = new GridLength(narrow ? 72 : 194);
        Control<Grid>("RailContent").Margin = narrow
            ? new Thickness(8, 10, 8, 8)
            : new Thickness(12, 18, 12, 14);
        Control<Grid>("PageFrame").Margin =
            brief || narrow ? new Thickness(16, 8, 8, 0) : new Thickness(26, 20, 18, 6);
        Control<TextBlock>("Wordmark").Visibility = labels;
        Control<StackPanel>("LoadSummary").Visibility = brief ? Visibility.Collapsed : labels;
        Control<StackPanel>("RailStatus").Visibility = brief ? Visibility.Collapsed : labels;
        foreach (var name in tabs.Append("ReviewTab").Append("WidgetTab"))
        {
            if (name == "Configure")
                continue;
            var button = ButtonNamed(name);
            var contents = (StackPanel)button.Content;
            var title = (TextBlock)contents.Children[1];
            title.Visibility = labels;
            var glyph = (TextBlock)contents.Children[0];
            glyph.Margin = narrow ? new Thickness(0) : new Thickness(5, 2, 12, 0);
            glyph.FontSize = 17;
            button.Height = brief ? 36 : 42;
            button.HorizontalContentAlignment = narrow
                ? HorizontalAlignment.Center
                : HorizontalAlignment.Left;
            AutomationProperties.SetName(button, title.Text);
            button.ToolTip =
                title.Text
                + (
                    name switch
                    {
                        "ReviewTab" => " (Ctrl+R)",
                        "HealthTab" => " (Ctrl+H)",
                        "LibraryTab" => " (Ctrl+F)",
                        _ => "",
                    }
                );
        }
    }

    static void CheckWorkspace(Action<bool, string> check)
    {
        var width = dashboard.Width;
        var height = dashboard.Height;
        try
        {
            dashboard.Width = 910;
            dashboard.Height = 620;
            dashboard.UpdateLayout();
            LayoutRail();
            check(
                Control<Grid>("Workspace").ColumnDefinitions[0].Width.Value == 72,
                "compact navigation rail"
            );
            check(
                !string.IsNullOrEmpty(AutomationProperties.GetName(ButtonNamed("ReviewTab"))),
                "compact review accessible"
            );
            check(
                Control<System.Windows.Controls.Primitives.UniformGrid>(
                    "HealthValues"
                ).Children.Count == 4,
                "health resource strip"
            );
            check(
                Theme.Brush("Vram").Color != Theme.Brush("Ram").Color
                    || SystemParameters.HighContrast,
                "independent memory series"
            );
        }
        finally
        {
            dashboard.Width = width;
            dashboard.Height = height;
        }
    }
}
