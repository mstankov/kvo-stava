using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace KvoStava;

internal static partial class Desktop
{
    static int setupStep;
    static string setupGoal;
    static Title setupTitle;
    static bool wantWidget,
        wantStartup,
        wantLogs;
    static bool? startState;

    static void StartSetup()
    {
        Tab(0);
        if (page != 0)
            return;
        setupStep = 0;
        setupTitle = selected;
        setupGoal = null;
        wantWidget = enabled;
        startState = null;
        Safe(() => startState = Startup());
        wantStartup = startState == true;
        wantLogs = DiagnosticsLog.Enabled;
        Control<StackPanel>("Play").Visibility = Visibility.Collapsed;
        Control<StackPanel>("SetupPage").Visibility = Visibility.Visible;
        SetPageContext(-1);
        Text("Heading", L("Guided setup", "Настройване"));
        DrawSetup();
    }

    static void DrawSetup()
    {
        var body = Control<StackPanel>("SetupBody");
        body.Children.Clear();
        void Line(string message)
        {
            body.Children.Add(
                new TextBlock
                {
                    Text = message,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 5, 0, 9),
                    FontSize = 15,
                }
            );
        }
        void Choice(string label, bool value, Action<bool> update)
        {
            var box = new CheckBox
            {
                Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap },
                IsChecked = value,
                Margin = new Thickness(0, 8, 0, 8),
                Foreground = Theme.Brush("Accent"),
            };
            System.Windows.Automation.AutomationProperties.SetName(box, label);
            box.Click += (_, _) => update(box.IsChecked == true);
            body.Children.Add(box);
        }
        var games = Title.All.Count(t => t.Installed);
        var progress = Control<System.Windows.Controls.Primitives.UniformGrid>("ProgressSteps");
        for (int i = 0; i < progress.Children.Count; i++)
            ((Border)progress.Children[i]).Background = Theme.Brush(
                i <= setupStep ? "Accent" : "ControlFill"
            );
        Text("StepLabel", L("SETUP", "НАСТРОЙКИ") + $"    {setupStep + 1} / 4");
        Text(
            "StepTitle",
            new[]
            {
                L("Your PC", "Вашият компютър"),
                L("Choose a goal", "Изберете цел"),
                L("Optional features", "Допълнителни функции"),
                L("Review your choices", "Проверете избора си"),
            }[setupStep]
        );
        ButtonNamed("StepBack").IsEnabled = setupStep != 0;
        ButtonNamed("StepNext").Content =
            setupStep == 3 ? L("Apply choices", "Приложи") : L("Continue", "Напред");
        switch (setupStep)
        {
            case 0:
                Text(
                    "StepHint",
                    L(
                        "KVO STAVA can monitor your system without changing any game or display settings.",
                        "KVO STAVA следи натоварването, без да променя настройките на игрите или екраните."
                    )
                );
                Line(
                    L(
                        $"{Environment.ProcessorCount} logical processors",
                        $"{Environment.ProcessorCount} логически процесора"
                    )
                        + "  ·  "
                        + (
                            data.RamAvailable
                                ? $"{data.TotalRam:0.#} GiB RAM"
                                : L("RAM unavailable", "Няма данни за RAM")
                        )
                );
                Line(SetupHardware(data));
                var screens = DisplayInventory.Connected().Count;
                Line(
                    L(
                        $"{games} linked games    ·    {screens} displays",
                        $"Игри: {games}    ·    Екрани: {screens}"
                    )
                );
                Line(
                    L(
                        "Missing counters stay blank. Additional sensors may need a compatible driver or provider.",
                        "Липсващите данни остават празни. Някои сензори изискват съвместим драйвер."
                    )
                );
                break;
            case 1:
                bool eligible =
                    setupTitle.Installed
                    && !LauncherOnly(setupTitle)
                    && CurrentState == PlayState.Ready;
                Text(
                    "StepHint",
                    eligible
                        ? L(
                            $"For {setupTitle.Name}. You can change this later in its game profile.",
                            $"За {setupTitle.Name}. Може да промените целта в профила на играта."
                        )
                        : L(
                            "You can choose a supported game and set a goal in Games when no session is running.",
                            "Когато няма активна сесия, изберете поддържана игра и цел от „Игри“."
                        )
                );
                if (!eligible)
                {
                    setupGoal = null;
                    Line(
                        L(
                            "Your existing game settings will stay unchanged.",
                            "Настройките на игрите ви ще се запазят."
                        )
                    );
                    break;
                }
                var choices = new (string Key, string Text)[]
                {
                    (null, L("Keep my current profile", "Запази текущия профил")),
                    (
                        "Auto",
                        L(
                            "Automatic · adapt the launch cap to current load",
                            "Автоматично · според текущото натоварване"
                        )
                    ),
                    (
                        "Picture",
                        L(
                            "Best picture · prioritize resolution",
                            "Качество · приоритет на резолюцията"
                        )
                    ),
                    ("Fast", L("Competitive · high refresh", "Висока честота на опресняване")),
                    (
                        "Balanced",
                        L("Balanced · moderate load", "Стабилни кадри · умерено натоварване")
                    ),
                    (
                        "Work",
                        L(
                            "Multitasking · reserve resources for work",
                            "Многозадачност · резерв за работа"
                        )
                    ),
                    ("Quiet", L("Quiet · reduce power demand", "Тих режим · по-ниска консумация")),
                };
                foreach (var option in choices)
                {
                    var radio = new RadioButton
                    {
                        Content = option.Text,
                        GroupName = "Goal",
                        Foreground = Theme.Brush("Accent"),
                        IsChecked = setupGoal == option.Key,
                        Margin = new Thickness(0, 6, 0, 6),
                    };
                    System.Windows.Automation.AutomationProperties.SetName(radio, option.Text);
                    radio.Checked += (_, _) => setupGoal = option.Key;
                    body.Children.Add(radio);
                }
                break;
            case 2:
                Text(
                    "StepHint",
                    L(
                        "Only selected features will change when you finish.",
                        "При завършване ще се променят само избраните функции."
                    )
                );
                Choice(L("Show the desktop widget", "Покажи уиджета"), wantWidget, v =>
                    wantWidget = v
                );
                if (startState.HasValue)
                    Choice(
                        L(
                            "Start KVO STAVA at Windows sign-in",
                            "Стартирай KVO STAVA при вход в Windows"
                        ),
                        wantStartup,
                        v => wantStartup = v
                    );
                else
                    Line(
                        L(
                            "Sign-in settings unavailable.",
                            "Настройките за стартиране не са достъпни."
                        )
                    );
                Choice(
                    L(
                        "Keep local sensor logs with game and busy app names · about 8 MiB",
                        "Записвай локално данни от сензорите и имена на игри и приложения · около 8 MiB"
                    ),
                    wantLogs,
                    v => wantLogs = v
                );
                Line(
                    L(
                        "Use Review apps to protect work. Display management and frame sampling require individual setup in Displays and Games.",
                        "Защитете работата си от „Приложения“. Настройте яркостта в „Екрани“ и измерването на кадри в „Игри“."
                    )
                );
                var protect = new Button
                {
                    Content = L("Review apps and protection", "Приложения и защита"),
                    HorizontalAlignment = HorizontalAlignment.Left,
                };
                protect.Click += (_, _) => Safe(() => OpenReview(dashboard));
                body.Children.Add(protect);
                break;
            default:
                Text(
                    "StepHint",
                    L(
                        "You can revisit these choices in Settings.",
                        "Можете да промените избора си в „Настройки“."
                    )
                );
                Line(
                    setupGoal == null
                        ? L("Game profiles unchanged", "Профилите остават без промяна")
                        : L(
                            $"{setupTitle.Name} · {Policy.Name(Enum.Parse<GameIntent>(setupGoal))} profile",
                            $"{setupTitle.Name} · профил „{Translate(Policy.Name(Enum.Parse<GameIntent>(setupGoal)))}“"
                        )
                );
                Line(
                    bulgarian
                        ? $"Уиджет {(wantWidget ? "вкл." : "изкл.")}    ·    Записи {(wantLogs ? "вкл." : "изкл.")}"
                        : $"Widget {(wantWidget ? "on" : "off")}    ·    Local logs {(wantLogs ? "on" : "off")}"
                );
                if (startState.HasValue)
                    Line(
                        wantStartup
                            ? L("Starts at sign-in", "Стартира при вход")
                            : L("Manual startup", "Ръчно стартиране")
                    );
                Line(
                    L(
                        "Display management and frame sampling stay as configured. No game will launch.",
                        "Настройките за екрани и измерване на кадри се запазват. Няма да се стартира игра."
                    )
                );
                break;
        }
        Control<ScrollViewer>("Scroll").ScrollToTop();
        EnterPage(body);
    }

    static string SetupHardware(Meter meter)
    {
        if (!bulgarian)
            return HardwareSummary.Describe(meter);
        var readings = new List<string>
        {
            meter.Adapter?.Name ?? "Графичният адаптер е недостъпен",
            meter.Valid ? $"Натоварване на GPU {meter.GPU}%" : "Няма данни за натоварването на GPU",
            meter.Adapter?.Integrated == true ? "Споделена системна памет"
            : meter.VramAvailable ? $"{meter.Free:0.0} GiB свободна видеопамет"
            : "Няма данни за свободната видеопамет",
        };
        if (meter.Adapter?.DriverVersion is { } driver)
            readings.Add($"Драйвер {driver}");
        if (meter.GpuTemperature is int temperature)
            readings.Add($"{temperature} °C");
        if (meter.GpuPower is int power)
            readings.Add($"{power} W");
        return string.Join(" · ", readings);
    }

    static void NextStep()
    {
        if (setupStep < 3)
        {
            setupStep++;
            DrawSetup();
            return;
        }
        if (testing)
        {
            Tab(0);
            return;
        }
        var errors = new List<string>();
        void Apply(string label, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                errors.Add(label);
                Log(label + " · " + e.Message);
            }
        }
        if (setupGoal != null)
            Apply(Translate("Game profile"), () =>
            {
                if (
                    selected != setupTitle
                    || CurrentState != PlayState.Ready
                    || LauncherOnly(selected)
                )
                    throw new IOException("Game selection or session changed.");
                ApplyIntent(setupGoal);
            });
        if (startState.HasValue && wantStartup != startState)
            Apply(L("Sign-in", "Стартиране при вход"), () =>
            {
                if (Startup() != wantStartup)
                    Toggle();
            });
        if (wantLogs != DiagnosticsLog.Enabled)
            Apply(Translate("Sensor history"), () => DiagnosticsLog.Enable(wantLogs));
        if (wantWidget != enabled)
            Apply(L("Widget", "Джаджа"), () =>
            {
                if (wantWidget)
                    OpenWidget();
                else
                    HideWidget();
            });
        if (errors.Count > 0)
        {
            var failed = string.Join(", ", errors);
            Notify(
                L(
                    $"Could not apply {failed}. Review History and retry.",
                    $"Неуспешно прилагане на следните настройки: {failed}. Проверете „История“ и опитайте отново."
                )
            );
            return;
        }
        DismissWelcome();
        Tab(0);
        Notify(
            L(
                "Setup saved. Select a game to review its launch options.",
                "Настройките са запазени. Изберете игра, за да прегледате опциите."
            )
        );
    }
}
