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
        if (meter.RamAvailable && meter.Ram < 2)
            return $"{meter.Ram:0.0} GiB RAM free · low";
        if (meter.Adapter?.Integrated == true)
            return L("Shared graphics memory", "Споделена видеопамет");
        if (!meter.VramAvailable)
            return L("VRAM reading unavailable", "Липсват данни за VRAM");
        if (title.Need <= 0)
            return L("VRAM requirement unknown", "Неизвестно изискване за VRAM");
        if (bulgarian)
            return $"{meter.Free:0.0} GiB VRAM · {(meter.Free < title.Need ? "ограничена" : "налична")}";
        string free = $"{meter.Free:0.0} GiB VRAM free";
        return $"{free} · {(meter.Free < title.Need ? "tight" : "room available")}";
    }

    static void RefreshGameTiles()
    {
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
            tile.Readiness.Text = cooling ? "Check cooling" : TileReadiness(title, data);
            tile.Button.IsEnabled = tracked == null;
            tile.Button.Background =
                title == selected ? Theme.Brush("SelectedFill") : Theme.Brush("Surface");
            tile.Button.ToolTip = $"{title.Name} · {GameRequirement(title, data)}";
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
                    FontSize = 15,
                    FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(1, 103, 34, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                }
            );
            var profile = new TextBlock
            {
                FontSize = 13,
                Margin = new Thickness(1, 124, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            var readiness = new TextBlock
            {
                FontSize = 12,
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
                        Text = $"{reading.Fps:0} sampled FPS · {reading.Time.ToLocalTime():MMM d}",
                        FontSize = 12,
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
                ToolTip = fav ? "Remove from favorites" : "Add to favorites",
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
                    SaveUI();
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
        Text(
            "Detected",
            Title.All.Count(t => t.Installed) + " installed · Steam, Epic and known launchers"
        );
        Text(
            "Results",
            panel.Children.Count == 0
                ? (
                    !Title.All.Any(t => t.Installed)
                        ? "No games found. Use Add game to choose a local executable."
                        : "No matches. Clear filters or try another name."
                )
                : panel.Children.Count
                    + (panel.Children.Count == 1 ? " game" : " games")
                    + "   ·   Type to search, then choose a game to see launch options."
        );
    }
}
