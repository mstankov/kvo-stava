using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace KvoStava;

// One drawing per instrument. A short animation runs only when a new reading arrives.
internal sealed class LoadDial : FrameworkElement
{
    static readonly DependencyProperty FractionProperty = DependencyProperty.Register(
        "Fraction",
        typeof(double),
        typeof(LoadDial),
        new FrameworkPropertyMetadata(-1d, FrameworkPropertyMetadataOptions.AffectsRender)
    );
    static readonly string[] glyphs =
    [
        "M11,13 H29 V25 H11 Z M14,25 V28 H24 M11,11 V27 M26,17 V21 M23,17 V21 M20,19 A3,3 0 1 0 14,19 A3,3 0 1 0 20,19",
        "M13,13 H27 V27 H13 Z M17,17 H23 V23 H17 Z M16,10 V13 M20,10 V13 M24,10 V13 M16,27 V30 M20,27 V30 M24,27 V30 M10,16 H13 M10,20 H13 M10,24 H13 M27,16 H30 M27,20 H30 M27,24 H30",
        "M11,15 H29 V25 H11 Z M14,18 V22 M18,18 V22 M22,18 V22 M26,18 V22 M14,25 V28 M18,25 V28 M22,25 V28 M26,25 V28",
        "M11,16 L20,11 L29,16 L20,21 Z M11,20 L20,25 L29,20 M11,24 L20,29 L29,24",
    ];
    readonly Geometry icon;
    readonly Brush ink;
    static readonly Pen track = Stroke(new SolidColorBrush(Color.FromArgb(65, 169, 186, 215)), 3.6);

    static Pen Stroke(Brush ink, double width) =>
        new(ink, width)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round,
        };

    public LoadDial(int kind, Brush color)
    {
        icon = Geometry.Parse(glyphs[kind]);
        icon.Freeze();
        ink = color;
    }

    public void Set(double fraction, bool animate)
    {
        double next = double.IsFinite(fraction) && fraction >= 0 ? Math.Min(1, fraction) : -1;
        double old = (double)GetValue(FractionProperty);
        if (next == old)
            return;
        BeginAnimation(FractionProperty, null);
        SetValue(FractionProperty, next);
        if (animate && old >= 0 && next >= 0)
            BeginAnimation(
                FractionProperty,
                new DoubleAnimation(old, next, TimeSpan.FromMilliseconds(320))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
                    FillBehavior = FillBehavior.Stop,
                }
            );
    }

    static Point Tip(double value)
    {
        double angle = (135 + 270 * value) * Math.PI / 180;
        return new Point(20 + 17.6 * Math.Cos(angle), 20 + 17.6 * Math.Sin(angle));
    }

    static Geometry Arc(double fraction)
    {
        var path = new StreamGeometry();
        using (var ctx = path.Open())
        {
            ctx.BeginFigure(Tip(0), false, false);
            ctx.ArcTo(
                Tip(fraction),
                new Size(17.6, 17.6),
                0,
                fraction > 2d / 3,
                SweepDirection.Clockwise,
                true,
                false
            );
        }
        path.Freeze();
        return path;
    }

    static readonly Geometry rim = Arc(1);

    protected override void OnRender(DrawingContext dc)
    {
        double value = (double)GetValue(FractionProperty);
        dc.PushTransform(new ScaleTransform(ActualWidth / 40, ActualHeight / 40));
        dc.DrawGeometry(null, track, rim);
        if (value > 0)
        {
            dc.DrawGeometry(null, Stroke(ink, 3.6), Arc(value));
            dc.DrawEllipse(Brushes.White, Stroke(ink, 1), Tip(value), 1.85, 1.85);
        }
        dc.DrawGeometry(null, Stroke(value < 0 ? Brushes.Gray : ink, 1.65), icon);
        dc.Pop();
    }
}

internal static partial class Desktop
{
    static readonly LoadDial[] overviewDials = new LoadDial[4],
        smallDials = new LoadDial[4];

    static readonly ScaleTransform[] levelBars = new ScaleTransform[4];

    static void BindLevelBar(int i, Brush color)
    {
        var card = WidgetControl<Border>("Metric" + i);
        var readings = card.Child;
        card.Child = null;
        var grid = new Grid();
        grid.Children.Add(readings);
        levelBars[i] = new ScaleTransform(0, 1);
        var bar = new Border
        {
            Background = color,
            CornerRadius = new CornerRadius(1),
            RenderTransform = levelBars[i],
        };
        grid.Children.Add(
            new Border
            {
                Height = 2,
                Margin = new Thickness(5, 0, 5, -2),
                VerticalAlignment = VerticalAlignment.Bottom,
                Background = Theme.Brush("ControlFill"),
                IsHitTestVisible = false,
                Child = bar,
            }
        );
        card.Child = grid;
    }

    static void UpdateLevel(int index, double fraction)
    {
        var bar = levelBars[index];
        double target = double.IsFinite(fraction) ? Math.Clamp(fraction, 0, 1) : 0;
        var previous = bar.ScaleX;
        if (previous == target)
            return;
        bar.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        bar.ScaleX = target;
        if (CanAnimate && fraction >= 0)
            bar.BeginAnimation(ScaleTransform.ScaleXProperty, Ease(previous, target, 260));
    }

    static void BindDials()
    {
        Brush[] colors =
        [
            Theme.Brush("Accent"),
            Theme.Brush("Secondary"),
            Brushes.Wheat,
            Brushes.LightSkyBlue,
        ];
        for (int i = 0; i < 4; i++)
        {
            BindLevelBar(i, colors[i]);
            Control<Border>("Dial" + i).Child = overviewDials[i] = new LoadDial(i, colors[i]);
            WidgetControl<Border>("SmallDial" + i).Child = smallDials[i] = new LoadDial(
                i,
                colors[i]
            );
        }
    }

    static void PaintDials(LoadDial[] dials)
    {
        if (dials[0] == null)
            return;
        bool animate = CanAnimate;
        dials[0].Set(data.Valid ? data.GPU / 100d : -1, animate);
        dials[1].Set(data.CpuAvailable ? data.CPU / 100d : -1, animate);
        dials[2].Set(data.VramAvailable ? data.Free / data.Capacity : -1, animate);
        dials[2].ToolTip = data.VramAvailable
            ? $"{data.Free:0.0} of {data.Capacity:0.0} GiB free"
            : "Video memory unavailable";
        dials[3].Set(data.TotalRam > 0 ? data.Ram / data.TotalRam : -1, animate);
        dials[3].ToolTip =
            data.TotalRam > 0
                ? $"{data.Ram:0.0} of {data.TotalRam:0.0} GiB free"
                : "Memory unavailable";
    }
}
