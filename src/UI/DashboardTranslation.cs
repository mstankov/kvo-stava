using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace KvoStava;

internal static partial class Desktop
{
    static readonly Dictionary<string, string> dashboardBulgarian = new(StringComparer.Ordinal)
    {
        ["Widgets"] = "Уиджети",
        ["Refresh to check for Windows events."] = "Опреснете за събития в Windows.",
        ["Preferences save immediately. Editors with an Apply button keep a draft."] =
            "Промените се записват веднага, освен когато има бутон за прилагане.",
        ["Language"] = "Език",
        ["Local history can include game and app names. Frame sampling is enabled per game."] =
            "Локалната история може да съдържа имена на игри и приложения. Кадрите се измерват за всяка игра поотделно.",
        ["Monitoring and recording"] = "Наблюдение и записи",
        ["Startup and memory"] = "Стартиране и памет",
        ["Appearance and language"] = "Изглед и език",
        ["About and help"] = "Информация и помощ",
        ["First session"] = "Първа сесия",
        ["Second session"] = "Втора сесия",
        ["Sessions"] = "Сесии",
        ["Hardware details"] = "Хардуерни данни",
        ["Morning"] = "Сутрин",
        ["Afternoon"] = "Следобед",
        ["Evening"] = "Вечер",
        ["Night"] = "Нощ",
        ["Read only"] = "Само четене",
        ["White unavailable"] = "Няма данни за бялото",
        ["DDC unavailable"] = "DDC недостъпен",
        ["Save reference"] = "Запази база",
        ["Unmanaged"] = "Без управление",
        ["Historical trends"] = "Тенденции",
        ["Incident timeline"] = "Хронология на събитията",
        ["_Refresh"] = "_Опресни",
        ["_Close"] = "_Затвори",
        ["Earlier sensor readings"] = "По-ранни данни от сензори",
        ["Reading daily sensor summaries…"] = "Четене на дневни обобщения…",
        [
            "Windows events from the last seven days. An unexpected restart is recorded at the next boot. These events and readings do not establish cause."
        ] =
            "Събития на Windows от последните седем дни. Неочакван рестарт се записва при следващо зареждане. Данните не установяват причината.",
        [
            "Past seven complete UTC days compared with the previous seven. Each sampled day has equal weight. GPU comparisons match driver and power range."
        ] =
            "Сравнение на последните седем пълни дни по UTC с предходните седем. Дните имат еднаква тежест. За GPU се сравняват еднакви драйвери и мощност.",
        ["Waiting for at least two sampled days with 20 readings each in both weeks."] =
            "Нужни са поне два дни с по 20 измервания във всяка седмица.",
        ["No comparable weeks in local history. Enable local sensor logging to start a baseline."] =
            "Няма сравними седмици. Включете локалната история на сензорите за база.",
        ["Export records (Ctrl+E)"] = "Експорт на записи (Ctrl+E)",
        ["WHAT NOW · Processes"] = "WHAT NOW · Процеси",
        ["Running processes"] = "Активни процеси",
        ["Pause updates"] = "Пауза",
        ["Resume updates"] = "Продължи",
        ["Search name or PID"] = "Име или PID",
        [
            "GPU shows the busiest engine. RAM is the working set. A dash means no reading. Esc closes this window."
        ] =
            "GPU показва най-натоварения блок, RAM — работния набор. Тире означава липса на данни. Esc затваря прозореца.",
        ["WHAT NOW · Review load"] = "WHAT NOW · Натоварване",
        ["App protection"] = "Защита",
        ["All processes"] = "Всички процеси",
        ["Refresh list"] = "Опресни",
        ["Recent app use shows where to look. Shared memory can overlap."] =
            "Споделената памет може да бъде отчетена повече от веднъж.",
        ["WHAT NOW · App protection"] = "WHAT NOW · Защита",
        ["Review can show protected apps' resource use. It skips close requests for them."] =
            "Защитените приложения се показват в списъка без опция за затваряне.",
        ["One executable name per line"] = "По едно име на програма на ред",
        ["Protected executable names"] = "Имена на защитените програми",
        ["Save"] = "Запази",
        ["Cancel"] = "Отказ",
        ["Restore defaults"] = "Върни началните",
        ["Light load"] = "Ниско натоварване",
        ["Moderate load"] = "Умерен товар",
        ["High load"] = "Високо натоварване",
        ["Light system load"] = "Леко натоварване",
        ["Before you play"] = "Преди игра",
        ["Partial GPU readings"] = "Непълни данни за GPU",
        ["Dedicated VRAM headroom is unknown. Check available sensors."] =
            "Свободната видеопамет е неизвестна. Проверете наличните сензори.",
        ["GPU use is unavailable. The launch estimate has limited data."] =
            "Липсват данни за GPU. Прогнозата е ограничена.",
        ["Reduced VRAM headroom for this title"] = "Ограничена видеопамет за тази игра",
        ["Monitoring your PC"] = "Наблюдение на компютъра",
        ["Monitoring only"] = "Само наблюдение",
        ["EXTERNAL GAME"] = "ВЪНШНА ИГРА",
        ["SMART LAUNCH"] = "УМНО СТАРТИРАНЕ",
        ["Session in progress"] = "Активна сесия",
        ["No launch limit applied by WHAT NOW."] = "WHAT NOW не ограничава кадрите.",
        ["Link a game for launch recommendations. Monitoring works on its own."] =
            "Добавете игра за препоръки. Наблюдението работи и самостоятелно.",
        ["High GPU use can be normal in a game. Review apps if frames stutter."] =
            "Високото натоварване на GPU е обичайно в игра. При насичане прегледайте приложенията.",
        ["Check cooling and resource use without interrupting play."] =
            "Проверете охлаждането и ресурсите, без да прекъсвате играта.",
        ["NEXT LAUNCH CAP"] = "ЛИМИТ ПРИ СТАРТ",
        ["LAUNCH CAP"] = "ЛИМИТ",
        ["SUGGESTION"] = "ПРЕПОРЪКА",
        ["Temporary game settings. Your graphics preset and HDR preferences stay in place."] =
            "Временни настройки. Графичният профил и HDR се запазват.",
        ["Temporary NVIDIA limit · 30 FPS in background. Your graphics preset stays in place."] =
            "Временен лимит на NVIDIA · 30 FPS във фонов режим. Графичният профил се запазва.",
        ["Suggested cap only. This launcher opens without changing settings."] =
            "Лимитът е препоръчителен. Стартиране без промени.",
        ["NVIDIA profile unavailable. Opens without changing settings."] =
            "Профилът на NVIDIA е недостъпен. Стартиране без промени.",
        ["Track the session or manage temporary settings in History."] =
            "Управлявайте сесията и временните настройки от „История“.",
        ["Waiting for the game"] = "Изчакване на играта",
        ["Restoring after exit"] = "Възстановяване след изход",
        ["Check cooling"] = "Проверете охлаждането",
        ["Open History"] = "Към историята",
        ["RESTORE PENDING"] = "ИЗЧАКВА ВЪЗСТАНОВЯВАНЕ",
        ["Restore pending"] = "Изчаква възстановяване",
        ["View all"] = "Всички",
        ["Sampling"] = "Измерване",
        ["Waiting for a recent system and process sample."] =
            "Изчакване на нови данни за процесите и системата.",
        ["No action suggested. Open All processes to inspect individual apps."] =
            "Не се налага действие. Изберете „Всички процеси“ за подробности.",
        ["Home"] = "Начало",
        ["Displays"] = "Екрани",
        ["History"] = "История",
        ["Game profile"] = "Профил за игра",
        ["Games"] = "Игри",
        ["Settings"] = "Настройки",
        ["Health"] = "Диагностика",
        ["Monitor"] = "Натоварване",
        ["Health (Ctrl+H)"] = "Диагностика (Ctrl+H)",
        ["Choose mascot"] = "Избор на талисман",
        ["Show widget"] = "Покажи джаджата",
        ["Hide widget"] = "Скрий джаджата",
        ["View current issues"] = "Преглед на текущите проблеми",
        ["Next"] = "Напред",
        ["Back"] = "Назад",
        ["Skip setup"] = "Пропусни",
        ["Change game"] = "Избор на игра",
        ["Smart Launch"] = "Умно стартиране",
        ["As installed"] = "Без промени",
        ["Open without changing FPS limits"] = "Отвори без промяна на ограниченията за FPS",
        ["One-time FPS override"] = "Еднократно ограничение за FPS",
        ["Auto"] = "Авто",
        ["Choose from current system load"] = "Избери според текущото натоварване",
        ["Maximum"] = "Максимум",
        ["Prioritize the game"] = "Дай приоритет на играта",
        ["Shared"] = "Споделено",
        ["Keep room for editors"] = "Остави резерв за редактори",
        ["Heavy load"] = "Високо натоварване",
        ["Reserve more resources for work"] = "Остави повече ресурси за работа",
        ["Open WHAT NOW"] = "Отвори WHAT NOW",
        ["Show / unlock widget"] = "Покажи / отключи уиджета",
        ["Automatic brightness"] = "Автоматична яркост",
        ["Game library"] = "Библиотека с игри",
        ["History and recovery"] = "История и възстановяване",
        ["Stop sensor logging"] = "Спри записа на сензорите",
        ["Sensor log error · Stop logging"] = "Грешка при запис · Спри записа",
        ["Start local sensor logging"] = "Записвай сензорите локално",
        ["Open sensor logs"] = "Отвори записите на сензорите",
        ["Busy background app"] = "Натоварено фоново приложение",
        ["Several CPU threads are busy"] = "Няколко нишки на процесора са заети",
        ["Less than 4 GiB of system memory is free"] = "Свободната системна памет е под 4 GiB",
        ["Sustained load on logical processors"] =
            "Продължително натоварване на логическите процесори",
        ["Limited system memory"] = "Ограничена системна памет",
        ["Other apps are using the CPU or GPU"] = "Други приложения използват CPU или GPU",
        ["Graphics shares system memory"] = "Графиката споделя системната памет",
        ["GPU load unavailable"] = "Липсват данни за натоварването на GPU",
        ["Dedicated video memory headroom unavailable"] = "Липсват данни за свободната видеопамет",
        ["CPU or RAM reading unavailable"] = "Липсват данни за CPU или RAM",
        ["Enough headroom for the higher cap"] = "Има достатъчно ресурси за по-високия лимит",
        ["Sample readings · Local preview"] = "Примерни данни · Локален преглед",
        ["Sample data"] = "Примерни данни",
        ["Review load"] = "Преглед на товара",
        ["Live readings"] = "Показания в реално време",
        ["GPU utilization"] = "Натоварване на графичния процесор",
        ["CPU utilization"] = "Натоварване на процесора",
        ["Free video memory"] = "Свободна видеопамет",
        ["Free system memory"] = "Свободна системна памет",
        ["FREE VRAM"] = "СВОБ. VRAM",
        ["FREE RAM"] = "СВОБ. RAM",
        ["Top applications"] = "Най-натоварени приложения",
        ["Top processes · hover a row for its process ID"] =
            "Най-активни процеси · посочете ред за идентификатора на процеса",
        ["Dismiss welcome"] = "Затвори приветствието",
        ["Set up"] = "Настройване",
        ["Edit profile"] = "Редактирай профила",
        ["Add game"] = "Добави игра",
        ["Scan again"] = "Провери отново",
        ["Clear"] = "Изчисти",
        ["Reset search and filters"] = "Изчисти търсенето и филтрите",
        ["Favorites"] = "Любими",
        ["Recent"] = "Скорошни",
        ["Search"] = "Търсене",
        ["Search by game name (Ctrl+F)"] = "Търси по име на игра (Ctrl+F)",
        ["Timeline"] = "Хронология",
        ["Trends"] = "Тенденции",
        ["Current issues"] = "Текущи проблеми",
        ["Review apps"] = "Преглед на приложенията",
        ["System snapshot"] = "Състояние на системата",
        ["Cooling"] = "Охлаждане",
        ["Cooling history and board sensors"] = "История на охлаждането и сензори на платката",
        ["Average temperature and fastest fan by GPU power"] =
            "Средна температура и най-бърз вентилатор според мощността на GPU",
        ["Save baseline"] = "Запази еталон",
        ["Fan setup guide"] = "Указания за вентилаторите",
        [
            "Identify one group at a time with the controller’s lighting feature. Check airflow arrows on the frame. Choose its role for advice."
        ] =
            "Разпознайте групите една по една чрез осветлението на контролера. Проверете стрелките за въздушния поток върху рамката и изберете предназначението на групата.",
        ["GPU intake"] = "Въздух към GPU",
        ["Shared airflow"] = "Общ въздушен поток",
        ["CPU cooler"] = "Охладител на CPU",
        ["Save sensor readings"] = "Запази показанията",
        ["Save a local JSONL file without app names or system identifiers"] =
            "Запази локален JSONL файл без имена на приложения и системни идентификатори",
        ["Save report"] = "Запази отчета",
        ["Save the displayed timeline locally without app names or paths"] =
            "Запази показаната хронология локално без имена или пътища до приложенията",
        ["Refresh"] = "Опресни",
        ["System incidents"] = "Системни инциденти",
        [
            "Last 7 days · Up to five Windows events. Restart times mark the next boot. Earlier readings are context only."
        ] =
            "Последните 7 дни · До пет събития от Windows. Часът на рестарт показва следващото зареждане. По-ранните показания дават контекст.",
        ["Open Health to check Windows events."] =
            "Отворете „Диагностика“, за да проверите събитията в Windows.",
        ["Launch options"] = "Опции за стартиране",
        ["All games"] = "Всички игри",
        ["CHOOSE A GOAL"] = "ИЗБЕРЕТЕ ЦЕЛ",
        ["Automatic"] = "Автоматично",
        ["Best picture"] = "Качество на картината",
        ["Picture quality"] = "Качество на картината",
        ["Balanced"] = "Балансирано",
        ["Stable frames"] = "Стабилни кадри",
        ["High refresh"] = "Висока честота",
        ["Multitask"] = "Многозадачност",
        ["Save energy"] = "Пести енергия",
        ["Quiet play"] = "Тиха игра",
        ["Use the display and game ceiling with less reserve for work"] =
            "Използвай лимита на екрана и играта с по-малък резерв за работа",
        ["Keep capacity for work and cap at the shared target"] =
            "Остави резерв за работа и използвай споделения лимит",
        ["Use up to 90 FPS and reserve capacity for work"] =
            "Ограничи до 90 FPS и остави резерв за работа",
        ["FPS limits, automation and frame sampling"] =
            "Ограничения за FPS, автоматизация и измерване на кадрите",
        ["Maximum FPS"] = "Максимални FPS",
        ["Preferred minimum"] = "Предпочитан минимум",
        ["AUTOMATION"] = "АВТОМАТИЗАЦИЯ",
        ["Reserve capacity for work"] = "Остави резерв за работа",
        ["Use previous samples"] = "Използвай предишни измервания",
        ["Learning needs frame sampling and consistent results from multiple sessions."] =
            "За адаптиране са нужни измервания на кадрите и сходни резултати от няколко сесии.",
        ["Sample frame rate"] = "Измервай кадрите",
        [
            "Allow an external tool (PresentMon or NVIDIA FrameView) to measure this game during Smart Launch."
        ] =
            "Разреши измерване в тази игра чрез PresentMon или NVIDIA FrameView при умно стартиране.",
        ["Energy saver · limit to 90 FPS unless your preferred minimum is higher"] =
            "Пестене на енергия · до 90 FPS, освен ако предпочитаният минимум е по-висок",
        ["PoE 2 dynamic resolution · up to 60 FPS target"] =
            "Динамична резолюция в PoE 2 · цел до 60 FPS",
        ["Reset this game"] = "Възстанови по подразбиране",
        ["Save preferences"] = "Запази предпочитанията",
        ["Save changes"] = "Запази промените",
        ["Sample next play"] = "Измери при следваща игра",
        ["Sample on return"] = "Измери при връщане",
        ["Cancel sample"] = "Отмени измерването",
        ["Sampling…"] = "Измерване…",
        ["Launch unchanged"] = "Стартирай без промени",
        ["Open launcher"] = "Отвори програмата за стартиране",
        ["Launch without changing frame limits or saving temporary game settings."] =
            "Стартирай без промяна на ограниченията за кадри или запис на временни настройки.",
        ["Last 90 seconds"] = "Последните 90 секунди",
        ["Background work"] = "Дейност във фонов режим",
        ["Choose a resource to rank apps. View all opens the full process list."] =
            "Изберете ресурс за подреждане на приложенията. „Всички“ отваря списъка с процеси.",
        ["Save comparison"] = "Запази сравнението",
        ["Remember resolution, refresh rate and HDR locally"] =
            "Запомни резолюцията, честотата на опресняване и HDR локално",
        ["Current displays"] = "Свързани екрани",
        ["HDR shows SDR white in nits. SDR uses brightness over DDC/CI."] =
            "При HDR бялото за SDR е в нитове. При SDR яркостта се управлява чрез DDC/CI.",
        ["Hold selected period"] = "Задръж избрания период",
        ["Pause changes"] = "Пауза на промените",
        ["Resume changes"] = "Възобнови промените",
        ["Edit a period"] = "Редакция на период",
        ["Enter a 24-hour time, such as 23:30"] = "Въведете час в 24-часов формат, например 23:30",
        ["Starts at"] = "Начален час",
        ["Automatic blends over 30 minutes. Holding a period uses the saved values."] =
            "В автоматичен режим преходът трае 30 минути. Задържането на период използва запазените стойности.",
        ["Save period"] = "Запази периода",
        ["System events"] = "Системни събития",
        ["Session comparison"] = "Сравнение на сесии",
        ["RECENT SESSIONS"] = "СКОРОШНИ СЕСИИ",
        ["Activity log"] = "Дневник на дейността",
        ["Issue history"] = "История на проблемите",
        ["History entries"] = "Записи в историята",
        ["Cancel pending launch and restore"] = "Отмени стартирането и възстанови настройките",
        ["Settings will restore when the game closes"] =
            "Настройките ще се възстановят при затваряне на играта",
        ["Retry restore"] = "Опитай възстановяването отново",
        ["Restore now"] = "Възстанови сега",
        ["Guided setup"] = "Помощ при настройване",
        ["Getting started"] = "Първи стъпки",
        ["Check for updates"] = "Провери за обновления",
        ["View releases"] = "Виж версиите",
        ["Mascot"] = "Талисман",
        ["Choose a card to save across the dashboard, widget and tray."] =
            "Изберете талисман за таблото, джаджата и областта за уведомяване.",
        ["Customize content"] = "Настрой съдържанието",
        ["Desktop widget"] = "Джаджа на работния плот",
        ["Always on top"] = "Винаги отгоре",
        ["Widget size"] = "Размер на джаджата",
        ["Click-through"] = "Пропускай щракванията",
        ["Next screen"] = "Следващ екран",
        ["Opacity"] = "Непрозрачност",
        ["Right-click the tray icon to unlock click-through."] =
            "Щракнете с десен бутон върху иконата в областта за уведомяване, за да възстановите щракванията върху джаджата.",
        ["Content"] = "Съдържание",
        ["Gaming"] = "Игри",
        ["Work"] = "Работа",
        ["App behavior"] = "Настройки на приложението",
        ["Animations"] = "Анимации",
        ["Notifications"] = "Уведомления",
        ["Critical warning sound"] = "Звук при критични предупреждения",
        ["Sound for critical warnings"] = "Звук при критични предупреждения",
        ["Sensor history"] = "История на сензорите",
        ["Hover or use ← → for exact values"] = "Посочете или използвайте ← → за стойности",
        ["Reduce memory use"] = "По-малко използвана памет",
        ["Local sensor history"] = "Локална история на сензорите",
        ["Launch automatically at Windows sign-in"] = "Стартирай автоматично при вход в Windows",
        ["Launch at sign-in"] = "Стартирай при вход",
        ["Sign-in unavailable"] = "Стартирането при вход е недостъпно",
        ["Frame sampling"] = "Измерване на кадрите",
        ["Connect"] = "Свържи",
        ["Restore displays and exit"] = "Възстанови екраните и излез",
        ["Open guide"] = "Отвори ръководството",
        ["Open Windows power and battery settings"] =
            "Отвори настройките на Windows за захранване и батерия",
        ["CPU and memory"] = "CPU и памет",
        ["Current system-wide committed virtual memory and its current Windows limit."] =
            "Текущо заделена виртуална памет за системата и лимитът на Windows.",
        ["The busiest logical processor reported by the Windows Processor counter."] =
            "Най-натовареният логически процесор според брояча на Windows.",
        ["GPU engines"] = "GPU блокове",
        [
            "Busiest engine in each category on the named adapter. Separate engine percentages do not add up."
        ] =
            "Най-натовареният блок във всяка категория за показания адаптер. Процентите за отделните блокове не се събират.",
        ["Disk health"] = "Състояние на дисковете",
        ["Check the health status reported by Windows."] =
            "Провери отчетеното от Windows състояние на дисковете.",
        ["Check disks"] = "Провери дисковете",
        ["Network latency"] = "Мрежово закъснение",
        ["H_ost name or IP address"] = "Име на _хост или IP адрес",
        ["Sends five pings to the host you enter."] =
            "Изпраща пет заявки за пинг към въведения хост.",
        ["Jitter is the average change in latency between consecutive ping replies."] =
            "Вариацията е средната промяна на закъснението между поредни отговори на пинг.",
        ["Check latency"] = "Измери закъснението",
        ["Export…"] = "Експорт…",
        ["Search by game name"] = "Търсене по име на игра",
        ["Preferred minimum FPS"] = "Предпочитан минимум за FPS",
        ["Period start time"] = "Начален час на периода",
        ["Checks GitHub only on request. No automatic downloads."] =
            "Проверката в GitHub е по заявка. Няма автоматично изтегляне.",
        ["On"] = "Вкл.",
        ["Off"] = "Изкл.",
        ["Normal"] = "Нормално",
        ["Rising"] = "Покачва се",
        ["Unavailable"] = "Недостъпно",
        ["Choose a game"] = "Изберете игра",
        ["Session summary unavailable."] = "Обобщението на сесията е недостъпно.",
        ["Completed Smart Launch sessions will appear here."] =
            "Завършените сесии с умно стартиране ще се показват тук.",
        [
            "Opt-in frame captures can compare completed sessions with matching settings and hardware."
        ] =
            "Измерванията на кадрите позволяват сравнение на завършени сесии с еднакви настройки и хардуер.",
        ["No issue history yet."] = "Все още няма записани проблеми.",
        ["Uses the higher title and display limit when cooling and memory allow."] =
            "Използва по-високото ограничение за играта и екрана, ако охлаждането и паметта го позволяват.",
        ["Leaves more CPU and GPU time for other apps with a lower frame limit."] =
            "Оставя повече време на процесора и GPU за други приложения чрез по-ниско ограничение за кадрите.",
        ["Uses a lower cap to ease GPU demand and gives cooling priority."] =
            "Намалява натоварването на GPU с по-ниско ограничение и дава приоритет на охлаждането.",
        ["Leaves room for the current visual settings by trading some frame rate."] =
            "Оставя резерв за текущите графични настройки чрез по-ниска честота на кадрите.",
        ["Uses a steadier target and lowers it further under sustained load."] =
            "Използва по-стабилна цел и я намалява при продължително натоварване.",
        ["Chooses a frame limit from this title's profile and your current system readings."] =
            "Избира ограничение от профила на играта и текущите показания на системата.",
    };

