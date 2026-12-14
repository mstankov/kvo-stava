using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace KvoStava;

// Widget tab 3 is the chart, 4 is RAM. All other indexes are display metric IDs.
internal sealed class Rankings
{
    static readonly FontFamily shield = new("Segoe MDL2 Assets");
    readonly UniformGrid tabs;
    readonly Action changed;
    readonly Button all;
    readonly Image[] icons = new Image[3];
    readonly TextBlock[] initials = new TextBlock[3],
        names = new TextBlock[3],
        badges = new TextBlock[3];
    readonly TextBlock[,] cells = new TextBlock[3, 4];
    readonly Grid[] rows = new Grid[3];
    readonly Button[] headers = new Button[4];
    readonly TextBlock heading;
    bool ascending,
        userSorted;
    readonly TextBlock scope;
    bool Widget => tabs != null;
    public int Index { get; private set; }
    int Metric =>
        Widget
            ? Index switch
            {
                3 => 0,
                4 => 3,
                _ => Index,
            }
            : Index;
    static readonly string[] labels = ["GPU", "CPU", "VRAM", "RAM"];

    public void Select(int index)
    {
        Index = index;
        ascending = false;
        changed?.Invoke();
    }

    static Grid Row(bool mini)
    {
        var result = new Grid { Height = mini ? 21 : 40 };
        result.ColumnDefinitions.Add(
            new ColumnDefinition { Width = new GridLength(2.2, GridUnitType.Star) }
        );
        for (int i = 0; i < (mini ? 1 : 4); i++)
            result.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width = mini
                        ? GridLength.Auto
                        : new GridLength(i < 2 ? 1 : 1.2, GridUnitType.Star),
                }
            );
        return result;
    }

    public Rankings(
        ContentControl host,
        Action<int> open,
        UniformGrid widgetTabs = null,
        Action onChange = null
    )
    {
        tabs = widgetTabs;
        changed = onChange;
        var panel = new StackPanel();
        host.Content = panel;
        var header = Row(false);
        heading = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
        };
        header.Children.Add(heading);
        if (!Widget)
            panel.Children.Add(header);
        for (int i = 0; i < (Widget ? 5 : 4); i++)
        {
            int id = i;
            var tab = new Button
            {
                Content = Widget && id == 3 ? "Trend" : labels[id == 4 ? 3 : id],
                FontSize = Widget ? 12 : 14,
                Height = Widget ? 30 : 36,
                Margin = new Thickness(1, 0, 1, 1),
                Background = Brushes.Transparent,
            };
            tab.Click += (_, _) =>
            {
                userSorted = true;
                if (!Widget && Index == id)
                {
                    ascending = !ascending;
                    changed?.Invoke();
                }
                else
                    Select(id);
            };
            if (Widget)
                tabs.Children.Add(tab);
            else
            {
                headers[i] = tab;
                Grid.SetColumn(tab, i + 1);
                header.Children.Add(tab);
            }
        }
        all = new Button
        {
            Content = Widget ? "All" : Desktop.L("All processes", "Всички процеси"),
            FontSize = Widget ? 12 : 14,
            Height = Widget ? 30 : 34,
            HorizontalAlignment = Widget ? HorizontalAlignment.Stretch : HorizontalAlignment.Right,
        };
        all.Click += (_, _) => open(Metric);
        if (Widget)
            tabs.Children.Add(all);
        for (int i = 0; i < 3; i++)
        {
            var row = rows[i] = Row(Widget);
            var app = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
            var icon = new Grid
            {
                Height = Widget ? 16 : 22,
                Width = Widget ? 16 : 22,
                Margin = new Thickness(0, 0, 7, 0),
            };
            initials[i] = new TextBlock
            {
                FontSize = Widget ? 11 : 13,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            icon.Children.Add(
                new Border
                {
                    Background = Theme.Brush("SelectedFill"),
                    CornerRadius = new CornerRadius(4),
                    Child = initials[i],
                }
            );
            icons[i] = new Image();
            icon.Children.Add(icons[i]);
            app.Children.Add(icon);
            badges[i] = new TextBlock
            {
                FontFamily = new FontFamily(Widget ? "Segoe MDL2 Assets" : "Segoe UI"),
                FontSize = Widget ? 13 : 12,
                Foreground = Theme.Brush("Accent"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 4, 0),
            };
            DockPanel.SetDock(badges[i], Dock.Right);
            app.Children.Add(badges[i]);
            names[i] = new TextBlock
            {
                FontSize = Widget ? 13 : 15,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
            };
            app.Children.Add(names[i]);
            row.Children.Add(app);
            for (int j = 0; j < (Widget ? 1 : 4); j++)
            {
                var cell = cells[i, j] = new TextBlock
                {
                    FontSize = Widget ? 13 : 15,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = Widget
                        ? HorizontalAlignment.Right
                        : HorizontalAlignment.Center,
                    Margin = new Thickness(3, 0, 0, 0),
                };
                Grid.SetColumn(cell, j + 1);
                row.Children.Add(cell);
            }
            panel.Children.Add(row);
        }
        if (!Widget)
        {
            var footer = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
            DockPanel.SetDock(all, Dock.Right);
            footer.Children.Add(all);
            footer.Children.Add(
                scope = new TextBlock
                {
                    Foreground = Theme.Brush("Muted"),
                    FontSize = 13,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center,
                }
            );
            panel.Children.Add(footer);
        }
        else
            host.SizeChanged += (_, _) =>
            {
                for (int i = 0; i < 3; i++)
                    rows[i].Visibility =
                        i == 0 || host.ActualHeight >= 21 * (i + 1) - 1
                            ? Visibility.Visible
                            : Visibility.Collapsed;
            };
    }

    static double? Value(AppGroup app, int metric) =>
        metric switch
        {
            0 => app.Gpu,
            1 => app.Cpu,
            2 => app.Vram,
            _ => app.Ram,
        };

    internal static string Format(double? value, int metric) =>
        value switch
        {
            null => "—",
            _ when metric < 2 => $"{value:0.0}%",
            _ when value >= 1024 => $"{value / 1024:0.0} GiB",
            _ => $"{value:N0} MiB",
        };

    public void Paint(Workload detail)
    {
        if (!userSorted && Desktop.IsHomeRanking(this))
            Index = Desktop.AdvisedMetric();
        if (scope != null)
            scope.Text = Desktop.L(
                "Grouped by name · Excludes known games, system and low-use processes",
                "Групи по име · Без познати игри, системни и слабо активни процеси"
            );
        for (int i = 0; i < (Widget ? 5 : 4); i++)
        {
            var tab = Widget ? (Button)tabs.Children[i] : headers[i];
            var color =
                i == 3 && Widget ? Theme.Brush("Accent") : Desktop.ResourceBrush(i == 4 ? 3 : i);
            tab.Background = i == Index ? Theme.Brush("SelectedFill") : Brushes.Transparent;
            tab.Foreground = i == Index ? color : Theme.Brush("Muted");
            if (!Widget)
                tab.Content = labels[i] + (i == Index ? (ascending ? " ↑" : " ↓") : "");
            AutomationProperties.SetItemStatus(
                tab,
                i == Index ? Desktop.L("Selected", "Избрано") : ""
            );
        }
        if (Widget && Index == 3)
            return;
        if (!Widget)
        {
            heading.Text = Desktop.L("Application", "Приложение");
            all.Content = Desktop.L("All processes", "Всички процеси");
        }
        var snapshot = detail.Processes;
        int metric = Metric;
        var groups = Widget
            ? (metric == 3 ? Ranking.Build(snapshot.Groups, g => g.Ram, "") : detail.Top[metric])
                .Rows.Select(c => c.App)
                .ToArray()
            : snapshot
                .Background.OrderBy(g => Value(g, metric) == null)
                .ThenBy(g => (ascending ? 1 : -1) * Value(g, metric))
                .ThenBy(g => g.Pid)
                .Take(3)
                .ToArray();
        for (int i = 0; i < 3; i++)
        {
            AppGroup app = groups.ElementAtOrDefault(i);
            ProcessIcons.Update(icons[i], app?.Members[0]);
            ((Grid)icons[i].Parent).Visibility =
                app == null ? Visibility.Collapsed : Visibility.Visible;
            initials[i].Text = app?.Members[0].Initial;
            bool protect = app != null && Desktop.IsProtected(app.Name);
            badges[i].Text = protect
                ? (
                    Widget || rows[i].ActualWidth < 640
                        ? "\uEA18"
                        : Desktop.L("Protected", "Защитено")
                )
                : "";
            badges[i].FontFamily =
                Widget || rows[i].ActualWidth < 640 ? shield : SystemFonts.MessageFontFamily;
            badges[i].ToolTip = protect ? Desktop.L("Protected", "Защитено") : null;
            names[i].Text = app?.Summary
                ?? (
                    i > 0 ? ""
                    : snapshot.Rows.Length == 0 ? Desktop.L("Sampling…", "Измерване…")
                    : Desktop.L("No active apps", "Няма активни приложения")
                );
            rows[i].ToolTip = app?.Details;
            AutomationProperties.SetName(
                rows[i],
                (app?.Details ?? names[i].Text)
                    + (protect ? Desktop.L(" · Protected", " · Защитено") : "")
            );
            if (!Widget)
                rows[i].Visibility =
                    i == 0 || app != null ? Visibility.Visible : Visibility.Collapsed;
            for (int j = 0; j < (Widget ? 1 : 4); j++)
            {
                int cellMetric = Widget ? metric : j;
                var cell = cells[i, j];
                cell.Text = app == null ? "" : Format(Value(app, cellMetric), cellMetric);
                cell.Foreground =
                    cellMetric == metric ? Desktop.ResourceBrush(metric) : Theme.Brush("TextBrush");
            }
        }
    }
}

