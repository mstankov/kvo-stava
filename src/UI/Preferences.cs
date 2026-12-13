using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace KvoStava;

internal static partial class Desktop
{
    static bool preferBudget,
        initialBudget;
    static bool showIssues,
        bulgarian,
        updateFailed;
    static string releaseResponse;
    static readonly HttpClient updateClient = new(
        new HttpClientHandler { AllowAutoRedirect = false }
    )
    {
        Timeout = TimeSpan.FromSeconds(10),
        MaxResponseContentBufferSize = 1024 * 1024,
    };

    static string PrefFlag(string key) => Path.Combine(LocalData.Root, key + ".enabled");

    static void Flag(string key, bool value)
    {
        if (value)
            SafeSave.Text(PrefFlag(key), "1");
        else
            File.Delete(PrefFlag(key));
    }

    internal static string L(string english, string bg) => bulgarian ? bg : english;

    static string MemoryHint()
    {
        if (preferBudget != initialBudget)
            return L(
                "Restart KVO STAVA to apply this preference.",
                "Рестартирайте KVO STAVA, за да приложите избора."
            );
        if (!ResidentBudget.Active)
            return L("Windows manages physical memory.", "Windows управлява физическата памет.");
        return L(
            "Uses less physical RAM. If switching views feels slow, turn this off and restart KVO STAVA.",
            "Използва по-малко RAM. Ако изгледите се сменят бавно, изключете и рестартирайте KVO STAVA."
        );
    }

    static void BindPreferences()
    {
        bulgarian = File.Exists(PrefFlag("bg"));
        BindExtraMonitor();
        criticalSound = File.Exists(PrefFlag("critical-sound"));
        BindDashboardLocalization();
        LocalizeChrome();
        Wire("Language", () =>
        {
            Flag("bg", !bulgarian);
            bulgarian = !bulgarian;
            LocalizeWidgetChrome();
            SetupWelcome();
            ApplyMood(Math.Max(previous, 0));
            PaintWidget();
            LocalizeChrome();
            Tab(5);
            Notify(L("Dashboard language set to English.", "Таблото е на български."));
        });
        Wire("SaveModes", SaveModes);
        Wire("Setup", StartSetup);
        Wire("StepNext", NextStep);
        Wire("StepSkip", () =>
        {
            DismissWelcome();
            Tab(0);
        });
        Wire("StepBack", () =>
        {
            if (setupStep > 0)
            {
                setupStep--;
                DrawSetup();
            }
        });
        Wire("CriticalSound", () =>
        {
            Flag("critical-sound", !criticalSound);
            criticalSound = !criticalSound;
            UpdateShell();
        });
        Wire("MemoryBudget", () =>
        {
            Flag("windows-memory", preferBudget);
            preferBudget = !preferBudget;
            UpdateShell();
        });
        Wire("Logging", () =>
        {
            if (DiagnosticsLog.Enabled)
                DiagnosticsLog.Enable(false);
            else
                Confirm(
                    L(
                        "Keep rolling hardware readings, game and background app names on this PC until you turn logging off?",
                        "Да се пазят ли на този компютър показанията на хардуера и имената на игрите и фоновите приложения, докато изключите записите?"
                    ),
                    () => DiagnosticsLog.Enable(true)
                );
            UpdateShell();
        });
        Wire("SessionLog", () => ShowLog(false));
        Wire("IssueLog", () => ShowLog(true));
        Wire("Releases", () =>
            Process.Start(
                new ProcessStartInfo("https://github.com/mstankov/kvo-stava/releases")
                {
                    UseShellExecute = true,
                }
            )
        );
        for (int i = 0; i < 4; i++)
        {
            var stack = new StackPanel();
            stack.Children.Add(
                new TextBlock
                {
                    Text = review.Resources[i].Name,
                    Foreground = Theme.Brush(i == 0 ? "Secondary" : "Accent"),
                    FontWeight = FontWeights.SemiBold,
                }
            );
            stack.Children.Add(new TextBlock { FontSize = 19, FontWeight = FontWeights.SemiBold });
            stack.Children.Add(new TextBlock { FontSize = 13 });
            Control<UniformGrid>("MonitorValues").Children.Add(stack);
        }
    }

    static void LocalizeChrome()
    {
        dashboard.Language = System.Windows.Markup.XmlLanguage.GetLanguage(L("en-US", "bg-BG"));
        LocalizeDashboard();
        MarkAvatar();
        foreach (var id in tabs)
        {
            var button = ButtonNamed(id);
            if (button.Content is StackPanel panel && panel.Children[1] is TextBlock title)
                System.Windows.Automation.AutomationProperties.SetName(button, title.Text);
        }
        var toggle = ButtonNamed("Language");
        toggle.Content = L("Български", "English");
        System.Windows.Automation.AutomationProperties.SetName(
            toggle,
            L("Switch dashboard to Bulgarian", "Превключи таблото на английски")
        );
        PaintUpdateStatus();
    }

