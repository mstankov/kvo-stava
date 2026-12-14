using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KvoStava;

internal static partial class Desktop
{
    static ImageBrush Cover(Title title, bool wide)
    {
        string key = title.ID + (wide ? "w" : "p");
        if (!art.ContainsKey(key))
        {
            if (art.Count >= 32)
                art.Remove(art.Keys.First());
            art[key] = null;
            try
            {
                var dir = Path.Combine(Catalog.Steam, "appcache", "librarycache", title.ID);
                if (!title.LaunchPath().StartsWith("steam:") && File.Exists(title.LaunchPath()))
                {
                    var iconPath = title.LaunchPath();
                    using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(iconPath))
                    {
                        var src = Imaging.CreateBitmapSourceFromHIcon(
                            icon.Handle,
                            Int32Rect.Empty,
                            BitmapSizeOptions.FromEmptyOptions()
                        );
                        src.Freeze();
                        var ico = new ImageBrush(src)
                        {
                            Stretch = Stretch.Uniform,
                            Viewport = new Rect(.25, .25, .5, .5),
                        };
                        ico.Freeze();
                        art[key] = ico;
                    }
                }
                else if (Directory.Exists(dir))
                {
                    var file = Directory
                        .GetFiles(
                            dir,
                            wide ? "library_header.jpg" : "library_capsule.jpg",
                            SearchOption.AllDirectories
                        )
                        .FirstOrDefault();
                    if (file != null)
                    {
                        var b = new BitmapImage();
                        b.BeginInit();
                        b.CacheOption = BitmapCacheOption.OnLoad;
                        b.DecodePixelWidth = wide ? 420 : 280;
                        b.UriSource = new Uri(file);
                        b.EndInit();
                        b.Freeze();
                        var brush = new ImageBrush(b) { Stretch = Stretch.UniformToFill };
                        brush.Freeze();
                        art[key] = brush;
                    }
                }
            }
            catch (Exception error)
            {
                System.Diagnostics.Trace.WriteLine(error.Message);
            }
        }
        return art[key];
    }

    static string Initials(Title t)
    {
        return string.Concat(
            t.Name.Split(' ').Where(a => a.Length > 0 && a != "of").Take(3).Select(a => a[0])
        );
    }

    static Brush fallback => Theme.Brush("SelectedFill");

    sealed record GameTile(Title Game, Button Button, TextBlock Profile, TextBlock Readiness);

    static readonly List<GameTile> tiles = [];

    static string TileReadiness(Title title, Meter meter)
    {
        if (meter.Adapter?.Integrated == true)
            return L("Shared graphics memory", "Споделена видеопамет");
        if (title.Need <= 0)
            return L("VRAM requirement unknown", "Неизвестно изискване за VRAM");
        if (!meter.VramAvailable)
            return L($"~{title.Need} GiB needed · Fit unknown", $"~{title.Need} GiB · Няма данни");
        return meter.Free < title.Need
            ? L($"~{title.Need} GiB needed · Tight", $"~{title.Need} GiB · Недостиг")
            : L($"~{title.Need} GiB needed · Fits", $"~{title.Need} GiB · Достатъчно");
    }

    static void RefreshGameTiles()
    {
        Text(
            "LibraryCapacity",
            data.Adapter?.Integrated == true ? L("Shared graphics memory", "Споделена видеопамет")
                : CurrentReading.VramAvailable
                    ? L(
                        $"{CurrentReading.Free:0.0} GiB VRAM available · Game requirements are estimates.",
                        $"Свободни {CurrentReading.Free:0.0} GiB VRAM · Ориентировъчни изисквания."
                    )
                : L("Video memory unavailable · Fit unknown", "Липсват данни за видеопаметта")
        );
        ButtonNamed("OpenProfile").IsEnabled = selected.Installed && tracked == null;
        ButtonNamed("AddGame").IsEnabled = ButtonNamed("Rescan").IsEnabled =
            !scanningGames && !Session.Active && tracked == null;
        bool cooling = FreshCooling()?.Warning != null;
        foreach (var tile in tiles)
        {
            var title = tile.Game;
            bool launchOnly = LauncherOnly(title);
            var preferences = settings[title.ID];
            int tier = preferences.Tier(data, title);
            int cap = preferences.Cap(
                title,
                tier,
                title == selected ? Learned(title, preferences, tier)?.Cap ?? 0 : 0
            );
            tile.Profile.Text = launchOnly
                ? L("Launcher only", "Само стартер")
                : $"{Translate(Policy.Name(preferences.Intent))} · {cap} FPS";
            tile.Profile.Foreground = launchOnly ? Brushes.Wheat : Theme.Brush("Accent");
            tile.Readiness.Text = cooling
                ? L("Check cooling", "Проверете охлаждането")
                : TileReadiness(title, CurrentReading);
            tile.Readiness.Foreground =
                cooling || (CurrentReading.VramAvailable && CurrentReading.Free < title.Need)
                    ? Theme.Brush("Advisory")
                    : Theme.Brush("Muted");
            tile.Button.IsEnabled = tracked == null && !scanningGames;
            tile.Button.Background =
                title == selected ? Theme.Brush("SelectedFill") : Theme.Brush("Surface");
            tile.Button.ToolTip = $"{title.Name} · {GameRequirement(title, CurrentReading)}";
            string label = $"{title.Name}. {tile.Profile.Text}. {tile.Readiness.Text}.";
            if (System.Windows.Automation.AutomationProperties.GetName(tile.Button) != label)
                System.Windows.Automation.AutomationProperties.SetName(tile.Button, label);
        }
    }

    static void Library()
    {
        var panel = Control<System.Windows.Controls.Primitives.UniformGrid>("Tiles");
        panel.Children.Clear();
        tiles.Clear();
        string query = Control<TextBox>("Search").Text.Trim();
        ButtonNamed("ClearFilters").Visibility =
            starOnly || recentOnly || query.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Highlight("Stars", starOnly);
        Highlight("Recent", recentOnly);
        var observed = report.LatestMeasurements();
        var recent = new List<Title>();
        if (File.Exists(history))
            foreach (var line in File.ReadLines(history))
            {
                var match = Title.All.FirstOrDefault(t => line.Contains(t.Name + " · "));
                if (match != null && !recent.Contains(match))
                    recent.Add(match);
            }
        foreach (
            var t in (
                recentOnly
                    ? recent.Take(6)
                    : Title.All.OrderByDescending(a => favorites.Contains(a.ID)).AsEnumerable()
            )
        )
        {
            if (!t.Installed)
                continue;
            if (
                (starOnly && !favorites.Contains(t.ID))
                || t.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0
            )
                continue;
            bool fav = favorites.Contains(t.ID);
            var box = new Grid { Margin = new Thickness(0, 0, 10, 12) };
            var inner = new Grid { Height = 184 };
            var cover = Cover(t, true);
            inner.Children.Add(
                new Border
                {
                    Background = cover ?? fallback,
                    BorderThickness = new Thickness(1),
                    BorderBrush = Theme.Brush("ControlFill"),
                    CornerRadius = new CornerRadius(8),
                    Height = 98,
                    VerticalAlignment = VerticalAlignment.Top,
                    Child =
                        cover == null
                            ? new TextBlock
                            {
                                Text = Initials(t),
                                HorizontalAlignment = HorizontalAlignment.Center,
                                VerticalAlignment = VerticalAlignment.Center,
                                FontSize = 26,
                            }
                            : null,
                }
            );
            inner.Children.Add(
                new TextBlock
                {
                    Text = t.Name,
                    FontSize = 16,
                    FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(1, 103, 34, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                }
            );
            var profile = new TextBlock
            {
                FontSize = 13,
                Margin = new Thickness(1, 126, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            var readiness = new TextBlock
            {
                FontSize = 13,
                Foreground = Theme.Brush("Secondary"),
                Margin = new Thickness(1, 145, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            inner.Children.Add(profile);
            inner.Children.Add(readiness);
            if (observed.TryGetValue(t.ID, out var reading))
                inner.Children.Add(
                    new TextBlock
                    {
                        Text = L(
                            $"{reading.Fps:0} sampled FPS · {reading.Time.ToLocalTime():MMM d}",
                            $"{reading.Fps:0} измерени FPS · {reading.Time.ToLocalTime():d MMM}"
                        ),
                        FontSize = 13,
                        Foreground = Theme.Brush("Secondary"),
                        Margin = new Thickness(1, 163, 0, 0),
                        TextTrimming = TextTrimming.CharacterEllipsis,
                    }
                );
            var pick = new Button
            {
                Content = inner,
                Height = 200,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                IsEnabled = tracked == null,
            };
            pick.Click += (a, b) =>
                Safe(() =>
                {
                    if (tracked != null)
                        return;
                    RememberGame(t);
                    DismissWelcome();
                    Tab(3);
                    PaintWidget();
                });
            var star = new Button
            {
                Background = Brushes.Transparent,
                Content = fav ? "★" : "☆",
                FontSize = 18,
                Foreground = Brushes.Wheat,
                ToolTip = fav
                    ? L("Remove from favorites", "Премахни от любими")
                    : L("Add to favorites", "Добави в любими"),
                Width = 36,
                Height = 36,
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 0, 4, 62),
            };
            star.Click += (a, b) =>
                Safe(() =>
                {
                    if (fav)
                        favorites.Remove(t.ID);
                    else
                        favorites.Add(t.ID);
                    try
                    {
                        SaveUI();
                    }
                    catch
                    {
                        if (fav)
                            favorites.Add(t.ID);
                        else
                            favorites.Remove(t.ID);
                        throw;
                    }
                    Library();
                });
            tiles.Add(new(t, pick, profile, readiness));
            System.Windows.Automation.AutomationProperties.SetName(
                star,
                star.ToolTip + " · " + t.Name
            );
            box.Children.Add(pick);
            box.Children.Add(star);
            panel.Children.Add(box);
        }
        RefreshGameTiles();
        var count = Title.All.Count(t => t.Installed);
        Text(
            "Detected",
            L(
                $"{count} installed · Steam, Epic and known launchers",
                $"Инсталирани: {count} · Steam, Epic и други"
            )
        );
        Text(
            "Results",
            scanningGames ? L("Scanning local libraries…", "Сканиране на локалните библиотеки…")
                : panel.Children.Count == 0
                    ? count == 0
                            ? L(
                                "No games found. Use Add game to choose a local executable.",
                                "Няма открити игри. Добавете игра от компютъра си."
                            )
                        : L(
                            "No matches. Clear filters or try another name.",
                            "Няма съвпадения. Изчистете филтрите или опитайте с друго име."
                        )
                : L(
                    $"{panel.Children.Count} shown · Choose a game to review its profile.",
                    $"Показани: {panel.Children.Count} · Изберете игра, за да видите профила ѝ."
                )
        );
    }
}