    // Dialogs are short-lived. Avoid retaining them in the dashboard translation cache.
    internal static void TranslateDialog(Window window)
    {
        if (!bulgarian)
            return;
        window.Title = Translate(window.Title);
        window.Language = System.Windows.Markup.XmlLanguage.GetLanguage("bg");
        Visit(window);
        static void Visit(DependencyObject node)
        {
            if (
                node is TextBlock text
                && !System.Windows.Data.BindingOperations.IsDataBound(text, TextBlock.TextProperty)
            )
                text.Text = Translate(text.Text);
            if (node is ContentControl control && control.Content is string label)
                control.Content = Translate(label);
            if (AutomationProperties.GetName(node) is { Length: > 0 } name)
                AutomationProperties.SetName(node, Translate(name));
            foreach (
                var child in LogicalTreeHelper
                    .GetChildren(node)
                    .OfType<DependencyObject>()
                    .ToArray()
            )
                Visit(child);
        }
    }

    internal static string Translate(string value)
    {
        if (!bulgarian || string.IsNullOrEmpty(value))
            return value;
        if (dashboardBulgarian.TryGetValue(value, out var direct))
            return direct;
        if (
            value.Length > 300
            || value.Trim() == value
                && value.IndexOfAny(['\n', '\r', '\t']) < 0
                && !value.Contains("  ", StringComparison.Ordinal)
        )
            return value;
        string key = NormalizeTranslationKey(value);
        return dashboardBulgarian.GetValueOrDefault(key, value);
    }

