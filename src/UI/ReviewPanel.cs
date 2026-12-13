using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace KvoStava;

internal sealed class ReviewPanel
{
    readonly Window window;
    readonly LoadReview load;
    readonly bool preview;
    readonly Action<string> inspect;
    AppClose pending;
    DateTime requested;
    string before,
        listed;
    bool confirming;

    T Find<T>(string name)
        where T : class => (T)window.FindName(name);

    string Feedback
    {
        set => Find<TextBlock>("Feedback").Text = value;
    }

    public ReviewPanel(
        Window owner,
        LoadReview load,
        Action<string> inspect,
        Action closed,
        bool preview
    )
    {
        this.load = load;
        this.preview = preview;
        this.inspect = inspect;
        using var stream = typeof(ReviewPanel).Assembly.GetManifestResourceStream("Review.xaml");
        window = (Window)System.Windows.Markup.XamlReader.Load(stream);
        window.Owner = owner;
        window.Height = Math.Min(window.Height, SystemParameters.WorkArea.Height - 20);
        window.Icon = owner.Icon;
        window.Resources[typeof(Button)] = owner.FindResource(typeof(Button));
        window.Closed += (_, _) => closed();
        window.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                window.Close();
        };
        Find<Button>("Recheck").Click += (_, _) => Refresh();
        Find<Button>("Inspect").Click += (_, _) =>
        {
            window.Close();
            this.inspect(null);
        };
        if (preview)
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = -9000;
            window.Top = -9000;
            window.ShowActivated = false;
        }
        window.Show();
        Refresh();
    }

    public void Activate()
    {
        window.WindowState = WindowState.Normal;
        window.Activate();
    }

    internal void Capture() => Desktop.CaptureWindow(window, "Review");

    internal void Close() => window.Close();

    static TextBlock Line(string text, int size = 13, bool bold = false) =>
        new()
        {
            Text = text,
            FontSize = size,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = bold ? Brushes.White : Brushes.LightSteelBlue,
            TextWrapping = TextWrapping.Wrap,
        };

    static Border Card(UIElement content) =>
        new()
        {
            Background = Theme.Brush("Surface"),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 9, 12, 10),
            Child = content,
        };

    void Stats()
    {
        var tiles = Find<UniformGrid>("Stats").Children;
        tiles.Clear();
        foreach (var resource in load.Resources)
        {
            var box = new StackPanel();
            var accent = resource.Active ? Brushes.Wheat : Theme.Brush("Accent");
            box.Children.Add(Line(resource.Name, 12, true));
            box.Children.Add(Line(resource.Reading, 16, true));
            var bar = new Border
            {
                Background = Theme.Brush("ControlFill"),
                Height = 4,
                CornerRadius = new CornerRadius(2),
                Margin = new Thickness(0, 7, 0, 4),
            };
            bar.Child = new Border
            {
                CornerRadius = new CornerRadius(2),
                Background = accent,
                RenderTransform = new ScaleTransform(resource.Fraction ?? 0, 1),
            };
            box.Children.Add(bar);
            var state = Line(resource.State, 12);
            state.Foreground = resource.Active ? accent : Brushes.LightSteelBlue;
            box.Children.Add(state);
            var card = Card(box);
            card.Margin = new Thickness(4, 0, 4, 0);
            tiles.Add(card);
        }
    }

    string Totals() => string.Join("   ·   ", load.Resources.Select(r => r.Name + " " + r.Reading));

    public void Update()
    {
        Stats();
        if (pending != null)
        {
            if (
                load.Fresh(DateTime.UtcNow)
                && load.Last > requested
                && !Workload.Latest.Processes.Rows.Any(r => r.Pid == pending.Pid)
                && Workload.Latest.Processes.Rows.Length > 0
            )
            {
                Feedback =
                    pending.Name
                    + " left the list. Compare live readings above. Before request · "
                    + before;
                pending = null;
                Refresh();
            }
            else if ((DateTime.UtcNow - requested).TotalSeconds > 18)
            {
                Feedback =
                    "Exit unconfirmed. Check the app for a save prompt or tray icon. No forced close.";
                pending = null;
                Refresh();
            }
        }
        else if (
            listed != load.Summary
            || !load.Fresh(DateTime.UtcNow)
            || (DateTime.UtcNow - listedAt).TotalSeconds > 45 && listed != ""
        )
        {
            Find<TextBlock>("Lead").Text =
                load.Count == 0 ? "Pressure eased" : "Load changed · " + load.Summary;
            Find<TextBlock>("Context").Text = "Refresh the list for current recommendations.";
            Find<StackPanel>("Candidates").IsEnabled = false;
        }
    }

    void Refresh()
    {
        Stats();
        var rows = Find<StackPanel>("Candidates");
        rows.Children.Clear();
        rows.IsEnabled = pending == null;
        Find<ScrollViewer>("ReviewScroll").ScrollToTop();
        listed = load.Summary;
        listedAt = load.Last;
        var now = DateTime.UtcNow;
        var candidates = load.Rank(now);
        Find<TextBlock>("Lead").Text =
            load.Count == 0 ? "No sustained pressure" : "Under pressure · " + listed;
        Find<TextBlock>("Context").Text =
            load.Count == 0
                ? "High use must last at least 15 seconds. Missing readings are excluded."
                : $"Background apps · Snapshot {load.Last.ToLocalTime():HH:mm:ss} · Averages over up to 30 seconds";
        if (candidates.Length == 0)
        {
            rows.Children.Add(
                Card(
                    Line(
                        !load.Fresh(now)
                            ? "Waiting for recent process readings. Refresh in a few seconds."
                        : load.Count == 0
                            ? "No action needed. You can still inspect individual processes."
                        : "No clear background contributor. The game itself may be busy, or Windows may have limited access to counters."
                    )
                )
            );
        }
        foreach (var item in candidates)
        {
            var app = item.App;
            var panel = new DockPanel();
            bool eligible = AppClose.Allowed(app.Name) && item.Duration.TotalSeconds >= 9;
            var button = new Button
            {
                Content = eligible ? "Close…" : "Inspect",
                Width = 96,
                Height = 30,
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            button.Click += (_, _) =>
            {
                if (eligible)
                    Offer(item);
                else
                {
                    window.Close();
                    inspect(app.Name);
                }
            };
            DockPanel.SetDock(button, Dock.Right);
            panel.Children.Add(button);
            var body = new StackPanel();
            body.Children.Add(
                Line(
                    app.Summary + "   ·   " + LoadReview.Duration(item.Duration) + " observed",
                    14,
                    true
                )
            );
            var metrics = Line(
                ProcessReading
                    .Describe(item.Usage[0], item.Usage[1], item.Usage[3], item.Usage[2])
                    .Replace("\n", "     "),
                12
            );
            metrics.Foreground = Theme.Brush("Accent");
            metrics.Margin = new Thickness(0, 4, 0, 4);
            body.Children.Add(metrics);
            body.Children.Add(Line(AppClose.Suggestion(app.Name), 12));
            panel.Children.Add(body);
            var card = Card(panel);
            card.Margin = new Thickness(0, 0, 4, 7);
            rows.Children.Add(card);
        }
    }

    AppClose Resolve(Contributor item)
    {
        var now = DateTime.UtcNow;
        if (listed != load.Summary || (now - listedAt).TotalSeconds > 45)
            return null;
        var current = load.Rank(now)
            .FirstOrDefault(c => c.App.Name == item.App.Name && c.Duration.TotalSeconds >= 9);
        if (current == null)
            return null;
        var target = AppClose.Identify(current.App, load.Last);
        return
            target != null
            && item.App.Members.Any(m => m.Pid == target.Pid)
            && target.Start <= listedAt
            ? target
            : null;
    }

    DateTime listedAt;

    void Offer(Contributor item)
    {
        if (preview || confirming || pending != null)
            return;
        confirming = true;
        try
        {
            var target = Resolve(item);
            if (target == null)
            {
                Feedback =
                    "The load changed or there is no single accessible app window. Refresh or close it yourself.";
                return;
            }
            bool confirmed =
                MessageBox.Show(
                    window,
                    $"Ask {item.App.Label} (PID {target.Pid}) to close its main window?\n\nSave work and check calls, downloads and other tabs first. The app decides whether to prompt or keep running.",
                    "Request window close",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning,
                    MessageBoxResult.No
                ) == MessageBoxResult.Yes;
            var message = target.ConfirmAndRequest(confirmed, () => Resolve(item), target.Request);
            if (message != null)
            {
                Feedback = message;
                return;
            }
            before = Totals();
            requested = DateTime.UtcNow;
            pending = target;
            Find<StackPanel>("Candidates").IsEnabled = false;
            Feedback = "Waiting for " + item.App.Label + ". Check for a save prompt.";
        }
        catch (Exception e)
        {
            System.Diagnostics.Trace.WriteLine(e);
            Feedback =
                "Could not confirm the window state. Check the app directly. No retry or forced close.";
        }
        finally
        {
            confirming = false;
        }
    }
}

internal static partial class Desktop
{
    static ReviewPanel reviewPanel;

    static void OpenReview(Window parent)
    {
        if (reviewPanel != null)
        {
            reviewPanel.Activate();
            return;
        }
        reviewPanel = new ReviewPanel(
            parent,
            review,
            filter =>
            {
                OpenProcesses(
                    parent,
                    Array.FindIndex(review.Resources, r => r.Active) switch
                    {
                        0 => 1,
                        2 => 3,
                        3 => 2,
                        _ => 0,
                    },
                    true
                );
                if (filter != null)
                    processWindow?.Filter(filter);
            },
            () => reviewPanel = null,
            testing
        );
    }
}
