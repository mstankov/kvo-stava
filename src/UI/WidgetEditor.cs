using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WpfPanel = System.Windows.Controls.Panel;

namespace KvoStava;

internal static partial class Desktop
{
    static void EditWidgetModules(Window parent)
    {
        var editor = CreateWidgetEditor(parent, L("Widget content", "Съдържание на уиджета"));
        AddWidgetEditorLabel(editor.Body, L("Context", "Съдържание"));
        var context = new ComboBox
        {
            ItemsSource = new[]
            {
                L("Adaptive", "Адаптивно"),
                L("Gaming", "Игри"),
                L("Work", "Работа"),
            },
            SelectedIndex = layout,
            Margin = new Thickness(0, 0, 0, 12),
        };
        AutomationProperties.SetName(context, L("Widget context", "Съдържание на уиджета"));
        editor.Body.Children.Add(context);

        var readings = AddModuleList(editor.Body, L("Readings", "Показатели"));
        var panels = AddModuleList(editor.Body, L("Panels", "Панели"));
        AddWidgetEditorDescription(
            editor.Body,
            L(
                "Warnings stay visible in every size. Thin shows readings only. The session panel appears in Expanded.",
                "Предупрежденията се виждат при всеки размер. Тънкият изглед показва показателите. Панелът за сесията е в разширения изглед."
            )
        );
        void Load(IEnumerable<WidgetModuleOption> options)
        {
            readings.Items.Clear();
            panels.Items.Clear();
            foreach (var option in options)
            {
                var check = new CheckBox
                {
                    Content = option.Label,
                    IsChecked = option.Visible,
                    Foreground = editor.Window.Foreground,
                    VerticalContentAlignment = VerticalAlignment.Center,
                };
                var row = new ListBoxItem
                {
                    Content = check,
                    Height = 31,
                    Tag = option.Id,
                    Style = SystemParameters.HighContrast
                        ? null
                        : (Style)widget.FindResource(typeof(ListBoxItem)),
                };
                check.GotKeyboardFocus += (_, _) => row.IsSelected = true;
                (option.Id < WidgetModule.Monitor ? readings : panels).Items.Add(row);
            }
        }

        var reset = WidgetEditorButton(L("Restore defaults", "Възстанови настройките"));
        reset.HorizontalAlignment = HorizontalAlignment.Left;
        reset.Margin = new Thickness(0, 4, 0, 0);
        reset.Click += (_, _) =>
        {
            Load(DefaultWidgetModules());
            context.SelectedIndex = 0;
        };
        editor.Body.Children.Add(reset);
        Load(widgetModules);

        static WidgetModuleOption Choice(ListBoxItem row) =>
            new((WidgetModule)row.Tag, ((CheckBox)row.Content).IsChecked == true);

        ShowWidgetEditor(editor.Window, editor.Save, () =>
        {
            SaveWidgetModules(
                readings
                    .Items.Cast<ListBoxItem>()
                    .Concat(panels.Items.Cast<ListBoxItem>())
                    .Select(Choice)
                    .ToArray()
            );
            layout = context.SelectedIndex;
            SaveUI();
            PaintWidget();
        });
    }