    static string NormalizeTranslationKey(string value) =>
        string.Join(" ", value.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));

    static readonly Dictionary<
        (DependencyObject Element, DependencyProperty Property),
        (string English, string Bulgarian)
    > translatedDashboard = new();
    static bool dashboardLocalizationBound;

    static void TranslateDashboardProperty(
        DependencyObject element,
        DependencyProperty property,
        bool restoreMonitor = false
    )
    {
        var key = (element, property);
        if (element.GetValue(property) is not string value)
            return;
        if (bulgarian)
        {
            string localized = Translate(value);
            if (localized == value)
                return;
            translatedDashboard[key] = (value, localized);
            element.SetCurrentValue(property, localized);
        }
        else if (translatedDashboard.Remove(key, out var previous) && value == previous.Bulgarian)
        {
            element.SetCurrentValue(property, previous.English);
        }
        else if (restoreMonitor)
        {
            string english = dashboardBulgarian.FirstOrDefault(entry => entry.Value == value).Key;
            if (english != null)
                element.SetCurrentValue(property, english);
        }
    }

    static void LocalizeDashboard()
    {
        if (!bulgarian)
        {
            foreach (var (element, property) in translatedDashboard.Keys.ToArray())
                TranslateDashboardProperty(element, property);
            translatedDashboard.Clear();
            // These controls are composed from the initial language at startup.
            Visit(Control<StackPanel>("ExtraMonitor"), true);
            return;
        }
        Visit(dashboard, false);

        static void Visit(DependencyObject element, bool restoreMonitor)
        {
            if (
                element is TextBlock text
                && text.Name is not ("GameName" or "LibrarySelection" or "PerfName")
            )
                TranslateDashboardProperty(element, TextBlock.TextProperty, restoreMonitor);
            if (element is ContentControl)
                TranslateDashboardProperty(element, ContentControl.ContentProperty, restoreMonitor);
            if (element is HeaderedContentControl)
                TranslateDashboardProperty(
                    element,
                    HeaderedContentControl.HeaderProperty,
                    restoreMonitor
                );
            TranslateDashboardProperty(element, ToolTipService.ToolTipProperty, restoreMonitor);
            TranslateDashboardProperty(element, AutomationProperties.NameProperty, restoreMonitor);
            TranslateDashboardProperty(
                element,
                AutomationProperties.HelpTextProperty,
                restoreMonitor
            );
            foreach (var child in LogicalTreeHelper.GetChildren(element).OfType<DependencyObject>())
                Visit(child, restoreMonitor);
        }
    }

    static void BindDashboardLocalization()
    {
        if (dashboardLocalizationBound)
            return;
        dashboardLocalizationBound = true;
        foreach (
            var id in new[]
            {
                "Widget",
                "Launch",
                "Schedule",
                "Hold",
                "Pause",
                "Recover",
                "SavePerf",
                "QueueShot",
                "Vanilla",
                "AutoPreset",
                "PicturePreset",
                "BalancedPreset",
                "FastPreset",
                "WorkPreset",
                "QuietPreset",
                "Backend",
                "Startup",
                "VisibilityToggle",
                "PinWidget",
                "SizeChoice",
                "Pass",
                "Motion",
                "Alerts",
                "CriticalSound",
                "Logging",
                "MemoryBudget",
                "SignalAction",
                "PowerAction",
            }
        )
        {
            var control = ButtonNamed(id);
            foreach (
                var property in new[]
                {
                    ContentControl.ContentProperty,
                    ToolTipService.ToolTipProperty,
                }
            )
                DependencyPropertyDescriptor
                    .FromProperty(property, control.GetType())
                    ?.AddValueChanged(control, (_, _) =>
                        TranslateDashboardProperty(control, property)
                    );
        }
    }
}
