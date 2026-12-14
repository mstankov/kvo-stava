using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace KvoStava;

internal static partial class Desktop
{
    static string WelcomeFlag => Path.Combine(LocalData.Root, "welcome.done");

    static void SetupWelcome()
    {
        var count = Title.All.Count(t => t.Installed);
        var screens = DisplayInventory.Connected().Count;
        Text(
            "Intro",
            L(
                $"Found {count} games and {screens} displays. Personalize your setup in four steps.",
                $"Игри: {count} · Екрани: {screens}. Персонализирайте настройките в четири стъпки."
            )
        );
        if (File.Exists(WelcomeFlag))
            Control<Border>("Welcome").Visibility = Visibility.Collapsed;
    }

    static void DismissWelcome()
    {
        Control<Border>("Welcome").Visibility = Visibility.Collapsed;
        if (!testing)
            SafeSave.Text(WelcomeFlag, "1");
    }

    static bool scanningGames;

    static Title[] ReconcileKnown(Title[] scan)
    {
        var originals = Title.Known.ToDictionary(t => t.ID);
        return scan.Select(t =>
            {
                if (!originals.TryGetValue(t.ID, out var original))
                    return t;
                original.Installed = t.Installed;
                original.Preview = t.Preview;
                return original;
            })
            .ToArray();
    }

    static async void ScanGames(string path)
    {
        if (scanningGames)
            return;
        if (Session.Active || tracked != null || busy)
        {
            Notify(
                L(
                    "Finish your current game before scanning.",
                    "Завършете текущата игра преди сканиране."
                )
            );
            return;
        }
        scanningGames = true;
        try
        {
            RefreshGameTiles();
            Text("Results", L("Scanning local libraries…", "Сканиране на локалните библиотеки…"));
            var result = await Task.Run(() =>
            {
                if (path != null)
                    Catalog.Add(path);
                var scan = Catalog.ScanDetached();
                return (Games: scan, Profiles: scan.ToDictionary(t => t.ID, Policy.Load));
            });
            if (page != 4 || tracked != null || busy || Session.Active)
            {
                Notify(
                    L(
                        "Scan finished. Return to Games and scan again to update the list.",
                        "Сканирането приключи. Сканирайте отново в „Игри“, за да обновите списъка."
                    )
                );
                return;
            }
            Title.All = ReconcileKnown(result.Games);
            selected = Title.All.FirstOrDefault(t =>
                path != null
                && string.Equals(t.CustomPath, path, StringComparison.OrdinalIgnoreCase)
            )
                ?? Title.All.FirstOrDefault(t => t.Installed && t.ID == selected.ID)
                ?? Title.All[0];
            // A profile may have been saved while the scan was in progress.
            foreach (var id in settings.Keys)
                if (result.Profiles.ContainsKey(id))
                    result.Profiles[id] = settings[id];
            settings = result.Profiles;
            overrideMode = -1;
            scanningGames = false;
            if (path != null)
            {
                starOnly = recentOnly = false;
                Control<TextBox>("Search").Clear();
            }
            DismissWelcome();
            Text("LibrarySelection", selected.Installed ? selected.Name : "Choose a game");
            Library();
            Refresh();
            PaintWidget();
        }
        catch (Exception ex)
        {
            Log("Library scan · " + ex.Message);
            var message = L(
                "Could not update the game library. Check file access and scan again.",
                "Неуспешно обновяване на игрите. Проверете достъпа до файловете и опитайте отново."
            );
            Notify(message);
            if (page == 4)
                Text("Results", message);
        }
        finally
        {
            scanningGames = false;
            if (page == 4)
                Safe(RefreshGameTiles);
        }
    }

