using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace KvoStava;

// All surfaces use display order GPU, CPU, VRAM, RAM. Never use LoadReview's order
// or a widget position to identify a reading.
internal readonly record struct MeterReading(
    int Index,
    double? Used,
    double Total,
    int DelaySeconds = 0
)
{
    internal static MeterReading Create(int index, double? value, double total = 100)
    {
        if (
            !double.IsFinite(total)
            || total <= 0
            || value is not double v
            || !double.IsFinite(v)
            || v < 0
            || v > total
        )
            return new(index, null, 0);
        return new(index, index < 2 ? v : total - v, total);
    }

    internal static MeterReading From(Meter sample, int index) =>
        index switch
        {
            0 => Create(index, sample.Valid ? sample.GPU : null),
            1 => Create(index, sample.CpuAvailable ? sample.CPU : null),
            2 => Create(index, sample.Free, sample.Capacity),
            3 => Create(index, sample.Ram, sample.TotalRam),
            _ => throw new ArgumentOutOfRangeException(nameof(index)),
        };

    internal static MeterReading From(ReviewMeasurement sample, int index) =>
        index switch
        {
            0 => Create(index, sample?.Gpu),
            1 => Create(index, sample?.Cpu),
            2 => Create(index, sample?.Vram, sample?.VramTotal ?? 0),
            3 => Create(index, sample?.Ram, sample?.RamTotal ?? 0),
            _ => throw new ArgumentOutOfRangeException(nameof(index)),
        };

    internal MeterReading AtAge(double age) =>
        age switch
        {
            < 0 or >= 12 => new(Index, null, 0),
            >= 6 when Used.HasValue => this with { DelaySeconds = (int)age },
            _ => this,
        };

    internal string Name =>
        Index switch
        {
            0 => "GPU",
            1 => "CPU",
            2 => "VRAM",
            _ => "RAM",
        };
    internal double Fraction => Used.HasValue ? Used.Value / Total : -1;
    internal string UsedText => Used?.ToString(Index < 2 ? "0" : "0.0") ?? "—";
    internal string ValueText =>
        (DelaySeconds > 0 ? "≈" : "")
        + UsedText
        + (
            Used == null ? ""
            : Index < 2 ? "%"
            : " GiB"
        );
    internal string DelayLabel =>
        Desktop.L($"Delayed · {DelaySeconds} s old", $"Забавено · преди {DelaySeconds} с");
    internal string Remaining =>
        Used == null ? Desktop.L("Unavailable", "Няма данни")
        : Index < 2 ? Desktop.L("Utilization", "Натоварване")
        : Desktop.L($"{Total - Used:0.0} GiB available", $"{Total - Used:0.0} GiB налични");
    internal string Description =>
        DelaySeconds > 0 ? (this with { DelaySeconds = 0 }).Description + " · " + DelayLabel
        : Used == null ? Name + Desktop.L(" unavailable", " без данни")
        : Index < 2 ? $"{Name} {ValueText}"
        : Desktop.L(
            $"{Name} {UsedText} of {Total:0.#} GiB used",
            $"{Name} {UsedText} от {Total:0.#} GiB заети"
        )
            + " · "
            + Remaining;
}

internal static partial class Desktop
{
    static MeterStrip homeMeters,
        monitorMeters,
        healthMeters;
    static readonly ScaleTransform[] levelBars = new ScaleTransform[4];

    internal static Brush ResourceBrush(int index) =>
        Theme.Brush(
            index switch
            {
                0 => "Gpu",
                1 => "Cpu",
                2 => "Vram",
                3 => "Ram",
                _ => throw new ArgumentOutOfRangeException(nameof(index)),
            }
        );

    // Recommendations smooth four samples. Labels and game fit always describe the current reading.
    static Meter CurrentReading => testing || samples.Count == 0 ? data : samples.Last();

    static MeterReading ReadMeter(int i)
    {
        var current = CurrentReading;
        var reading = MeterReading.From(current, i);
        if (testing)
            return reading;
        var source = i switch
        {
            0 => current.GpuSource,
            2 => current.VramSource,
            _ => null,
        };
        var stamp = source == "Windows" ? current.Detail.ReadAt : lastSample;
        return reading.AtAge((DateTime.UtcNow - stamp).TotalSeconds);
    }

    static Border Track(int i, out ScaleTransform transform)
    {
        transform = new ScaleTransform(0, 1);
        return new Border
        {
            Background = Theme.Brush("TrackBrush"),
            CornerRadius = new CornerRadius(4),
            Height = 6,
            IsHitTestVisible = false,
            Child = new Border
            {
                Background = ResourceBrush(i),
                CornerRadius = new CornerRadius(4),
                RenderTransform = transform,
            },
        };
    }

    static void SetLevel(ScaleTransform bar, double fraction)
    {
        double target = double.IsFinite(fraction) ? Math.Clamp(fraction, 0, 1) : 0;
        var previous = bar.ScaleX;
        if (previous == target)
            return;
        bar.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        bar.ScaleX = target;
        if (CanAnimate && fraction >= 0)
            bar.BeginAnimation(ScaleTransform.ScaleXProperty, Ease(previous, target, 150));
    }

    static void UpdateLevel(int index, double fraction) => SetLevel(levelBars[index], fraction);

