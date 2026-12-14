using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace KvoStava;

internal static partial class Desktop
{
    static int lastCoolingAlert;
    static DateTime nextCoolingNotice;

    static CoolingView FreshCooling()
    {
        var view = DiagnosticsLog.Latest;
        return view != null && (DateTimeOffset.Now - view.Current.Time).Duration().TotalSeconds < 15
            ? view
            : null;
    }

    static void CoolingAlert()
    {
        var view = FreshCooling();
        if (view?.Warning == null || view.AlertId == lastCoolingAlert || testing)
            return;
        lastCoolingAlert = view.AlertId;
        Log("Cooling · " + view.Warning);
        if (alerts && DateTime.UtcNow >= nextCoolingNotice)
        {
            nextCoolingNotice = DateTime.UtcNow.AddMinutes(2);
            tray.ShowBalloonTip(
                5000,
                "WHAT NOW · Cooling",
                view.Warning + ". Pause heavy workloads and check cooling.",
                FormsIcon()
            );
        }
    }

    static string CoolingSummary()
    {
        var view = FreshCooling();
        if (view == null)
            return data.GpuTemperature.HasValue
                ? L(
                    "GPU temperature is live. Fan and cooling history are not available yet.",
                    "Температурата на GPU е налична. Все още няма данни за вентилаторите и историята."
                )
                : L("Waiting for cooling data", "Изчакват се данни за охлаждането");
        var fans = view.Current.Fans;
        var line =
            fans.Length == 0
                ? "Fan sensors unavailable"
                : string.Join(
                    "     ",
                    fans.Select(f =>
                        $"Fan {f.Channel}   {f.Rpm?.ToString() ?? "—"} RPM · {f.Policy}"
                    )
                );
        return view.Warning == null
            ? line
            : view.Warning
                + (
                    view.StoppedFan
                        ? ". Pause heavy work and check GPU fans."
                        : ". Check airflow if slowdowns continue."
                )
                + "\n"
                + line;
    }

    static void PaintCooling()
    {
        if (page != 6)
            return;
        var view = FreshCooling();
        Text(
            "CoolState",
            view?.Warning != null ? $"Check cooling · {HealthReading(view)}"
                : view?.Current.Celsius is int t ? $"GPU · {t} °C"
                : data.GpuTemperature is int current ? $"GPU · {current} °C"
                : "Temperature unavailable"
        );
        var status = Control<TextBlock>("CoolState");
        if (view?.Warning != null)
            status.Foreground = Theme.Brush("Advisory");
        else
            status.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        Text(
            "FanChannels",
            view is { Current.Celsius: null, Current.Fans.Length: 0 }
                ? "GPU telemetry unavailable. System memory and Windows events still work."
                : CoolingSummary()
        );
        if (!Control<Expander>("CoolDetails").IsExpanded)
            return;
        bool chartAvailable =
            view?.Current.Celsius != null || view?.Current.Fans.Any(f => f.Rpm.HasValue) == true;
        Control<StackPanel>("LiveGraph").Visibility = chartAvailable
            ? Visibility.Visible
            : Visibility.Collapsed;
        Control<StackPanel>("PowerComparison").Visibility = view?.Current
            is { Celsius: > 0, Watts: > 0, Adapter: not null }
            ? Visibility.Visible
            : Visibility.Collapsed;
        PaintReference(view);
        var tools = data
            .Detail.Processes.Groups.Select(g => g.Name)
            .Where(name =>
                new[]
                {
                    "L-Connect-Service",
                    "L-Connect 3",
                    "FanControl",
                    "iCUE",
                    "NZXT CAM",
                    "GCC",
                }.Contains(name, StringComparer.OrdinalIgnoreCase)
            )
            .Distinct()
            .ToArray();
        Text(
            "FanTools",
            (
                tools.Length > 0
                    ? "Detected utilities · " + string.Join(", ", tools)
                    : "Check your motherboard or controller software."
            ) + " · Read-only guidance"
        );
        var board = BoardSensors.Latest;
        bool live =
            board != null
            && board.Live
            && (DateTimeOffset.Now - board.Time).Duration().TotalSeconds < 30;
        Text(
            "BoardSource",
            board == null ? "Board sensors unavailable"
                : live ? board.Source + " · Live"
                : $"{board.Source} · Snapshot {board.Time:dd MMM yyyy HH:mm} (not live)"
        );
        Text(
            "BoardValues",
            board == null
                ? "Optional live readings from LibreHardwareMonitor or OpenHardwareMonitor."
                : string.Join("   ·   ", board.Values)
        );
        Text(
            "CoolLog",
            DiagnosticsLog.Error != null ? "Log unavailable · " + DiagnosticsLog.Error
                : DiagnosticsLog.Enabled ? "Local logging on · Open sensor logs from the tray menu"
                : "In memory only · Enable logging from the tray menu"
        );
        Control<TextBlock>("CoolEvents").Visibility = chartAvailable
            ? Visibility.Visible
            : Visibility.Collapsed;
        var rows = view?.History ?? [];
        var graph = Control<Grid>("CoolGraph");
        double width = graph.ActualWidth;
        var peak = rows.SelectMany(r => r.Fans).Max(f => f.Rpm);
        double scale = Math.Max(2000, Math.Ceiling((peak ?? 0) / 500d) * 500);
        var temps = new PointCollection();
        var speeds = new PointCollection();
        foreach (var r in rows)
        {
            double x = width * (1 - (view.Current.Time - r.Time).TotalSeconds / 600);
            if (r.Celsius is int c)
                temps.Add(new Point(x, 60 - 58 * Math.Clamp(c / 100d, 0, 1)));
            if (r.Fans.Max(f => f.Rpm) is uint rpm)
                speeds.Add(new Point(x, 60 - 58 * rpm / scale));
        }
        Control<Polyline>("CoolTemp").Points = temps;
        Control<Polyline>("CoolSpeed").Points = speeds;
        string Avg(Func<CoolingReading, int?> selector) =>
            rows.Average(selector)?.ToString("0") ?? "—";
        Text(
            "CoolRange",
            $"Last 10 min · Amber 0–100 °C · Fastest fan 0–{scale:0} RPM\nAverage GPU {Avg(r => r.Celsius)} °C at {Avg(r => r.Watts)} W · Peak {rows.Max(r => r.Celsius)?.ToString() ?? "—"} °C · {peak?.ToString() ?? "—"} RPM"
        );
        Text("CoolBands", CoolingHistory.PowerBands(rows));
        Text(
            "CoolEvents",
            view?.Events.Length > 0
                ? string.Join("\n", view.Events)
                : "No fan transitions or thermal events recorded yet"
        );
    }
}
