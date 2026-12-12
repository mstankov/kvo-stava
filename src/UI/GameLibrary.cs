using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace KvoStava;

internal static partial class Desktop
{
    static ImageBrush Cover(Title title, bool wide)
    {
        string key = title.ID + (wide ? "w" : "p");
        if (!art.ContainsKey(key))
        {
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
                        b.DecodePixelWidth = 460;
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

    static void Library()
    {
        var panel = Control<System.Windows.Controls.Primitives.UniformGrid>("Tiles");
        panel.Children.Clear();
        string query = Control<TextBox>("Search").Text.Trim();
        ButtonNamed("ClearFilters").Visibility =
            starOnly || recentOnly || query.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Highlight("Stars", starOnly);
        Highlight("Recent", recentOnly);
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
            var inner = new Grid { Height = 158 };
            var cover = Cover(t, true);
            inner.Children.Add(
                new Border
                {
                    Background = cover ?? fallback,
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
                    Margin = new Thickness(1, 103, 34, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                }
            );
            inner.Children.Add(
                new TextBlock
                {
                    Text =
                        t.Preview ? "Launcher only"
                        : t.FileMode ? "Game settings"
                        : "NVIDIA limit",
                    FontSize = 13,
                    Foreground = t.Preview ? Brushes.Wheat : Theme.Brush("Accent"),
                    Margin = new Thickness(1, 124, 0, 0),
                }
            );
            var pick = new Button
            {
                Content = inner,
                Height = 174,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                ToolTip = t.Name + " · View launch options",
                IsEnabled = tracked == null,
            };
            pick.Click += (a, b) =>
                Safe(() =>
                {
                    if (tracked != null)
                        return;
                    RememberGame(t);
                    DismissWelcome();
                    Tab(0);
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
                Margin = new Thickness(0, 0, 4, 36),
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
            System.Windows.Automation.AutomationProperties.SetName(pick, t.Name);
            System.Windows.Automation.AutomationProperties.SetName(
                star,
                star.ToolTip + " · " + t.Name
            );
            box.Children.Add(pick);
            box.Children.Add(star);
            panel.Children.Add(box);
        }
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
