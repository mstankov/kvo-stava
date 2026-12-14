using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace KvoStava;

internal static partial class Desktop
{
    static bool? widgetRanksBulgarian;

    static void LocalizeWidgetChrome()
    {
        if (WidgetButton("WidgetMenu").ContextMenu != null)
            BindWidgetMenu();
        if (widget.FindName("WBCaption") != null)
        {
            Write("WBCaption", L("BATTERY", "БАТЕРИЯ"));
            Write("WDCaption", L("DISK MiB/s", "ДИСК MiB/s"));
            Write("WNCaption", L("NET MiB/s", "МРЕЖА MiB/s"));
            Write("WFanRpmCaption", L("FAN RPM", "ВЕНТ. ОБ/МИН"));
            Write("WTCaption", L("GPU TEMP °C", "GPU ТЕМП. °C"));
        }
        widget.Title = L("WHAT NOW · Desktop widget", "WHAT NOW · Уиджет за работния плот");
        widget.Language = System.Windows.Markup.XmlLanguage.GetLanguage(L("en", "bg"));
        SetWidgetButtonLabel("WidgetMenu", L("Widget menu", "Меню на уиджета"));
        SetWidgetButtonLabel("WAvatar", L("Choose mascot", "Избери талисман"));
        SetWidgetButtonLabel("Fold", L("Widget size", "Размер на уиджета"));
        WidgetButton("Cancel").Content = L("Back", "Назад");
        WidgetButton("Full").Content = L("Games", "Игри");
        WidgetControl<Grid>("Grab").ToolTip = L(
            "Drag to move · Double-click to compact or expand",
            "Плъзни за преместване · Двукратно щракване за свиване или разгъване"
        );
        WidgetControl<Thumb>("Grip").ToolTip = L(
            "Drag or press Ctrl+Shift+arrows to resize",
            "Плъзнете или натиснете Ctrl+Shift+стрелки за преоразмеряване"
        );
        AutomationProperties.SetName(
            WidgetControl<ListBox>("Options"),
            L("Brightness options", "Настройки за яркост")
        );
        Write("VramLabel", L("VRAM used", "VRAM заета"));
        Write("RamLabel", L("RAM used", "RAM заета"));
        if (widgetHistory == null)
            Write("TrendLabel", L("Recent load", "Натоварване"));
        AutomationProperties.SetName(
            WidgetControl<Grid>("ChartSurface"),
            L(
                "Recent processor and graphics utilization",
                "Скорошно натоварване на процесора и видеокартата"
            )
        );
    }

    static void SetWidgetButtonLabel(string id, string label)
    {
        var button = WidgetButton(id);
        button.ToolTip = label;
        AutomationProperties.SetName(button, label);
    }

    static void LocalizeWidgetRankTabs()
    {
        var tabs = WidgetControl<UniformGrid>("RankTabs");
        if (tabs.Children.Count < 6)
            return;
        if (widgetRanksBulgarian != bulgarian)
        {
            string[] labels =
            [
                "GPU",
                "CPU",
                "VRAM",
                L("Trend", "Тренд"),
                "RAM",
                L("All", "Всички"),
            ];
            string[] tips =
            [
                L(
                    "Busiest GPU engine across each app’s workers",
                    "Най-натоварен GPU блок за процесите на всяко приложение"
                ),
                L("Share of total CPU capacity", "Дял от общия капацитет на процесора"),
                L("Dedicated memory across adapters", "Собствена видеопамет на адаптерите"),
                L("Last 90 seconds", "Последните 90 секунди"),
                L("RAM working sets", "Работна памет на приложенията"),
                L("Search and sort all processes", "Търсене и сортиране на всички процеси"),
            ];
            for (int i = 0; i < labels.Length; i++)
            {
                var tab = (Button)tabs.Children[i];
                tab.Content = labels[i];
                tab.ToolTip = tips[i];
                AutomationProperties.SetName(tab, i == 5 ? tips[i] : labels[i]);
            }
            widgetRanksBulgarian = bulgarian;
        }
        if (bulgarian)
            for (int i = 0; i < tabs.Children.Count - 1; i++)
                AutomationProperties.SetItemStatus(
                    tabs.Children[i],
                    i == widgetRanks.Index ? "Избрано" : ""
                );
    }

