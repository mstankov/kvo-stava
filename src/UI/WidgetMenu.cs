using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace KvoStava;

internal static partial class Desktop
{
    static void BindWidgetMenu()
    {
        var anchor = WidgetButton("WidgetMenu");
        var menu = new ContextMenu
        {
            Style = (Style)widget.FindResource("WidgetMenuSurface"),
            Placement = PlacementMode.Bottom,
            PlacementTarget = anchor,
            HorizontalOffset = -178,
            VerticalOffset = 4,
        };
        anchor.ContextMenu = menu;
        MenuItem Add(string label, Action action, bool checkable = false)
        {
            var item = new MenuItem
            {
                Header = label,
                IsCheckable = checkable,
                Style = (Style)widget.FindResource("WidgetMenuItem"),
            };
            item.Click += (_, _) =>
            {
                menu.IsOpen = false;
                Safe(() =>
                {
                    action();
                    UpdateShell();
                    PaintWidget();
                });
            };
            menu.Items.Add(item);
            return item;
        }

        void Separator() =>
            menu.Items.Add(
                new Separator
                {
                    Margin = new Thickness(5, 3, 5, 3),
                    Background = new SolidColorBrush(Color.FromRgb(66, 84, 108)),
                }
            );
        void Click(string id) =>
            WidgetButton(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        var thin = Add(
            L("_Thin view", "_Тънък изглед"),
            () => SetWidgetView(WidgetPresentation.Thin),
            true
        );
        var compact = Add(
            L("_Compact view", "_Компактен изглед"),
            () => SetWidgetView(WidgetPresentation.Compact),
            true
        );
        var expanded = Add(
            L("_Expanded view", "_Разширен изглед"),
            () => SetWidgetView(WidgetPresentation.Expanded),
            true
        );
        Add(L("Customi_ze content…", "_Настройки на съдържанието…"), () =>
            EditWidgetModules(widget)
        ).Tag = "content";
        Separator();
        var launch = Add(L("_Smart Launch", "_Умно стартиране"), PrimaryAction);
        var profile = Add(L("Next launch pro_file…", "_Профил за стартиране…"), () =>
            EditWidgetLaunchProfile(widget)
        );
        Add(L("_Games", "_Игри"), () =>
        {
            Show();
            Tab(4);
        });
        Add(L("_Dashboard", "_Табло"), Show);
        var current = Add(L("Current _status", "_Текущо състояние"), OpenIssue);
        Add(L("Hea_lth", "_Състояние"), () =>
        {
            Show();
            Tab(6);
        });
        Add(L("_Review load", "П_реглед на товара"), () => Click("WidgetReview"));
        var light = Add(L("_Brightness", "_Яркост"), () => Click("Light"));
        Separator();
        var pin = Add(L("Stay on to_p", "Винаги _отгоре"), () => Click("Pin"), true);
        var alpha = Add(L("_Opacity", "Прозра_чност"), () => Click("Alpha"));
        var move = Add(L("_Move to next display", "Пре_мести на следващия екран"), () =>
            Click("Move")
        );
        Add(L("Click-throu_gh", "П_ропускай кликванията"), TogglePass).Tag = "click-through";
        Add(L("_Hide widget", "_Скрий уиджета"), () => Click("WX"));

        menu.Opened += (_, _) =>
        {
            thin.IsChecked = WidgetView == WidgetPresentation.Thin;
            compact.IsChecked = WidgetView == WidgetPresentation.Compact;
            expanded.IsChecked = WidgetView == WidgetPresentation.Expanded;
            pin.IsChecked = widget.Topmost;
            alpha.Header = L("_Opacity", "Прозра_чност") + $" · {opacity}%";
            move.IsEnabled = Forms.Screen.AllScreens.Length > 1;
            move.ToolTip =
                model.Length == 0
                    ? null
                    : L("Current display", "Текущ екран") + " · " + Friendly(model);
            launch.IsEnabled = CurrentState is PlayState.Ready or PlayState.Empty;
            launch.Header =
                CurrentState == PlayState.Empty ? L("_Add game", "_Добави игра")
                : LauncherOnly(selected) ? L("_Open launcher", "_Отвори стартера")
                : L("_Smart Launch", "_Умно стартиране");
            profile.IsEnabled = CurrentState == PlayState.Ready && !LauncherOnly(selected);
            var issue = ActiveIssue();
            current.Header =
                issue.Severity > 0
                    ? WidgetIssueLabel(issue).Replace("_", "__", StringComparison.Ordinal)
                    : L("Current _status", "_Текущо състояние");
            current.ToolTip = WidgetIssueDetail(issue);
            light.Header =
                !brightness.Profiles.Any(p => p.Enabled)
                    ? L("_Set up brightness", "_Настрой яркостта")
                : paused ? L("_Brightness · Paused", "_Яркост · Пауза")
                : manual.Length > 0 ? L("_Brightness · ", "_Яркост · ") + manual
                : L("_Brightness · Automatic", "_Яркост · Автоматично");
            var handle = new System.Windows.Interop.WindowInteropHelper(widget).Handle;
            var area = Forms.Screen.FromHandle(handle).WorkingArea;
            menu.MaxHeight = area.Height / VisualTreeHelper.GetDpi(widget).DpiScaleY - 12;
            menu.HorizontalOffset = anchor.ActualWidth - Math.Max(menu.MinWidth, menu.ActualWidth);
            menu.Dispatcher.BeginInvoke(
                DispatcherPriority.Input,
                new Action(() =>
                {
                    if (
                        menu.IsOpen
                        && !menu.IsKeyboardFocusWithin
                        && menu.Items.OfType<MenuItem>().FirstOrDefault(item => item.IsEnabled)
                            is { } first
                    )
                        Keyboard.Focus(first);
                })
            );
        };
        anchor.Click += (_, _) => menu.IsOpen = !menu.IsOpen;
    }
}