    static void AddGame()
    {
        var picker = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Local game executable|*.exe",
            Title = L("Choose a trusted game", "Изберете надеждна игра"),
        };
        if (picker.ShowDialog(dashboard) == true)
            ScanGames(picker.FileName);
    }

    static string LimitSummary(Title title, Policy policy, int cap)
    {
        string limits = cap + " FPS";
        if (!title.FileMode || title.ID is "2694490" or "d4" or "227300")
            limits += L(" · 30 FPS in background", " · 30 FPS на заден план");
        if (title.ID == "570")
            limits += L(" · 60 FPS in menus", " · 60 FPS в менюто");
        if (title.ID == "2694490" && policy.Dynamic)
        {
            int target = Math.Clamp(Math.Min(policy.Min, cap), 30, 60);
            limits += L(
                $" · Dynamic resolution target {target} FPS",
                $" · Динамична резолюция с цел {target} FPS"
            );
        }
        return limits;
    }

    static Window BuildLaunchConfirmation(Title title, Policy policy, int cap)
    {
        var ownerWindow = dashboard.IsVisible ? dashboard : widget;
        var dialog = new Window
        {
            Owner = ownerWindow.IsVisible ? ownerWindow : null,
            Icon = dashboard.Icon,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Width = Math.Min(540, SystemParameters.WorkArea.Width),
            SizeToContent = SizeToContent.Height,
            MaxHeight = SystemParameters.WorkArea.Height,
            Background = Theme.Brush("CanvasBrush"),
            Foreground = Theme.Brush("TextBrush"),
            FontSize = 15,
            FontFamily = dashboard.FontFamily,
            Title = L("Confirm Smart Launch", "Потвърждение за умно стартиране"),
        };
        dialog.Resources[typeof(Button)] = dashboard.FindResource(typeof(Button));
        var layout = new DockPanel();
        dialog.Content = new Border
        {
            Background = Theme.Brush("CanvasBrush"),
            Padding = new Thickness(22),
            Child = layout,
        };
        var actions = new WrapPanel
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 14, 0, 0),
        };
        DockPanel.SetDock(actions, Dock.Bottom);
        layout.Children.Add(actions);
        var cancel = new Button
        {
            Content = L("Cancel", "Отказ"),
            IsCancel = true,
            IsDefault = true,
            MinWidth = 94,
        };
        var launch = new Button
        {
            Content = L("Apply and launch", "Приложи и стартирай"),
            Foreground = Theme.Brush("Ink"),
            Background = Theme.Brush("Accent"),
            Margin = new Thickness(10, 0, 0, 0),
            MinWidth = 154,
        };
        launch.Click += (_, _) => dialog.DialogResult = true;
        actions.Children.Add(cancel);
        actions.Children.Add(launch);
        dialog.Loaded += (_, _) => cancel.Focus();
        var body = new StackPanel();
        layout.Children.Add(
            new ScrollViewer
            {
                Content = body,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            }
        );
        void Add(string text, int size = 15, string color = "TextBrush")
        {
            body.Children.Add(
                new TextBlock
                {
                    Text = text,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = Theme.Brush(color),
                    FontSize = size,
                    FontWeight = size > 15 ? FontWeights.SemiBold : FontWeights.Normal,
                    Margin = new Thickness(0, 0, 0, 10),
                }
            );
        }
        Add(title.Name, 23);
        Add(
            title.FileMode
                ? L("Temporary game settings", "Временни настройки на играта")
                : L("Temporary NVIDIA profile", "Временен профил на NVIDIA")
        );
        Add(LimitSummary(title, policy, cap), 18, "Accent");
        Add(
            L(
                "WHAT NOW saves the current values before applying the limit and restores them after exit.",
                "WHAT NOW запазва текущите стойности преди прилагане на лимита и ги възстановява след изход."
            )
        );
        Add(SamplingLabel(policy), 14, "Muted");
        Add(
            Readiness(title, CurrentReading),
            15,
            CurrentReading.VramAvailable && CurrentReading.Free < title.Need ? "Advisory" : "Muted"
        );
        Add(
            L(
                "For monitoring only, cancel and choose Launch unchanged.",
                "За наблюдение без промени изберете „Отказ“ и „Стартирай без промени“."
            ),
            14,
            "Muted"
        );
        return dialog;
    }
}
