using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace KvoStava;

internal static partial class Desktop
{
    static string AvatarFile => Path.Combine(LocalData.Root, "Mascot.txt");
    static readonly GradientStop tint = new();
    static readonly Color[] accents =
    [
        Color.FromRgb(106, 234, 203),
        Color.FromRgb(175, 153, 255),
        Color.FromRgb(255, 182, 72),
        Color.FromRgb(255, 90, 105),
    ];

    static void Tint(int level)
    {
        var from = tint.Color;
        var to = accents[level];
        tint.BeginAnimation(GradientStop.ColorProperty, null);
        tint.Color = to;
        if (CanAnimate && from.A != 0 && from != to)
            tint.BeginAnimation(
                GradientStop.ColorProperty,
                new ColorAnimation(from, to, TimeSpan.FromMilliseconds(165))
                {
                    FillBehavior = FillBehavior.Stop,
                }
            );
        Control<TextBlock>("Mood").Foreground = new SolidColorBrush(to);
    }

    static int ReadAvatar()
    {
        if (!File.Exists(AvatarFile))
            return 0;
        return Mascot.ThemeIndex(File.ReadAllText(AvatarFile).Trim());
    }

    static void BindAppearance()
    {
        var glow = new RadialGradientBrush
        {
            Center = new Point(.14, 0),
            GradientOrigin = new Point(.14, 0),
            RadiusX = .82,
            RadiusY = 1,
            Opacity = .15,
        };
        glow.GradientStops.Add(tint);
        glow.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
        Control<Border>("Glow").Background = WidgetControl<Border>("WidgetGlow").Background = glow;
        var surface = new LinearGradientBrush
        {
            StartPoint = new Point(0, .3),
            EndPoint = new Point(1, .8),
        };
        foreach (
            var (key, offset) in new[] { ("SelectedFill", 0d), ("Surface", .57), ("Rail", 1d) }
        )
        {
            var stop = new GradientStop { Offset = offset };
            System.Windows.Data.BindingOperations.SetBinding(
                stop,
                GradientStop.ColorProperty,
                new System.Windows.Data.Binding("Color")
                {
                    Source = Theme.Brush(key),
                    Mode = System.Windows.Data.BindingMode.OneWay,
                }
            );
            surface.GradientStops.Add(stop);
        }
        Control<Border>("GameSurface").Background = surface;
        Safe(() => Mascot.Selected = ReadAvatar());
        Theme.Apply(Mascot.Selected, false);
        dashboard.Icon = Mascot.ImageFor(1, 0);
        void Open()
        {
            Show();
            Tab(5);
            if (page == 5)
                Control<UniformGrid>("Characters").BringIntoView();
        }
        Wire("Avatar", Open);
        On("WAvatar", Open);
    }

    static void EnsureAvatars()
    {
        var cards = Control<UniformGrid>("Characters");
        if (cards.Children.Count > 0)
            return;
        for (int i = 0; i < Mascot.Names.Length; i++)
        {
            int set = i;
            var body = new StackPanel();
            var previews = new UniformGrid
            {
                Columns = 2,
                Rows = 2,
                Width = 94,
            };
            for (int mood = 0; mood < 4; mood++)
                previews.Children.Add(
                    new Image
                    {
                        Source = Mascot.Preview(mood, set),
                        Margin = new Thickness(1),
                        ToolTip = Translate(Mascot.States[mood]),
                    }
                );
            body.Children.Add(previews);
            body.Children.Add(
                new TextBlock
                {
                    Text = Mascot.Names[i],
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 5, 0, 0),
                }
            );
            body.Children.Add(
                new TextBlock { FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center }
            );
            var card = new Button
            {
                Content = body,
                Margin = new Thickness(4),
                Height = 154,
                FontSize = 13,
            };
            System.Windows.Automation.AutomationProperties.SetName(card, Mascot.Names[i]);
            card.Click += (_, _) => Safe(() => SelectAvatar(set));
            cards.Children.Add(card);
        }
        MarkAvatar();
    }

    static void SelectAvatar(int set)
    {
        SafeSave.Text(AvatarFile, Mascot.Names[set]);
        Mascot.Selected = set;
        Theme.Apply(set, CanAnimate);
        MarkAvatar();
        ApplyMood(Math.Max(0, previous));
        Notify(Mascot.Names[set] + " saved for dashboard, widget and tray.");
    }

    static void MarkAvatar()
    {
        var cards = Control<UniformGrid>("Characters");
        for (int i = 0; i < cards.Children.Count; i++)
        {
            var card = (Button)cards.Children[i];
            bool active = Mascot.Selected == i;
            card.Background = Theme.Brush(active ? "SelectedFill" : "Surface");
            var label = (TextBlock)((StackPanel)card.Content).Children[2];
            label.Text = active ? L("✓ Selected", "✓ Избран") : L("Select", "Избери");
            System.Windows.Automation.AutomationProperties.SetItemStatus(card, label.Text);
            label.Foreground = active ? Theme.Brush("TextBrush") : Theme.Brush("Muted");
        }
    }
}
