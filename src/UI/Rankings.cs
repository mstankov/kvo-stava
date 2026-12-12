using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace KvoStava;

internal sealed class Rankings
{
    readonly UniformGrid tabs;
    readonly Image[] icons = new Image[3];
    readonly TextBlock[] initials = new TextBlock[3];
    readonly TextBlock[] counts = new TextBlock[3];
    readonly StackPanel rows = new();
    readonly TextBlock[] labels = new TextBlock[3],
        values = new TextBlock[3];
    readonly Border[] bars = new Border[3];
    readonly Brush[] colors =
    [
        Theme.Brush("Accent"),
        Theme.Brush("Secondary"),
        Brushes.Wheat,
        Brushes.LightSteelBlue,
    ];
    readonly Action changed;
    public int Index { get; private set; }

    public Rankings(
        ContentControl host,
        Action<int> open,
        UniformGrid widgetTabs = null,
        Action onChange = null
    )
    {
        changed = onChange;
        tabs = widgetTabs ?? new UniformGrid { Rows = 1 };
        var panel = new DockPanel();
        if (widgetTabs == null)
        {
            DockPanel.SetDock(tabs, Dock.Top);
            panel.Children.Add(tabs);
        }

        panel.Children.Add(rows);
        host.Content = panel;
        string[] titles = ["GPU", "CPU", "VRAM", "Trend"];
        string[] hints =
        [
            "Busiest GPU engine across each app’s workers",
            "Share of total CPU capacity",
            "Dedicated memory across adapters",
            "Last 90 seconds",
        ];
        for (int i = 0; i < (widgetTabs == null ? 3 : 4); i++)
        {
            int index = i;
            var tab = new Button
            {
                Content = titles[i],
                ToolTip = hints[i],
                FontSize = 12,
                Height = 23,
                Margin = new Thickness(1, 0, 1, 2),
            };
            tab.Click += (_, _) =>
            {
                Index = index;
                changed?.Invoke();
            };
            tabs.Children.Add(tab);
        }
        var all = new Button
        {
            Content = "View all",
            FontSize = 11,
            Height = 23,
            Margin = new Thickness(0, 0, 0, 2),
            Background = Theme.Brush("ControlFill"),
            ToolTip = "Search and sort all processes",
        };
        all.Click += (_, _) => open(Index);
        tabs.Children.Add(all);
        for (int i = 0; i < 3; i++)
        {
            var row = new Grid { Height = 21, Background = Brushes.Transparent };
            bars[i] = new Border
            {
                Opacity = .13,
                CornerRadius = new CornerRadius(3),
                RenderTransformOrigin = new Point(0, .5),
                Margin = new Thickness(0, 1, 0, 1),
            };
            row.Children.Add(bars[i]);
            var line = new DockPanel
            {
                Margin = new Thickness(5, 0, 5, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            values[i] = new TextBlock
            {
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(5, 0, 0, 0),
            };
            DockPanel.SetDock(values[i], Dock.Right);
            line.Children.Add(values[i]);
            var badge = new Grid
            {
                Width = 16,
                Height = 16,
                Margin = new Thickness(0, 0, 6, 0),
            };
            initials[i] = new TextBlock
            {
                FontSize = 10,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                FontWeight = FontWeights.SemiBold,
            };
            badge.Children.Add(
                new Border
                {
                    CornerRadius = new CornerRadius(4),
                    Background = Theme.Brush("SelectedFill"),
                    Child = initials[i],
                }
            );
            icons[i] = new Image();
            badge.Children.Add(icons[i]);
            line.Children.Add(badge);
            counts[i] = new TextBlock
            {
                FontSize = 11,
                Foreground = Brushes.LightSteelBlue,
                Margin = new Thickness(4, 0, 4, 0),
            };
            DockPanel.SetDock(counts[i], Dock.Right);
            line.Children.Add(counts[i]);
            labels[i] = new TextBlock
            {
                FontSize = 12,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            line.Children.Add(labels[i]);
            row.Children.Add(line);
            rows.Children.Add(row);
        }
        host.SizeChanged += (_, _) =>
        {
            if (widgetTabs != null)
                Fit(host.ActualHeight);
        };
    }

    void Fit(double height)
    {
        for (int i = 0; i < 3; i++)
            rows.Children[i].Visibility =
                i == 0 || height >= 21 * (i + 1) - 1 ? Visibility.Visible : Visibility.Collapsed;
    }

    public void Paint(Workload detail)
    {
        for (int i = 0; i < tabs.Children.Count - 1; i++)
        {
            var b = (Button)tabs.Children[i];
            b.Background = i == Index ? colors[i] : Brushes.Transparent;
            b.Foreground = i == Index ? Brushes.MidnightBlue : Brushes.LightSteelBlue;
        }
        if (Index == 3)
            return;
        var list = detail.Top[Index];
        double scale = Index == 2 && list.Rows.Length > 0 ? list.Rows[0].Usage : 100;
        for (int i = 0; i < 3; i++)
        {
            Consumer item = i < list.Rows.Length ? list.Rows[i] : null;
            var app = item?.App;
            ProcessIcons.Update(icons[i], app?.Members[0]);
            ((Grid)icons[i].Parent).Visibility =
                app == null ? Visibility.Collapsed : Visibility.Visible;
            initials[i].Text = app?.Members[0].Initial;
            counts[i].Text = app?.Members.Length > 1 ? "×" + app.Members.Length : "";
            labels[i].Text = app?.Label ?? (i == 0 ? list.Status : "");
            values[i].Text =
                item == null ? ""
                : Index == 2 ? $"{item.Usage:N0} MiB"
                : $"{item.Usage:0.0}%";
            rows.Children[i].SetValue(FrameworkElement.ToolTipProperty, app?.Details);
            values[i].Foreground = bars[i].Background = colors[Index];
            bars[i].RenderTransform = new ScaleTransform((item?.Usage ?? 0) / scale, 1);
        }
    }
}

internal static partial class Desktop
{
    static Rankings mainRanks,
        performanceRanks,
        widgetRanks;

    static void BindRanks()
    {
        performanceRanks = new Rankings(
            Control<ContentControl>("PerformanceRanks"),
            i => OpenProcesses(dashboard, i),
            onChange: () => performanceRanks.Paint(data.Detail)
        );
        mainRanks = new Rankings(
            Control<ContentControl>("MainRanks"),
            i => OpenProcesses(dashboard, i),
            onChange: () => mainRanks.Paint(data.Detail)
        );
        widgetRanks = new Rankings(
            WidgetControl<ContentControl>("WidgetRanks"),
            i => OpenProcesses(widget, i),
            WidgetControl<UniformGrid>("RankTabs"),
            () => Safe(PaintWidget)
        );
    }

    static void LayoutRanks(PlayState state, string title)
    {
        bool trend = widgetRanks.Index == 3;
        bool playing = state is PlayState.Playing or PlayState.External;
        void Visible(string id, bool show) =>
            WidgetControl<FrameworkElement>(id).Visibility = show
                ? Visibility.Visible
                : Visibility.Collapsed;
        bool both = playing && !Compact && !trend;
        Visible("Chart", trend || both);
        WidgetControl<Border>("Chart").Margin = new Thickness(0, both ? 69 : 3, 0, 3);
        Visible("WidgetRanks", !trend);
        Visible("ModeBand", state == PlayState.Ready);
        Visible("Predict", !(state == PlayState.Ready && DateTime.UtcNow < noticeTill && !Compact));
        Visible("Choose", !playing);
        Visible("PlayingHeader", playing);
        Visible("PlayActions", !playing);
        Write("PlayingTitle", title);
        Visible("Go", !playing);
        WidgetControl<TextBlock>("PlayingTitle").ToolTip = title;
        Visible(
            "WNote",
            DateTime.UtcNow < noticeTill
                || (state == PlayState.Playing && advice != "")
                || (!playing && (trend || state != PlayState.Ready))
        );
        widgetRanks.Paint(data.Detail);
    }
}