    static ListBox AddModuleList(WpfPanel body, string title)
    {
        AddWidgetEditorLabel(body, title);
        var list = new ListBox
        {
            Background = SystemParameters.HighContrast
                ? SystemColors.WindowBrush
                : Theme.Brush("Surface"),
            BorderThickness = new Thickness(0),
            Margin = new Thickness(0, 0, 0, 4),
            Padding = new Thickness(4),
        };
        AutomationProperties.SetName(list, title);
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        body.Children.Add(list);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 10),
        };
        var up = WidgetEditorButton(L("Move up", "Премести нагоре"));
        var down = WidgetEditorButton(L("Move down", "Премести надолу"));
        up.Margin = new Thickness(0, 0, 5, 0);
        up.ToolTip = L("Ctrl+Up", "Ctrl+Нагоре");
        down.ToolTip = L("Ctrl+Down", "Ctrl+Надолу");
        buttons.Children.Add(up);
        buttons.Children.Add(down);
        body.Children.Add(buttons);

        void RefreshActions()
        {
            up.IsEnabled = list.SelectedIndex > 0;
            down.IsEnabled = list.SelectedIndex >= 0 && list.SelectedIndex < list.Items.Count - 1;
        }

        void Move(int change)
        {
            int index = list.SelectedIndex;
            int target = index + change;
            if (index < 0 || target < 0 || target >= list.Items.Count)
                return;
            var item = list.Items[index];
            bool hadListFocus = list.IsKeyboardFocusWithin;
            bool hadButtonFocus = up.IsKeyboardFocused || down.IsKeyboardFocused;
            list.Items.RemoveAt(index);
            list.Items.Insert(target, item);
            list.SelectedItem = item;
            if (hadListFocus)
                ((ListBoxItem)item).Focus();
            else if (hadButtonFocus)
                (change < 0 && up.IsEnabled || !down.IsEnabled ? up : down).Focus();
        }

        up.Click += (_, _) => Move(-1);
        down.Click += (_, _) => Move(1);
        list.SelectionChanged += (_, _) => RefreshActions();
        list.PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key is Key.Up or Key.Down)
            {
                Move(e.Key == Key.Up ? -1 : 1);
                e.Handled = true;
            }
            else if (
                e.Key == Key.Space
                && e.OriginalSource is ListBoxItem { Content: CheckBox check }
            )
            {
                check.IsChecked = check.IsChecked != true;
                e.Handled = true;
            }
        };
        RefreshActions();
        return list;
    }

    static void EditWidgetSize(Window parent)
    {
        var editor = CreateWidgetEditor(parent, L("Widget size", "Размер на уиджета"));
        var values = Enum.GetValues<WidgetPresentation>();
        var choices = AddWidgetChoices(
            editor.Body,
            values.Select(WidgetSizeLabel),
            (int)WidgetView
        );
        AddWidgetEditorDescription(
            editor.Body,
            L(
                "Drag the bottom corner to fine-tune the size.",
                "Плъзнете долния ъгъл, за да настроите размера."
            )
        );
        ShowWidgetEditor(editor.Window, editor.Save, () =>
        {
            SetWidgetView(values[Array.FindIndex(choices, choice => choice.IsChecked == true)]);
            UpdateShell();
        });
    }

    static string WidgetSizeLabel(WidgetPresentation view) =>
        view switch
        {
            WidgetPresentation.Thin => L("Thin", "Тънък"),
            WidgetPresentation.Compact => L("Compact", "Компактен"),
            _ => L("Expanded", "Разширен"),
        };

    static void EditWidgetLaunchProfile(Window parent)
    {
        if (CurrentState != PlayState.Ready || LauncherOnly(selected))
            return;
        var editor = CreateWidgetEditor(
            parent,
            L("Next launch profile", "Профил за следващото стартиране")
        );
        var choices = AddWidgetChoices(
            editor.Body,
            [
                L("Auto", "Автоматично"),
                L("Maximum", "Максимум"),
                L("Shared", "Споделен"),
                L("Heavy load", "Висок товар"),
            ],
            overrideMode + 1
        );
        AddWidgetEditorDescription(
            editor.Body,
            L(
                "Choose a profile for the next Smart Launch.",
                "Изберете профил за следващото умно стартиране."
            )
        );
        ShowWidgetEditor(editor.Window, editor.Save, () =>
        {
            if (CurrentState == PlayState.Ready)
            {
                overrideMode = Array.FindIndex(choices, choice => choice.IsChecked == true) - 1;
                Refresh();
            }
        });
    }

    static RadioButton[] AddWidgetChoices(
        WpfPanel body,
        IEnumerable<string> labels,
        int selectedIndex
    )
    {
        return labels
            .Select(
                (label, index) =>
                {
                    var choice = new RadioButton
                    {
                        Content = label,
                        IsChecked = index == selectedIndex,
                        Padding = new Thickness(5, 0, 0, 0),
                        Margin = new Thickness(0, 0, 0, 9),
                        Foreground = SystemParameters.HighContrast
                            ? SystemColors.WindowTextBrush
                            : Brushes.White,
                    };
                    body.Children.Add(choice);
                    return choice;
                }
            )
            .ToArray();
    }

    static void AddWidgetEditorLabel(WpfPanel body, string label) =>
        body.Children.Add(
            new TextBlock
            {
                Text = label,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 4),
            }
        );

    static void AddWidgetEditorDescription(WpfPanel body, string text) =>
        body.Children.Add(
            new TextBlock
            {
                Text = text,
                TextWrapping = TextWrapping.Wrap,
                Foreground = SystemParameters.HighContrast
                    ? SystemColors.WindowTextBrush
                    : Brushes.LightSteelBlue,
                Margin = new Thickness(0, 0, 0, 8),
            }
        );

    static Button WidgetEditorButton(string label) =>
        new()
        {
            Content = label,
            Style = SystemParameters.HighContrast
                ? null
                : (Style)widget.FindResource(typeof(Button)),
            Padding = new Thickness(9, 0, 9, 0),
            MinWidth = 68,
        };

    static (Window Window, StackPanel Body, Button Save) CreateWidgetEditor(
        Window parent,
        string title
    )
    {
        var window = new Window
        {
            Title = title,
            Owner = parent?.IsVisible == true ? parent : null,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            Width = 410,
            MaxHeight = Math.Max(240, SystemParameters.WorkArea.Height - 30),
            SizeToContent = SizeToContent.Height,
            Background = SystemParameters.HighContrast
                ? SystemColors.WindowBrush
                : Theme.Brush("CanvasBrush"),
            Foreground = SystemParameters.HighContrast
                ? SystemColors.WindowTextBrush
                : Brushes.White,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 13,
        };
        var panel = new DockPanel { Margin = new Thickness(15) };
        window.Content = panel;
        var titleBlock = new TextBlock
        {
            Text = title,
            FontSize = 19,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 12),
        };
        DockPanel.SetDock(titleBlock, Dock.Top);
        panel.Children.Add(titleBlock);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 9, 0, 0),
        };
        var save = WidgetEditorButton(L("Apply", "Приложи"));
        save.IsDefault = true;
        save.TabIndex = 100;
        save.Background = SystemParameters.HighContrast
            ? SystemColors.HighlightBrush
            : Theme.Brush("Accent");
        save.Foreground = SystemParameters.HighContrast
            ? SystemColors.HighlightTextBrush
            : Brushes.Black;
        var cancel = WidgetEditorButton(L("Cancel", "Отказ"));
        cancel.IsCancel = true;
        cancel.TabIndex = 101;
        cancel.Margin = new Thickness(5, 0, 0, 0);
        actions.Children.Add(save);
        actions.Children.Add(cancel);
        DockPanel.SetDock(actions, Dock.Bottom);
        panel.Children.Add(actions);
        var body = new StackPanel();
        panel.Children.Add(
            new ScrollViewer
            {
                Content = body,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            }
        );
        KeyboardNavigation.SetTabNavigation(panel, KeyboardNavigationMode.Cycle);
        return (window, body, save);
    }

    static void ShowWidgetEditor(Window window, Button save, Action apply)
    {
        save.Click += (_, _) =>
            Safe(() =>
            {
                apply();
                window.DialogResult = true;
            });
        window.ShowDialog();
    }
}
