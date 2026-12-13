using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace KvoStava;

internal static partial class Desktop
{
    enum WidgetModule
    {
        Gpu,
        Cpu,
        Vram,
        Ram,
        Battery,
        Disk,
        Network,
        Temperature,
        Power,
        Fan,
        Monitor,
        Context,
    }

    sealed class WidgetModuleOption(WidgetModule id, bool visible)
    {
        public WidgetModule Id { get; } = id;
        public bool Visible { get; set; } = visible;
        public string Label => WidgetModuleLabel(Id);
    }

    static readonly string widgetModulesPath = Path.Combine(LocalData.Root, "WidgetModules.txt");
    static WidgetModuleOption[] widgetModules = DefaultWidgetModules();
    static bool WidgetMetricsHaveDials =>
        widgetModules.Any(m => m.Visible && m.Id <= WidgetModule.Ram);

    static WidgetModuleOption[] DefaultWidgetModules() =>
        Enum.GetValues<WidgetModule>()
            .Select(id => new WidgetModuleOption(
                id,
                id <= WidgetModule.Ram || id >= WidgetModule.Monitor
            ))
            .ToArray();

    static string WidgetModuleLabel(WidgetModule module) =>
        module switch
        {
            WidgetModule.Gpu => L("GPU utilization", "Натоварване на GPU"),
            WidgetModule.Cpu => L("CPU utilization", "Натоварване на CPU"),
            WidgetModule.Vram => L("Free dedicated VRAM", "Свободна видеопамет"),
            WidgetModule.Ram => L("Available RAM", "Налична RAM"),
            WidgetModule.Battery => L("Battery", "Батерия"),
            WidgetModule.Disk => L("Disk activity", "Дискова активност"),
            WidgetModule.Network => L("Network activity", "Мрежова активност"),
            WidgetModule.Temperature => L("GPU temperature", "Температура на GPU"),
            WidgetModule.Power => L("GPU power", "Мощност на GPU"),
            WidgetModule.Fan => L("Slowest GPU fan", "Най-бавен вентилатор на GPU"),
            WidgetModule.Monitor => L(
                "Top apps and load history",
                "Приложения и графика на товара"
            ),
            _ => L("Work or game session", "Работа или игрова сесия"),
        };

    static WidgetModuleOption[] ReadWidgetModules(string[] lines)
    {
        var defaults = DefaultWidgetModules();
        return lines
            .Select(line => line.Split('='))
            .Where(fields => fields.Length == 2 && fields[1] is "0" or "1")
            .Select(fields =>
                defaults.FirstOrDefault(m => m.Id.ToString() == fields[0]) is { } known
                    ? new WidgetModuleOption(known.Id, fields[1] == "1")
                    : null
            )
            .OfType<WidgetModuleOption>()
            .Concat(defaults)
            .DistinctBy(m => m.Id)
            .OrderBy(m => m.Id >= WidgetModule.Monitor)
            .ToArray();
    }

    static string[] WriteWidgetModules(WidgetModuleOption[] modules) =>
        modules.Select(m => $"{m.Id}={(m.Visible ? 1 : 0)}").ToArray();

    static void SaveWidgetModules(WidgetModuleOption[] modules)
    {
        if (!testing)
        {
            string temp = widgetModulesPath + ".tmp";
            File.WriteAllLines(temp, WriteWidgetModules(modules));
            File.Move(temp, widgetModulesPath, true);
        }
        widgetModules = modules;
        ArrangeWidgetModules();
        FitWidgetContentHeight(WidgetView);
        if (enabled)
            Place();
        else
            LayoutHud();
    }