    static string WidgetStateAction(PlayState state, Title title) =>
        L(
            StateAction(state, title),
            state switch
            {
                PlayState.Empty => "Добави игра",
                PlayState.Ready => LauncherOnly(title) ? "Отвори стартера" : "Умно стартиране",
                PlayState.Preparing => "Подготовка…",
                PlayState.Waiting => "Изчакване…",
                PlayState.Playing => "В игра",
                PlayState.Closing => "Предстои възстановяване",
                PlayState.External => "Вече е отворена",
                _ => "Преглед на възстановяването",
            }
        );

    static string WidgetSessionDetails(PlayState state)
    {
        if (!bulgarian)
            return SessionMessage(state);
        return state switch
        {
            PlayState.Recovery => "Отвори „История“, за да възстановиш временните настройки.",
            PlayState.Waiting =>
                $"Изчакване на {tracked.Name} · остават {Math.Max(0, (int)Math.Ceiling((deadline - DateTime.UtcNow).TotalSeconds))} сек. · Отказ в „История“",
            PlayState.Closing =>
                $"Играта е затворена · възстановяване след {Math.Clamp((int)Math.Ceiling((missingSince.AddSeconds(20) - DateTime.UtcNow).TotalSeconds), 0, 20)} сек., ако играта остане затворена.",
            PlayState.Playing =>
                $"{tracked.Name} · лимит {sessionCap} FPS · възстановяване след изход",
            PlayState.External =>
                $"{running.Name} · играта е стартирана отделно. Настройките са запазени.",
            _ => "",
        };
    }

    static string WidgetIssueLabel(IssueInfo issue) =>
        L(
            issue.Short,
            issue.Key switch
            {
                "restore" => "Възстановяване",
                "cooling" => "Охлаждане",
                "RAM" => "Малко RAM",
                "VRAM" => "Малко VRAM",
                "CPU" => "Висок товар на CPU",
                "GPU" => "Висок товар на GPU",
                "incident" => "Скорошен инцидент",
                "display" => "Променен екран",
                _ => "Мониторинг",
            }
        );

    static string WidgetIssueDetail(IssueInfo issue) =>
        L(
            issue.Detail,
            issue.Key switch
            {
                "restore" =>
                    "Възстанови временните настройки от „История“ преди следващото умно стартиране.",
                "cooling" when issue.Severity == 4 =>
                    "GPU отчита спрял вентилатор при висока температура. Спри натоварването и провери охлаждането.",
                "cooling" => "GPU отчита ограничение от температурата. Провери охлаждането.",
                "RAM" or "VRAM" or "CPU" or "GPU" =>
                    "Прегледай кои приложения натоварват системата.",
                "display" =>
                    "Променен е режимът на екрана. Отвори подробностите за повече информация.",
                "incident" => "Прегледай неочакваното рестартиране, отчетено от Windows.",
                _ => "",
            }
        );

    static string WidgetFrameDetail() =>
        L(
            frameLine,
            frameLine switch
            {
                "No frame sample yet" => "Все още няма измерени кадри",
                "Waiting for focused gameplay" => "Изчаква се активен прозорец на играта",
                "Frame sampling off" => "Измерването на кадри е изключено",
                "Frame sampling unavailable on this PC" =>
                    "Измерването на кадри е недостъпно на този компютър",
                "Sampling 10 seconds…" => "Измерване на кадри за 10 секунди…",
                "No usable frames in this sample" => "Измерването не съдържа използваеми кадри",
                _ when frameLine.Contains(" FPS", StringComparison.Ordinal)
                        || frameLine.StartsWith("Timing gaps", StringComparison.Ordinal) =>
                    frameLine
                        .Replace("frames /", "кадъра /", StringComparison.Ordinal)
                        .Replace("1% low", "1% най-ниски", StringComparison.Ordinal)
                        .Replace(
                            "Timing gaps · median interval",
                            "Пропуски в измерването · медианен интервал",
                            StringComparison.Ordinal
                        ),
                _ => "Измерването на кадрите е недостъпно",
            }
        );
}
