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
        if (anchor.ContextMenu != null)
            anchor.ContextMenu.IsOpen = false;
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

        void Heading(string label) =>
            menu.Items.Add(
                new TextBlock
                {
                    Text = label,
                    FontWeight = FontWeights.SemiBold,
                    FontSize = 12,
                    Margin = new Thickness(10, 6, 6, 4),
                    Foreground = Theme.Brush("Accent"),
                    IsHitTestVisible = false,
                }
            );
        void Click(string id) =>
            WidgetButton(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Heading(L("View", "Изглед"));
        var thin = Add(L("_Glance", "_Кратък"), () => SetWidgetView(WidgetPresentation.Thin), true);
        var compact = Add(
            L("_Compact", "К_омпактен"),
            () => SetWidgetView(WidgetPresentation.Compact),
            true
        );
        var expanded = Add(
            L("_Expanded", "_Разширен"),
            () => SetWidgetView(WidgetPresentation.Expanded),
            true
        );
        Add(L("Customi_ze content…", "_Настройки на съдържанието…"), () =>
            EditWidgetModules(widget)
        ).Tag = "content";
        var large = Add(
            L("Larger readi_ngs", "_Едри показания"),
            () => SetLargeWidgetText(!largeWidgetText),
            true
        );
        Heading(L("Actions", "Действия"));
        var launch = Add(L("_Smart Launch", "_Умно стартиране"), PrimaryAction);
        var profile = Add(L("Next launch pro_file…", "_Профил за стартиране…"), () =>
            EditWidgetLaunchProfile(widget)
        );
        Add(L("Ga_mes", "_Игри"), () =>
        {
            Show();
            Tab(4);
        });
        Add(L("_Dashboard", "_Табло"), Show);
        var current = Add(L("Current status", "Текущо състояние"), OpenIssue);
        Add(L("Hea_lth", "_Състояние"), () =>
        {
            Show();
            Tab(6);
        });
        Add(L("_Review load", "Преглед на товара"), () => Click("WidgetReview"));
        var light = Add(L("_Brightness", "_Яркост"), () => Click("Light"));
        Heading(L("Window", "Прозорец"));
        var pin = Add(L("Stay on to_p", "_Винаги отгоре"), () => Click("Pin"), true);
        var alpha = Add(L("_Opacity", "Прозра_чност"), () => Click("Alpha"));
        var move = Add(L("Move to ne_xt display", "Пре_мести на следващия екран"), () =>
            Click("Move")
        );
        Add(L("Click-thro_ugh…", "Пропускай кликванията…"), TogglePass).Tag = "click-through";
        Add(L("_Hide widget", "Скри_й уиджета"), () => Click("WX"));

        menu.Opened += (_, _) =>
        {
            large.IsChecked = largeWidgetText;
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
                : LauncherOnly(selected) ? L("Open launcher", "Отвори стартера")
                : L("_Smart Launch", "_Умно стартиране");
            profile.IsEnabled = CurrentState == PlayState.Ready && !LauncherOnly(selected);
            var issue = ActiveIssue();
            current.Header =
                issue.Severity > 0
                    ? WidgetIssueLabel(issue).Replace("_", "__", StringComparison.Ordinal)
                    : L("Current status", "Текущо състояние");
            current.ToolTip = WidgetIssueDetail(issue);
            light.Header =
                !brightness.Profiles.Any(p => p.Enabled)
                    ? L("Set up _brightness", "Настрой _яркостта")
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
        menu.Closed += (_, _) =>
        {
            if (widget.IsActive && !pass)
                anchor.Focus();
        };
    }
}
