using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;

namespace KvoStava;

internal static partial class Desktop
{
    static TextBlock extraCpu,
        extraCommit,
        extraGpu,
        extraGpuSource;

    static void BindExtraMonitor()
    {
        var host = Control<StackPanel>("ExtraMonitor");
        var cards = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
        host.Children.Add(cards);
        host.SizeChanged += (_, _) => cards.Columns = host.ActualWidth < 640 ? 1 : 2;
        var system = ExtraMonitorCard(cards, L("CPU and memory", "CPU и памет"));
        extraCommit = ExtraMonitorText("", prominent: true);
        extraCpu = ExtraMonitorText("");
        system.Children.Add(extraCommit);
        system.Children.Add(extraCpu);
        extraCommit.ToolTip = L(
            "Current system-wide committed virtual memory and its current Windows limit.",
            "Текущо заделена виртуална памет за системата и лимитът на Windows."
        );
        extraCpu.ToolTip = L(
            "The busiest logical processor reported by the Windows Processor counter.",
            "Най-натовареният логически процесор според брояча на Windows."
        );

        var engines = ExtraMonitorCard(cards, L("GPU engines", "GPU блокове"));
        extraGpu = ExtraMonitorText("", prominent: true);
        extraGpuSource = ExtraMonitorText("");
        engines.Children.Add(extraGpu);
        engines.Children.Add(extraGpuSource);
        extraGpu.ToolTip = L(
            "Busiest engine in each category on the named adapter. Separate engine percentages do not add up.",
            "Най-натовареният блок във всяка категория за показания адаптер. Процентите за отделните блокове не се събират."
        );

        var storage = ExtraMonitorCard(cards, L("Disk health", "Състояние на дисковете"));
        var disks = ExtraMonitorText(
            L(
                "Check the health status reported by Windows.",
                "Провери отчетеното от Windows състояние на дисковете."
            )
        );
        var readDisks = ExtraMonitorButton(L("Check disks", "Провери дисковете"));
        bool checkingDisks = false;
        storage.Children.Add(disks);
        storage.Children.Add(readDisks);
        readDisks.Click += async (_, _) =>
        {
            if (checkingDisks)
                return;
            checkingDisks = true;
            AutomationProperties.SetItemStatus(readDisks, L("Checking", "Проверка"));
            SetExtraMonitorStatus(disks, L("Reading disk health…", "Проверка на дисковете…"));
            try
            {
                var result = await WindowsDiskHealth.Read();
                SetExtraMonitorStatus(
                    disks,
                    result.Length == 0
                        ? L(
                            "Windows disk health is unavailable for this account or device.",
                            "Windows не предоставя състоянието на дисковете за този профил или устройство."
                        )
                        : string.Join(
                            "\n",
                            result.Select(row =>
                                $"{row.Name} · "
                                + (
                                    string.IsNullOrWhiteSpace(row.Health)
                                        ? L("Health unavailable", "Няма данни за състоянието")
                                        : LocalizeDiskStatus(row.Health)
                                )
                                + (
                                    string.IsNullOrWhiteSpace(row.Operational)
                                        ? ""
                                        : $" · {string.Join(", ", row.Operational.Split(", ").Select(LocalizeDiskStatus))}"
                                )
                            )
                        )
                            + "\n"
                            + L("Read at ", "Проверено в ")
                            + DateTime.Now.ToString("t")
                );
            }
            finally
            {
                checkingDisks = false;
                AutomationProperties.SetItemStatus(readDisks, "");
            }
        };

        var network = ExtraMonitorCard(cards, L("Network latency", "Мрежово закъснение"));
        var address = new TextBox
        {
            MinHeight = 28,
            MaxLength = 253,
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 3, 0, 1),
        };
        var addressLabel = new Label
        {
            Content = L("H_ost name or IP address", "Име на _хост или IP адрес"),
            Target = address,
            Foreground = Theme.Brush("Muted"),
            Padding = new Thickness(0),
        };
        AutomationProperties.SetLabeledBy(address, addressLabel);
        var resultText = ExtraMonitorText(
            L(
                "Sends five pings to the host you enter.",
                "Изпраща пет заявки за пинг към въведения хост."
            )
        );
        resultText.ToolTip = L(
            "Jitter is the average change in latency between consecutive ping replies.",
            "Вариацията е средната промяна на закъснението между поредни отговори на пинг."
        );
        var send = ExtraMonitorButton(L("Check latency", "Измери закъснението"));
        bool checkingLatency = false;
        network.Children.Add(addressLabel);
        network.Children.Add(address);
        network.Children.Add(resultText);
        network.Children.Add(send);
        async void CheckLatency()
        {
            if (checkingLatency)
                return;
            if (!MonitorLatency.TryNormalize(address.Text, out string hostName))
            {
                SetExtraMonitorStatus(
                    resultText,
                    L("Enter one host name or IP address.", "Въведи едно име на хост или IP адрес.")
                );
                address.Focus();
                return;
            }
            checkingLatency = true;
            AutomationProperties.SetItemStatus(send, L("Checking", "Измерване"));
            address.IsReadOnly = true;
            SetExtraMonitorStatus(resultText, L("Checking latency…", "Измерване…"));
            try
            {
                var result = await MonitorLatency.Sample(hostName);
                SetExtraMonitorStatus(resultText, FormatExtraLatency(result));
            }
            finally
            {
                address.IsReadOnly = false;
                checkingLatency = false;
                AutomationProperties.SetItemStatus(send, "");
            }
        }
        send.Click += (_, _) => CheckLatency();
        address.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                CheckLatency();
            }
        };
        PaintExtraMonitor();
    }

    static string LocalizeDiskStatus(string value) =>
        L(
            value,
            value switch
            {
                "Healthy" or "OK" => "Изправен",
                "Warning" => "Предупреждение",
                "Unhealthy" => "Неизправен",
                "Degraded" => "Влошено състояние",
                "Unknown" => "Неизвестно",
                "Offline" => "Извън линия",
                "In Service" => "В обслужване",
                "Lost Communication" => "Няма връзка",
                "Predictive Failure" => "Прогнозирана повреда",
                _ => value,
            }
        );

    static string FormatExtraLatency(LatencyReading result)
    {
        if (result == null)
            return L("Could not resolve this host.", "Хостът не може да бъде намерен.");
        if (result.Replies == 0)
            return L(
                "No ping replies. The host or network may block ICMP.",
                "Няма отговори на пинг. Хостът или мрежата може да блокира ICMP."
            );
        string jitter = result.JitterMs is double variation
            ? L("jitter", "вариация") + $" {variation:0.#} ms"
            : L("jitter unavailable", "няма данни за вариацията");
        return $"{result.MedianMs:0.#} ms "
            + L("median", "медиана")
            + $" · {jitter}\n{result.Replies}/{result.Sent} "
            + L("replies from", "отговора от")
            + $" {result.Address}";
    }

    static void PaintExtraMonitor()
    {
        if (extraCommit == null)
            return;
        var workload = data.Detail;
        bool fresh = (DateTime.UtcNow - workload.ReadAt).TotalSeconds is >= 0 and <= 15;
        extraCommit.Text =
            fresh && workload.Commit is { } commit
                ? L("Commit", "Заделена памет")
                    + $"  {commit.UsedGiB:0.0} / {commit.LimitGiB:0.0} GiB"
                : L("Memory commit unavailable", "Няма данни за заделената памет");
        extraCpu.Text =
            fresh && workload.PeakProcessor is { } processor
                ? L("Busiest logical processor", "Най-натоварен логически процесор")
                    + $" {processor} · {workload.Peak}%"
                : L("Per-processor load unavailable", "Няма данни за отделните процесори");
        extraGpu.Text =
            fresh && workload.EngineReadings.Length > 0
                ? string.Join(
                    "   ·   ",
                    workload.EngineReadings.Select(reading =>
                        $"{EngineTitle(reading.Kind)} {reading.Percent:0.#}%"
                    )
                )
                : L(
                    "Windows GPU engine readings unavailable",
                    "Няма данни от Windows за GPU блоковете"
                );
        extraGpuSource.Text =
            fresh && workload.EngineReadings.Length > 0
                ? (workload.Adapter?.Name ?? L("Selected adapter", "Избран адаптер")) + " · Windows"
                : "";
    }

    static string EngineTitle(string engine) =>
        engine switch
        {
            "VideoDecode" => L("Video decode", "Видео декодиране"),
            "VideoEncode" => L("Video encode", "Видео кодиране"),
            "VideoProcessing" => L("Video processing", "Видео обработка"),
            "Copy" => L("Copy", "Копиране"),
            "Compute" => L("Compute", "Изчисления"),
            _ => engine,
        };

    static StackPanel ExtraMonitorCard(System.Windows.Controls.Panel cards, string title)
    {
        var body = new StackPanel();
        body.Children.Add(
            new TextBlock
            {
                Text = title,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 5),
            }
        );
        cards.Children.Add(
            new Border
            {
                Padding = new Thickness(12),
                Margin = new Thickness(3),
                CornerRadius = new CornerRadius(10),
                Background = Theme.Brush("Surface"),
                Child = body,
            }
        );
        return body;
    }

    static TextBlock ExtraMonitorText(string text, bool prominent = false) =>
        new()
        {
            Text = text,
            Foreground = prominent ? Theme.Brush("Accent") : Theme.Brush("Muted"),
            FontSize = prominent ? 16 : 14,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 3),
        };

    static Button ExtraMonitorButton(string label) =>
        new()
        {
            Content = label,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 3, 0, 0),
            Padding = new Thickness(8, 0, 8, 0),
        };

    static void SetExtraMonitorStatus(TextBlock element, string status)
    {
        AutomationProperties.SetLiveSetting(element, AutomationLiveSetting.Polite);
        element.Text = status;
        UIElementAutomationPeer
            .FromElement(element)
            ?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