    static string CompareRelease(string response, Version installed)
    {
        using var json = JsonDocument.Parse(response);
        var entry = json.RootElement;
        if (entry.ValueKind == JsonValueKind.Array)
            entry = entry
                .EnumerateArray()
                .First(e => !e.TryGetProperty("draft", out var draft) || !draft.GetBoolean());
        var tag = entry.GetProperty("tag_name").GetString();
        if (
            string.IsNullOrEmpty(tag)
            || !Version.TryParse(tag.TrimStart('v', 'V').Split('-')[0], out var latest)
        )
            throw new InvalidDataException();
        return latest > installed
            ? L(
                $"Version {latest} is available. Open releases to review it.",
                $"Има версия {latest}. Отворете списъка с версии за подробности."
            )
            : L(
                $"Installed {installed.ToString(3)} · Latest public release {tag}.",
                $"Инсталирана версия {installed.ToString(3)} · Последна публична версия {tag}."
            );
    }

    static async void CheckUpdates()
    {
        var button = ButtonNamed("Updates");
        button.IsEnabled = false;
        PaintUpdateStatus();
        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                "https://api.github.com/repos/mstankov/kvo-stava/releases?per_page=10"
            );
            request.Headers.UserAgent.ParseAdd("KvoStava/1.0");
            using var response = await updateClient.SendAsync(request);
            response.EnsureSuccessStatusCode();
            string content = await response.Content.ReadAsStringAsync();
            CompareRelease(content, typeof(Desktop).Assembly.GetName().Version);
            releaseResponse = content;
            updateFailed = false;
        }
        catch (Exception e)
        {
            Trace.WriteLine(e.Message);
            updateFailed = true;
            releaseResponse = null;
        }
        finally
        {
            button.IsEnabled = true;
            PaintUpdateStatus();
        }
    }

    static void PaintUpdateStatus() =>
        Text(
            "UpdateStatus",
            !ButtonNamed("Updates").IsEnabled ? L("Checking GitHub…", "Проверка в GitHub…")
                : updateFailed
                    ? L(
                        "Could not check GitHub. Try again later or open releases manually.",
                        "Проверката в GitHub не успя. Опитайте по-късно или отворете списъка с версии."
                    )
                : releaseResponse != null
                    ? CompareRelease(releaseResponse, typeof(Desktop).Assembly.GetName().Version)
                : Translate("Checks GitHub only on request. No automatic downloads.")
        );

    static void ShowLog(bool issues)
    {
        showIssues = issues;
        Highlight("IssueLog", issues);
        Highlight("SessionLog", !issues);
        var path = issues ? IssueFile : history;
        var box = Control<TextBox>("History");
        box.Height = 88;
        box.Text = L("History unavailable.", "Историята е недостъпна.");
        Safe(() =>
        {
            var entries = File.Exists(path)
                ? string.Join("\n", File.ReadLines(path).Take(150))
                : "";
            bool empty = string.IsNullOrWhiteSpace(entries);
            box.Height = empty ? 88 : 220;
            box.Text =
                !empty ? entries
                : issues ? Translate("No issue history yet.")
                : L(
                    "Launch a game or change a setting to see activity here.",
                    "Стартирайте игра или променете настройка, за да видите дейността тук."
                );
        });
        box.ScrollToHome();
    }

    static void PaintAdvisor()
    {
        var issue = ActiveIssue();
        var button = ButtonNamed("AllIssues");
        button.Visibility =
            issue.Count == 0
            || (
                page == 0
                && issue.Count == 1
                && Control<StackPanel>("Play").Visibility == Visibility.Visible
            )
                ? Visibility.Collapsed
                : Visibility.Visible;
        button.Foreground = IssueBrush(issue.Severity);
        button.Content =
            issue.Count == 1
                ? WidgetIssueLabel(issue)
                : L($"{issue.Count} issues", $"{issue.Count} проблема");
        button.ToolTip = IssueExplanation(issue);
        if (page != 7)
            return;
        PaintExtraMonitor();
        for (int i = 0; i < 4; i++)
        {
            var resource = review.Resources[i];
            var stack = (StackPanel)Control<UniformGrid>("MonitorValues").Children[i];
            ((TextBlock)stack.Children[1]).Text = resource.Reading;
            var state = (TextBlock)stack.Children[2];
            state.Text =
                resource.Active && bulgarian
                    ? resource.State.Replace("High", "Високо", StringComparison.Ordinal)
                    : Translate(resource.State);
            state.Foreground = resource.Active ? Brushes.Khaki : Brushes.LightSteelBlue;
        }
        Text("MonitorSource", HardwareSummary.Describe(samples.LastOrDefault() ?? data));
        Plot();
    }
}
