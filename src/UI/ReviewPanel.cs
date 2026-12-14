using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;

namespace KvoStava;

internal sealed class ReviewPanel
{
    readonly Window window;
    readonly LoadReview load;
    readonly bool preview;
    readonly Action<string> inspect;
    readonly ReviewProtection protection = Desktop.AppProtection;
    readonly Desktop.MeterStrip readings;
    readonly List<Button> closeButtons = [];
    RecoveryAttempt Pending => load.PendingRecovery;
    RecoveryResult displayed;
    string listed;
    DateTime listedAt;
    bool confirming,
        following;

    T Find<T>(string name)
        where T : class => (T)window.FindName(name);

    void ReportRequested(string name) =>
        Report(
            Desktop.L(
                $"Close requested for {name}. Check the app for a save prompt.",
                $"Заявено е затваряне на {name}. Проверете за подкана за запис."
            )
        );

    void Report(string headline, string detail = null)
    {
        Find<Border>("Result").Visibility = Visibility.Visible;
        Find<TextBlock>("Feedback").Text = ReviewCopy.Text(headline);
        var measurements = Find<TextBlock>("Measurements");
        measurements.Text = ReviewCopy.Text(detail);
        measurements.Visibility = detail == null ? Visibility.Collapsed : Visibility.Visible;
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
        window = LoadWindow("Review.xaml", owner);
        readings = new Desktop.MeterStrip(Find<UniformGrid>("Stats"), load);
        window.Closed += (_, _) => closed();
        window.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                window.Close();
        };
        Find<Button>("Recheck").Click += (_, _) => Refresh();
        Find<Button>("Protection").Click += (_, _) => EditProtection(null);
        Find<Button>("Inspect").Click += (_, _) => Inspect(null);
        if (preview)
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = -9000;
            window.Top = -9000;
            window.ShowActivated = false;
        }
        window.Show();
        Refresh();
        following = Pending != null;
        if (Pending != null && load.RecoveryOutcome == null)
            ReportRequested(Pending.Label);
        Update();
    }

    static Window LoadWindow(string resource, Window owner)
    {
        using var stream = typeof(ReviewPanel).Assembly.GetManifestResourceStream(resource);
        var dialog = (Window)XamlReader.Load(stream);
        Desktop.TranslateDialog(dialog);
        dialog.Owner = owner;
        var area = SystemParameters.WorkArea;
        dialog.MinWidth = Math.Min(dialog.MinWidth, area.Width);
        dialog.MinHeight = Math.Min(dialog.MinHeight, area.Height);
        dialog.Height = Math.Min(dialog.Height, area.Height);
        dialog.Width = Math.Min(dialog.Width, area.Width);
        dialog.Icon = owner.Icon;
        dialog.Resources[typeof(Button)] = owner.FindResource(typeof(Button));
        return dialog;
    }

    void EditProtection(string include)
    {
        if (preview)
            return;
        protection.Reload();
        var dialog = LoadWindow("ReviewProtection.xaml", window);
        var names = (TextBox)dialog.FindName("ProtectedNames");
        var notice = (TextBlock)dialog.FindName("StorageNotice");
        notice.Text = Desktop.L(
            "A name protects all processes with that name, even in unrelated projects.",
            "Името защитава всички едноименни процеси, дори в различни проекти."
        );
        names.Text = string.Join(
            Environment.NewLine,
            include == null
                ? protection.Names
                : protection.Names.Append(include).Distinct(StringComparer.OrdinalIgnoreCase)
        );
        if (!protection.Readable)
            notice.Text = Desktop.L(
                "Protection settings could not be read. Retry or explicitly replace them.",
                "Настройките не могат да се прочетат. Пробвайте пак или заменете списъка."
            );
        ((Button)dialog.FindName("Defaults")).Click += (_, _) =>
            names.Text = protection.DefaultText;
        ((Button)dialog.FindName("Save")).Click += (_, _) =>
        {
            if (
                !protection.Readable
                && MessageBox.Show(
                    dialog,
                    Desktop.L(
                        "This will replace the unreadable list with the names shown. Continue?",
                        "Това ще замени нечетимия списък с показаните имена. Продължаване?"
                    ),
                    dialog.Title,
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning,
                    MessageBoxResult.No
                ) != MessageBoxResult.Yes
            )
                return;
            string error = protection.Save(names.Text);
            if (error == null)
                dialog.DialogResult = true;
            else
                notice.Text = ReviewCopy.Text(error);
        };
        dialog.Loaded += (_, _) => names.Focus();
        if (dialog.ShowDialog() == true)
            Report(Desktop.L("App protection saved.", "Защитата е записана."));
        Refresh();
    }

    void Inspect(string filter)
    {
        inspect(filter);
    }

    public void Activate()
    {
        window.WindowState = WindowState.Normal;
        window.Activate();
    }

    internal void Capture()
    {
        Desktop.CaptureWindow(window, "Review");
        window.Width = window.MinWidth;
        window.Height = window.MinHeight;
        Desktop.CaptureWindow(window, "ReviewMinimum");
    }

    internal void Close() => window.Close();

    static TextBlock Line(string text, int size = 13, bool bold = false) =>
        new()
        {
            Text = ReviewCopy.Text(text),
            FontSize = size,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = Theme.Brush(bold ? "TextBrush" : "Muted"),
            TextWrapping = TextWrapping.Wrap,
        };

    static Border Card(UIElement content) =>
        new()
        {
            Background = Theme.Brush("Surface"),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 8, 12, 9),
            Child = content,
        };

    bool ListCurrent(DateTime now) =>
        listed == load.Summary
        && load.Fresh(now)
        && load.MeterFresh(now)
        && (now - listedAt).TotalSeconds is >= 0 and <= 45;

    public void Update()
    {
        var now = DateTime.UtcNow;
        readings.Paint();
        if (load.RecoveryOutcome is { } result && result != displayed)
        {
            displayed = result;
            Report(result.Headline, result.Detail);
            if (result.Complete && following)
            {
                following = false;
                MarkStale();
            }
        }
        else if (!ListCurrent(now) && Find<TextBlock>("Context").Tag is true)
            MarkStale();
    }

    void MarkStale()
    {
        Find<TextBlock>("Lead").Text =
            load.Count == 0
                ? Desktop.L("Load changed", "Натоварването се промени")
                : Desktop.L("Sustained high use", "Продължително натоварване");
        var context = Find<TextBlock>("Context");
        context.Text = Desktop.L(
            "App list out of date. Refresh before requesting a close.",
            "Списъкът е остарял. Опреснете преди заявка за затваряне."
        );
        context.Tag = false;
        DisableCloseRequests();
    }

    void DisableCloseRequests()
    {
        foreach (var button in closeButtons)
            button.IsEnabled = false;
    }

    void Refresh()
    {
        var now = DateTime.UtcNow;
        readings.Paint();
        protection.Reload();
        var rows = Find<StackPanel>("Candidates");
        closeButtons.Clear();
        rows.Children.Clear();
        Find<ScrollViewer>("ReviewScroll").ScrollToTop();
        listed = load.Summary;
        listedAt = load.Last;
        var candidates = load.Rank(now);
        bool ready = load.MeterFresh(now) && load.Fresh(now);
        var context = Find<TextBlock>("Context");
        context.Tag = candidates.Length > 0;
        Find<TextBlock>("Lead").Text =
            !ready ? Desktop.L("Waiting for readings", "Изчакване на данни")
            : load.Count == 0 ? Desktop.L("No sustained pressure", "Няма продължително натоварване")
            : Desktop.L("Sustained high use · ", "Продължително натоварване · ") + listed;
        context.Text =
            !ready
                ? Desktop.L(
                    "Refresh when the live readings are available.",
                    "Опреснете при наличие на нови данни."
                )
            : !protection.Readable
                ? Desktop.L(
                    "App protection could not be read. Open App protection to restore it.",
                    "Защитата не е прочетена. Отворете настройките за защита."
                )
            : load.Count == 0
                ? Desktop.L(
                    "This review looks for high use that lasts at least 15 seconds.",
                    "Показва високо натоварване в продължение на поне 15 секунди."
                )
            : Desktop.L(
                $"Background apps at {load.Last.ToLocalTime():HH:mm:ss} · Up to 30 seconds of readings",
                $"Приложения към {load.Last.ToLocalTime():HH:mm:ss} · Данни за до 30 секунди"
            );
        if (candidates.Length == 0)
        {
            rows.Children.Add(
                Card(
                    Line(
                        !ready ? "Waiting for a recent system and process sample."
                        : load.Count == 0
                            ? "No action suggested. Open All processes to inspect individual apps."
                        : "No clear background contributor in the available counters. Check the game or foreground app."
                    )
                )
            );
        }
        foreach (var item in candidates)
            rows.Children.Add(Recommendation(item));
    }

    Border Recommendation(Contributor item)
    {
        var app = item.App;
        bool protectedApp = protection.Contains(app.Name);
        bool canCheck =
            !protectedApp
            && protection.Readable
            && AppClose.Allowed(app.Name)
            && item.Duration.TotalSeconds >= 9;
        var target = canCheck && !preview ? AppClose.Identify(app, listedAt) : null;
        bool canClose = target != null;
        var panel = new DockPanel();
        var actions = new StackPanel
        {
            Margin = new Thickness(10, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (canClose || canCheck && preview)
        {
            var close = new Button
            {
                Content = Desktop.L("Close window…", "Затвори прозорец…"),
                MinWidth = 120,
                Margin = new Thickness(0, 0, 0, 4),
                IsEnabled = !preview && Pending == null,
            };
            System.Windows.Automation.AutomationProperties.SetName(
                close,
                $"{close.Content} {app.Label}"
            );
            close.Click += (_, _) => Offer(item, target);
            closeButtons.Add(close);
            actions.Children.Add(close);
        }
        var inspectApp = new Button { Content = Desktop.L("Inspect", "Преглед"), MinWidth = 120 };
        System.Windows.Automation.AutomationProperties.SetName(
            inspectApp,
            $"{inspectApp.Content} {app.Label}"
        );
        inspectApp.Click += (_, _) => Inspect(app.Name);
        actions.Children.Add(inspectApp);
        if (!protectedApp)
        {
            var protect = new Button
            {
                Content = Desktop.L("Protect app…", "Защити…"),
                MinWidth = 120,
                Margin = new Thickness(0, 4, 0, 0),
                IsEnabled = !preview,
            };
            System.Windows.Automation.AutomationProperties.SetName(
                protect,
                Desktop.L($"Protect {app.Label}", $"Защити {app.Label}")
            );
            protect.Click += (_, _) => EditProtection(app.Name);
            actions.Children.Add(protect);
        }
        DockPanel.SetDock(actions, Dock.Right);
        panel.Children.Add(actions);
        var body = new StackPanel();
        string state = protectedApp ? Desktop.L("   ·   Protected", "   ·   Защитено") : "";
        body.Children.Add(Line(app.Summary + state, 17, true));
        var observed = item.ObservedLoad(load.Resources)
            .Split("   ·   ", StringSplitOptions.RemoveEmptyEntries);
        if (observed.Length > 0)
        {
            var impact = Line(string.Join("   ·   ", observed.Take(2)), 15, true);
            impact.Foreground = Theme.Brush("Advisory");
            impact.Margin = new Thickness(0, 4, 0, 2);
            body.Children.Add(impact);
        }
        body.Children.Add(Line(AppClose.Suggestion(app.Name, item.Usage[1] >= 3), 14));
        var details = new StackPanel();
        details.Children.Add(
            Line(
                item.ObservedLoad(load.Resources)
                    + "   ·   "
                    + LoadReview.Duration(item.Duration)
                    + Desktop.L(" observed", " наблюдение"),
                14
            )
        );
        details.Children.Add(Line(item.Benefit(load.Resources), 14));
        body.Children.Add(
            new Expander
            {
                Header = Desktop.L("Usage and estimate", "Използване и прогноза"),
                Foreground = Theme.Brush("Accent"),
                Content = details,
                Margin = new Thickness(0, 6, 0, 0),
            }
        );
        if (canCheck && !canClose && !preview)
            body.Children.Add(
                Line("Review needs one accessible app window to request a close.", 12)
            );
        panel.Children.Add(body);
        var card = Card(panel);
        card.Margin = new Thickness(0, 0, 4, 6);
        return card;
    }

    AppClose Resolve(Contributor item, AppClose expected)
    {
        var now = DateTime.UtcNow;
        protection.Reload();
        if (!ListCurrent(now) || !protection.Readable || protection.Contains(item.App.Name))
            return null;
        var current = load.Rank(now)
            .FirstOrDefault(c =>
                c.App.Name.Equals(item.App.Name, StringComparison.OrdinalIgnoreCase)
                && c.Duration.TotalSeconds >= 9
                && c.App.Members.Any(m => m.Pid == expected.Pid)
            );
        return current == null ? null : AppClose.Identify(current.App, load.Last);
    }

    void Offer(Contributor item, AppClose target)
    {
        if (preview || confirming || Pending != null || target == null)
            return;
        confirming = true;
        try
        {
            if (Resolve(item, target) != target)
            {
                Report("This app or the load changed. Refresh the list.");
                return;
            }
            bool confirmed =
                MessageBox.Show(
                    window,
                    Desktop.L(
                        $"Ask {item.App.Label} (PID {target.Pid}) to close one window?\n\n{item.Benefit(load.Resources)}\n\nSave work and check calls, downloads and other tabs first. The app can ask you to save or keep running.",
                        $"Да се поиска ли затваряне на прозорец на {item.App.Label} (PID {target.Pid})?\n\nЗапазете работата си и проверете разговорите, изтеглянията и разделите. Приложението може да поиска потвърждение или да остане отворено."
                    ),
                    Desktop.L("Request window close", "Заявка за затваряне"),
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning,
                    MessageBoxResult.No
                ) == MessageBoxResult.Yes;
            var now = DateTime.UtcNow;
            var before = load.Measure(now.AddSeconds(-7), now);
            var message = target.ConfirmAndRequest(
                confirmed,
                () => Resolve(item, target),
                target.Request
            );
            if (message != null)
            {
                Report(message);
                return;
            }
            load.FollowRecovery(new(target, item.App.Label, now, before));
            following = true;
            DisableCloseRequests();
            ReportRequested(item.App.Label);
        }
        catch (Exception error)
        {
            System.Diagnostics.Trace.WriteLine(error);
            Report("Could not verify or reach the window. Check the app directly.");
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
