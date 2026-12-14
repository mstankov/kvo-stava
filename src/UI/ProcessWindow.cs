using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace KvoStava;

internal sealed partial class ProcessWindow
{
    readonly Window window;
    readonly DataGrid table;
    readonly TextBox query;
    ScrollViewer scroll;
    ProcessSnapshot snapshot;
    bool paused;
    readonly Action refresh;

    T Find<T>(string name)
        where T : class => (T)window.FindName(name);

    public ProcessWindow(Window parent, int metric, Action update, Action closed)
    {
        refresh = update;
        using var stream = typeof(ProcessWindow).Assembly.GetManifestResourceStream(
            "Processes.xaml"
        );
        window = (Window)System.Windows.Markup.XamlReader.Load(stream);
        window.Owner = parent;
        var area = SystemParameters.WorkArea;
        window.MinWidth = Math.Min(window.MinWidth, area.Width);
        window.MinHeight = Math.Min(window.MinHeight, area.Height);
        window.Width = Math.Min(window.Width, area.Width);
        window.Height = Math.Min(window.Height, area.Height);
        window.Icon = parent.Icon ?? Mascot.ImageFor(1, 0);
        table = Find<DataGrid>("List");
        table.AddHandler(
            ScrollViewer.ScrollChangedEvent,
            new ScrollChangedEventHandler(
                (_, e) =>
                {
                    if (e.OriginalSource is ScrollViewer viewer)
                        scroll = viewer;
                }
            )
        );
        window.AddHandler(
            System.Windows.Data.Binding.TargetUpdatedEvent,
            new EventHandler<System.Windows.Data.DataTransferEventArgs>(
                (_, e) =>
                {
                    if (e.TargetObject is Image image && image.DataContext is ProcessReading row)
                        ProcessIcons.Update(image, row);
                }
            )
        );
        Desktop.TranslateDialog(window);
        table.Columns[0].Header = Desktop.L("Process", "Процес");
        query = Find<TextBox>("Query");
        var clear = Find<Button>("ClearQuery");
        clear.Style = (Style)parent.FindResource(typeof(Button));
        clear.Content = Desktop.L("Clear", "Изчисти");
        clear.Click += (_, _) =>
        {
            query.Clear();
            query.Focus();
        };
        table.Sorting += (_, e) =>
        {
            e.Handled = true;
            var direction =
                e.Column.SortDirection == ListSortDirection.Descending
                    ? ListSortDirection.Ascending
                    : ListSortDirection.Descending;
            foreach (var column in table.Columns)
                column.SortDirection = null;
            e.Column.SortDirection = direction;
            Populate(resetScroll: true);
        };
        var pause = Find<Button>("PauseList");
        pause.Style = (Style)parent.FindResource(typeof(Button));
        pause.Click += (_, _) =>
        {
            paused = !paused;
            Status();
            pause.Content = Desktop.Translate(paused ? "Resume updates" : "Pause updates");
            if (!paused)
                refresh();
        };
        query.TextChanged += (_, _) => Populate(resetScroll: true);
        window.Closed += (_, _) => closed();
        window.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                window.Close();
            if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
            {
                query.Focus();
                query.SelectAll();
                e.Handled = true;
            }
        };
        SortBy(metric);
    }

    void Status()
    {
        string time = snapshot?.Time.ToLocalTime().ToString("T") ?? "—";
        Find<TextBlock>("Status").Text =
            (
                paused
                    ? Desktop.L("Paused at ", "Спряно в ")
                    : Desktop.L("Sampled at ", "Измерено в ")
            )
            + time
            + Desktop.L(
                " · CPU is normalized. VRAM can span adapters. Working sets can overlap.",
                " · CPU е нормализиран. VRAM може да обхваща различни адаптери. Работните множества може да се припокриват."
            );
    }

    internal void Filter(string app) => query.Text = app;

    public void SortBy(int metric)
    {
        foreach (var column in table.Columns)
            column.SortDirection = null;
        var first = table.Columns[
            metric switch
            {
                0 => 3,
                2 => 4,
                3 => 5,
                _ => 2,
            }
        ];
        first.SortDirection = ListSortDirection.Descending;
        if (snapshot != null)
        {
            query.Clear();
            Populate(resetScroll: true);
        }
    }

    public void Show(bool testing)
    {
        if (testing)
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = -8000;
            window.Top = -8000;
            window.ShowActivated = false;
        }
        if (window.WindowState == WindowState.Minimized)
            window.WindowState = WindowState.Normal;
        window.Show();
        window.UpdateLayout();
        if (!testing)
        {
            window.Activate();
            query.Focus();
        }
    }

    public void Update(ProcessSnapshot next)
    {
        if (paused || snapshot == next)
            return;
        snapshot = next;
        Status();
        Populate();
    }

    void Populate(bool resetScroll = false)
    {
        if (snapshot == null)
            return;
        string term = query.Text.Trim();
        Find<TextBlock>("Hint").Visibility =
            query.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var rows = snapshot
            .Rows.Where(r =>
                r.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || r.Pid.ToString().Contains(term)
                || (
                    r.Name.Equals("node", StringComparison.OrdinalIgnoreCase)
                    && "Node.js".Contains(term, StringComparison.OrdinalIgnoreCase)
                )
            )
            .ToArray();
        var sort = table
            .Columns.Where(c => c.SortDirection != null)
            .Select(c => (column: c, direction: c.SortDirection.Value))
            .ToArray();
        double offset = scroll?.VerticalOffset ?? 0;
        var selected = table.SelectedItem as ProcessReading;
        table.ItemsSource = rows;
        using (table.Items.DeferRefresh())
        {
            table.Items.SortDescriptions.Clear();
            foreach (var pair in sort)
            {
                pair.column.SortDirection = pair.direction;
                if (pair.column.SortMemberPath is "Cpu" or "Gpu" or "Ram" or "Vram")
                    table.Items.SortDescriptions.Add(
                        new SortDescription(
                            "Missing" + pair.column.SortMemberPath,
                            ListSortDirection.Ascending
                        )
                    );
                table.Items.SortDescriptions.Add(
                    new SortDescription(pair.column.SortMemberPath, pair.direction)
                );
            }
        }
        if (offset > 0)
            scroll?.ScrollToVerticalOffset(resetScroll ? 0 : offset);
        if (selected != null)
            table.SelectedItem = rows.FirstOrDefault(r =>
                r.Pid == selected.Pid
                && r.Name == selected.Name
                && r.StartTicks == selected.StartTicks
            );
        Find<TextBlock>("Count").Text = Desktop.L(
            $"{rows.Length} of {snapshot.Rows.Length}",
            $"{rows.Length} от {snapshot.Rows.Length}"
        );
        Find<TextBlock>("Empty").Text =
            rows.Length > 0 ? ""
            : snapshot.Rows.Length == 0 ? Desktop.L("No readings available", "Липсват данни")
            : Desktop.L("No matching processes", "Няма съвпадения");
    }
}

internal static partial class Desktop
{
    static ProcessWindow processWindow;

    static void RefreshProcesses() => processWindow?.Update(data.Detail.Processes);

    static void OpenProcesses(Window parent, int metric, bool focusMetric = false)
    {
        Safe(() =>
        {
            if (focusMetric)
                processWindow?.SortBy(metric);
            processWindow ??= new ProcessWindow(parent, metric, RefreshProcesses, () =>
                processWindow = null
            );
            RefreshProcesses();
            processWindow.Show(testing);
        });
    }
}