    static void BindReadings()
    {
        var host = Control<ContentControl>("HomeReadings");
        var home = new UniformGrid { Columns = 4 };
        host.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        host.Content = new Border
        {
            Background = Theme.Brush("Surface"),
            Padding = new Thickness(3, 10, 3, 10),
            CornerRadius = new CornerRadius(14),
            Child = home,
        };
        homeMeters = new MeterStrip(home);
        monitorMeters = new MeterStrip(Control<UniformGrid>("MonitorValues"));
        healthMeters = new MeterStrip(Control<UniformGrid>("HealthValues"));
        for (int i = 0; i < 4; i++)
        {
            var card = WidgetControl<Border>("Metric" + i);
            var contents = card.Child;
            card.Child = null;
            var grid = new Grid();
            grid.Children.Add(contents);
            var track = Track(i, out levelBars[i]);
            track.Height = 4;
            track.Margin = new Thickness(5, 0, 5, -3);
            track.VerticalAlignment = VerticalAlignment.Bottom;
            grid.Children.Add(track);
            card.Child = grid;
        }
    }

    static void PaintReadings()
    {
        var strip = page switch
        {
            0 => homeMeters,
            6 => healthMeters,
            7 => monitorMeters,
            _ => null,
        };
        strip?.Paint();
    }

    internal sealed class MeterStrip
    {
        readonly TextBlock[] values = new TextBlock[4],
            notes = new TextBlock[4],
            units = new TextBlock[4];
        readonly ScaleTransform[] bars = new ScaleTransform[4];
        readonly FrameworkElement[] tiles = new FrameworkElement[4];
        readonly LoadReview source;
        readonly UniformGrid grid;

        static TextBlock Label(double size, Brush color, bool bold = false) =>
            new()
            {
                FontSize = size,
                Foreground = color,
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Bottom,
            };

        internal MeterStrip(UniformGrid host, LoadReview load = null)
        {
            grid = host;
            grid.Children.Clear();
            source = load;
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                var panel = new StackPanel();
                var label = Label(14, ResourceBrush(i), true);
                label.Text = new MeterReading(i, null, 0).Name;
                panel.Children.Add(label);
                var number = new WrapPanel { Margin = new Thickness(0, 0, 0, 5) };
                values[i] = Label(26, Theme.Brush("TextBrush"), true);
                units[i] = Label(14, Theme.Brush("TextBrush"));
                units[i].Margin = new Thickness(2, 0, 0, 3);
                number.Children.Add(values[i]);
                number.Children.Add(units[i]);
                panel.Children.Add(number);
                panel.Children.Add(Track(i, out bars[i]));
                notes[i] = Label(13, Theme.Brush("TextBrush"));
                notes[i].Margin = new Thickness(0, 5, 0, 0);
                panel.Children.Add(notes[i]);
                var frame = new Border
                {
                    Child = panel,
                    Padding = new Thickness(8, 3, 8, 3),
                    Background = Theme.Brush("Surface"),
                };
                if (load == null)
                {
                    var button = new Button
                    {
                        Content = frame,
                        Background = Brushes.Transparent,
                        Padding = new Thickness(0),
                        HorizontalContentAlignment = HorizontalAlignment.Stretch,
                        VerticalContentAlignment = VerticalAlignment.Stretch,
                        Style = null,
                        BorderThickness = new Thickness(0),
                    };
                    button.Click += (_, _) => SelectMetric(index);
                    tiles[i] = button;
                }
                else
                    tiles[i] = frame;
                grid.Children.Add(tiles[i]);
            }
            grid.SizeChanged += (_, _) => Fit();
            Fit();
        }

        void Fit()
        {
            bool wrap = grid.ActualWidth is > 0 and < 480;
            grid.Rows = 0;
            grid.Columns = wrap ? 2 : 4;
            double width = grid.ActualWidth / grid.Columns;
            for (int i = 0; i < 4; i++)
            {
                values[i].FontSize =
                    width >= 210 ? 34
                    : width >= 170 ? 28
                    : 24;
                units[i].FontSize = width >= 170 ? 15 : 13;
            }
        }

        internal void Paint()
        {
            bool fresh = source == null || source.MeterFresh(DateTime.UtcNow);
            for (int i = 0; i < 4; i++)
            {
                var reading =
                    source == null || (fresh && ReferenceEquals(source, review))
                        ? ReadMeter(i)
                        : MeterReading.From(fresh ? source.LatestReading : null, i);
                var resource = (source ?? review).Resources[i ^ 1];
                var state = resource.Active && fresh && reading.Used.HasValue;
                string detail = reading.Remaining;
                if (!fresh)
                    detail = L("Sampling…", "Измерване…");
                else if (
                    i == 0
                    && source == null
                    && reading.Used != null
                    && (
                        FreshCooling() != null
                        || data.GpuTemperature != null
                        || data.GpuPower != null
                    )
                )
                    detail = HealthReading(FreshCooling());
                else if (i == 1 && source == null && reading.Used != null)
                    detail = L(
                        $"{(testing ? 16 : Environment.ProcessorCount)} threads",
                        $"{(testing ? 16 : Environment.ProcessorCount)} нишки"
                    );
                if (state)
                    detail =
                        (i < 2 && source != null ? "" : detail + " · ")
                        + resource.State.Replace(
                            "High",
                            L("High", "Високо"),
                            StringComparison.Ordinal
                        );
                if (reading.DelaySeconds > 0)
                    detail = reading.DelayLabel;
                values[i].Text = reading.UsedText;
                units[i].Text =
                    reading.Used == null ? ""
                    : i < 2 ? "%"
                    : $"/ {reading.Total:0.#} GiB";
                notes[i].Text = detail;
                notes[i].Foreground =
                    state || reading.DelaySeconds > 0
                        ? Theme.Brush("Advisory")
                        : Theme.Brush("TextBrush");
                SetLevel(bars[i], reading.Fraction);
                var description =
                    reading.Description + (reading.Remaining == detail ? "" : " · " + detail);
                tiles[i].ToolTip = description;
                AutomationProperties.SetName(tiles[i], description);
            }
        }
    }
}