internal static partial class Desktop
{
    static Rankings mainRanks,
        performanceRanks,
        widgetRanks;
    internal static readonly ReviewProtection AppProtection = new(
        Path.Combine(LocalData.Root, "AppProtection.json")
    );

    internal static bool IsProtected(string executableName) =>
        AppProtection.Readable && AppProtection.Contains(executableName);

    internal static bool IsHomeRanking(Rankings rankings) => ReferenceEquals(rankings, mainRanks);

    internal static int AdvisedMetric()
    {
        if (ButtonNamed("SignalAction").CommandParameter is Destination.VideoMemory)
            return 2;
        return ActiveIssue().Key switch
        {
            "CPU" => 1,
            "VRAM" => 2,
            "RAM" => 3,
            _ => 0,
        };
    }

    static void BindRanks()
    {
        AppProtection.Reload();
        performanceRanks = new Rankings(
            Control<ContentControl>("PerformanceRanks"),
            i => OpenProcesses(dashboard, i, true),
            onChange: () => performanceRanks.Paint(data.Detail)
        );
        mainRanks = new Rankings(
            Control<ContentControl>("MainRanks"),
            i => OpenProcesses(dashboard, i, true),
            onChange: () => mainRanks.Paint(data.Detail)
        );
        widgetRanks = new Rankings(
            WidgetControl<ContentControl>("WidgetRanks"),
            i => OpenProcesses(widget, i, true),
            WidgetControl<UniformGrid>("RankTabs"),
            () => Safe(PaintWidget)
        );
    }

    static void LayoutRanks(PlayState state, bool work)
    {
        bool trend = widgetRanks.Index == 3;
        bool playing = state is PlayState.Playing or PlayState.External;
        bool both = (playing || work) && !Compact && !trend;
        var ranks = WidgetControl<ContentControl>("WidgetRanks");
        Grid.SetRow(ranks, both ? 1 : 2);
        ranks.Height = both ? 63 : double.NaN;
        WidgetVisible("Chart", trend || both);
        WidgetVisible("WidgetRanks", !trend);
        widgetRanks.Paint(data.Detail);
    }
}
