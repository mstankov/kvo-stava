using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace KvoStava;

internal static partial class Desktop
{
    static bool measureMotion;
    static bool CanAnimate =>
        motion
        && (!testing || measureMotion)
        && SystemParameters.ClientAreaAnimation
        && !SystemParameters.HighContrast;

    static DoubleAnimation Ease(double from, double to, int ms) =>
        new(from, to, TimeSpan.FromMilliseconds(ms))
        {
            FillBehavior = FillBehavior.Stop,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };

    static void EnterPage(FrameworkElement element)
    {
        if (!CanAnimate || !element.IsVisible)
            return;
        var shift = new TranslateTransform();
        element.RenderTransform = shift;
        shift.BeginAnimation(TranslateTransform.YProperty, Ease(5, 0, 160));
        Fade(element);
    }

    static void BindMotion()
    {
        // Routed events cover controls created later by the process list and diagnostic dialogs.
        EventManager.RegisterClassHandler(
            typeof(Button),
            UIElement.PreviewMouseLeftButtonDownEvent,
            new MouseButtonEventHandler(
                (sender, _) =>
                {
                    var button = (Button)sender;
                    if (
                        !CanAnimate
                        || !button.IsEnabled
                        || button.RenderTransform != Transform.Identity
                    )
                        return;
                    var shift = new TranslateTransform();
                    button.RenderTransform = shift;
                    var press = Ease(1.6, 0, 145);
                    press.Completed += (_, _) =>
                    {
                        if (button.RenderTransform == shift)
                            button.ClearValue(UIElement.RenderTransformProperty);
                    };
                    shift.BeginAnimation(TranslateTransform.YProperty, press);
                }
            ),
            true
        );
        EventManager.RegisterClassHandler(
            typeof(Window),
            FrameworkElement.LoadedEvent,
            new RoutedEventHandler(
                (sender, _) =>
                {
                    if (
                        sender is Window window
                        && window != dashboard
                        && window != widget
                        && window.Content is FrameworkElement body
                    )
                        EnterPage(body);
                }
            )
        );
    }

    static void SetPageContext(int destination)
    {
        string subtitle = destination switch
        {
            0 => L("Check headroom before you play", "Проверка на ресурсите преди игра"),
            1 => L(
                "Live readings above · Edit your schedule below",
                "Текущи показания и график на яркостта"
            ),
            2 => L(
                "Compare sessions and investigate recent changes",
                "Сравнение на сесии и последни промени"
            ),
            3 => L("Changes apply on the next launch", "Промените важат от следващото стартиране"),
            4 => L(
                "Choose a game to review its launch options",
                "Изберете игра за настройки при стартиране"
            ),
            5 => L(
                "Personalize the dashboard and desktop widget",
                "Персонализирайте таблото и джаджата"
            ),
            6 => L("Alerts, cooling and Windows events", "Сигнали, охлаждане и събития в Windows"),
            7 => L(
                "See which apps are competing for resources",
                "Кои приложения натоварват системата"
            ),
            _ => L("Choose what to enable on this PC", "Изберете функции за този компютър"),
        };
        var description = Control<TextBlock>("PageContext");
        description.Text = subtitle;
        description.ToolTip = subtitle;
        Text(
            "Shortcut",
            destination switch
            {
                1 or 3 => L("Save   Ctrl+S", "Запис   Ctrl+S"),
                2 or 6 => L("Export   Ctrl+E", "Експорт   Ctrl+E"),
                4 => L("Search   Ctrl+F", "Търсене   Ctrl+F"),
                0 or 7 => L("Review load   Ctrl+R", "Натоварване   Ctrl+R"),
                _ => "",
            }
        );
    }
}