    static void BindWidgetModules()
    {
        if (!testing && File.Exists(widgetModulesPath))
        {
            try
            {
                widgetModules = ReadWidgetModules(File.ReadAllLines(widgetModulesPath));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Log(error.Message);
            }
        }

        foreach (
            var (id, name, label) in new[]
            {
                (WidgetModule.Battery, "WB", L("BATTERY", "БАТЕРИЯ")),
                (WidgetModule.Disk, "WD", L("DISK MiB/s", "ДИСК MiB/s")),
                (WidgetModule.Network, "WN", L("NET MiB/s", "МРЕЖА MiB/s")),
                (WidgetModule.Power, "WPowerW", "GPU W"),
                (WidgetModule.Fan, "WFanRpm", L("FAN RPM", "ВЕНТ. ОБ/МИН")),
                (WidgetModule.Temperature, "WT", L("GPU TEMP °C", "GPU ТЕМП. °C")),
            }
        )
        {
            var value = new TextBlock { Style = (Style)widget.FindResource("MetricValue") };
            widget.RegisterName(name, value);
            var labelBlock = new TextBlock
            {
                Style = (Style)widget.FindResource("MetricLabel"),
                Text = label,
                Foreground = Theme.Brush("Secondary"),
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            var content = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            content.Children.Add(
                new Viewbox { Child = labelBlock, StretchDirection = StretchDirection.DownOnly }
            );
            content.Children.Add(
                new Viewbox { Child = value, StretchDirection = StretchDirection.DownOnly }
            );
            var card = new Border
            {
                Style = (Style)widget.FindResource("MetricCard"),
                Child = content,
            };
            widget.RegisterName("Metric" + (int)id, card);
            widget.RegisterName(name + "Caption", labelBlock);
        }
        ArrangeWidgetModules();
    }

    static void ArrangeWidgetModules()
    {
        var readings = WidgetControl<Grid>("Readings");
        readings.Children.Clear();
        foreach (var module in widgetModules)
        {
            if (module.Id >= WidgetModule.Monitor)
                break;
            var card = WidgetControl<Border>("Metric" + (int)module.Id);
            if (module.Visible)
                readings.Children.Add(card);
        }
    }

    static int WidgetReadingColumns => Math.Max(1, (int)((widget.Width - 18) / 74));

    static void FitWidgetContentHeight(WidgetPresentation view)
    {
        int count = WidgetControl<Grid>("Readings").Children.Count;
        int extraRows = Math.Max(0, (count - 1) / WidgetReadingColumns);
        double minimum = view switch
        {
            WidgetPresentation.Thin => ThinWidgetHeight + 40 * extraRows,
            WidgetPresentation.Compact => CompactWidgetMinimum + 55 * extraRows,
            _ => ExpandedWidgetMinimum + 75 * extraRows,
        };
        if (widget.Height < minimum)
            widget.Height = minimum;
    }

    static void LayoutWidgetModules(WidgetPresentation view)
    {
        var readings = WidgetControl<Grid>("Readings");
        int count = readings.Children.Count;
        int rows = Math.Max(1, (count + WidgetReadingColumns - 1) / WidgetReadingColumns);
        // Share the last line evenly (e.g. 3 + 2 instead of 4 + 1).
        int wide = Math.Max(1, (count + rows - 1) / rows);
        int narrow = Math.Max(1, count / rows);
        int tracks = wide == narrow ? wide : wide * narrow;
        if (readings.ColumnDefinitions.Count != tracks || readings.RowDefinitions.Count != rows)
        {
            readings.RowDefinitions.Clear();
            readings.ColumnDefinitions.Clear();
            for (int i = 0; i < rows; i++)
                readings.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (int i = 0; i < tracks; i++)
                readings.ColumnDefinitions.Add(new ColumnDefinition());
        }
        int index = 0;
        for (int row = 0; row < rows; row++)
        {
            int length = row < count % rows ? wide : narrow;
            for (int col = 0; col < length && index < count; col++)
            {
                var child = readings.Children[index++];
                Grid.SetRow(child, row);
                Grid.SetColumn(child, col * tracks / length);
                Grid.SetColumnSpan(child, tracks / length);
            }
        }
        WidgetVisible("Readings", readings.Children.Count > 0);

        bool expanded = view == WidgetPresentation.Expanded;
        bool showMonitor =
            view != WidgetPresentation.Thin
            && widgetModules.Any(m => m.Id == WidgetModule.Monitor && m.Visible);
        bool showContext =
            expanded && widgetModules.Any(m => m.Id == WidgetModule.Context && m.Visible);
        WidgetVisible("MonitorPanel", showMonitor);
        WidgetVisible("ContextCard", showContext);
        WidgetVisible("Controls", showContext);

        bool contextFirst = widgetModules[^2].Id == WidgetModule.Context && showContext;
        Grid.SetRow(WidgetControl<Border>("ContextCard"), contextFirst ? 3 : 4);
        Grid.SetRow(WidgetControl<Border>("MonitorPanel"), contextFirst ? 4 : 3);
        var body = WidgetControl<Grid>("Body");
        body.RowDefinitions[3].Height = contextFirst
            ? GridLength.Auto
            : new GridLength(1, GridUnitType.Star);
        body.RowDefinitions[4].Height = contextFirst
            ? new GridLength(1, GridUnitType.Star)
            : GridLength.Auto;
    }

    static uint? SlowestFan(CoolingView reading) => reading?.Current?.Fans?.Min(f => f.Rpm);

    static void PaintOptionalWidgetReadings()
    {
        foreach (
            var module in widgetModules.Where(m =>
                m.Visible && m.Id is >= WidgetModule.Battery and < WidgetModule.Monitor
            )
        )
        {
            var battery = data.SystemContext.Battery;
            var (name, value, description) = module.Id switch
            {
                WidgetModule.Power => (
                    "WPowerW",
                    data.GpuPower?.ToString() ?? "—",
                    data.GpuPower is int watts
                        ? L("GPU power", "Мощност на GPU") + $" · {watts} W"
                        : L("GPU power unavailable", "Липсват данни за мощност")
                ),
                WidgetModule.Fan => SlowestFan(FreshCooling()) is uint rpm
                    ? (
                        "WFanRpm",
                        rpm.ToString(),
                        L("Slowest reported GPU fan", "Най-бавен отчетен вентилатор на GPU")
                            + L($" · {rpm} RPM", $" · {rpm} об/мин")
                    )
                    : (
                        "WFanRpm",
                        "—",
                        L("GPU fan speed unavailable", "Липсват данни за оборотите")
                    ),
                WidgetModule.Battery => (
                    "WB",
                    battery?.Percent is int percent ? $"{percent}%" : "—",
                    battery?.Percent is int charge
                        ? L("Battery", "Батерия")
                            + $" {charge}%"
                            + (
                                battery.OnAc is true
                                    ? L(" · Plugged in", " · Включена в мрежата")
                                    : ""
                            )
                        : L("Battery level unavailable", "Нивото на батерията не е налично")
                ),
                WidgetModule.Disk => (
                    "WD",
                    data.SystemContext.DiskMiBPerSecond is double disk ? $"{disk:0.#}" : "—",
                    data.SystemContext.DiskMiBPerSecond is double speed
                        ? L("Disk activity", "Дискова активност") + $" {speed:0.#} MiB/s"
                        : L("Disk activity unavailable", "Дисковата активност не е налична")
                ),
                WidgetModule.Network => (
                    "WN",
                    data.SystemContext.NetworkMiBPerSecond is double net ? $"{net:0.#}" : "—",
                    data.SystemContext.NetworkMiBPerSecond is double link
                        ? L("Busiest network link", "Най-натоварена мрежова връзка")
                            + $" {link:0.#} MiB/s"
                        : L("Network activity unavailable", "Мрежовата активност не е налична")
                ),
                _ => (
                    "WT",
                    data.GpuTemperature is int temperature ? temperature.ToString() : "—",
                    data.GpuTemperature is int sensor
                        ? L("GPU temperature", "Температура на GPU") + $" {sensor} °C"
                        : L("GPU temperature unavailable", "Температурата на GPU не е налична")
                ),
            };
            WidgetReading(name, (int)module.Id, value, description);
        }
    }
}
