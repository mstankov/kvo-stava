using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KvoStava;

internal sealed record IssueInfo(
    string Key,
    string Title,
    string Detail,
    string Short,
    int Severity,
    int Count = 1
);

internal static partial class Desktop
{
    static readonly Dictionary<string, DateTime> dismissedUntil = new();
    static readonly Dictionary<string, int> reported = new();
    static string IssueFile => Path.Combine(LocalData.Root, "Issues.log");
    static bool criticalSound;

    static string IssueLabel(int level) =>
        level switch
        {
            4 => L("Critical", "Критично"),
            3 => L("Warning", "Предупреждение"),
            2 => L("Advisory", "Съвет"),
            1 => L("Information", "Информация"),
            _ => "Monitoring",
        };

    static Brush IssueBrush(int level) =>
        level switch
        {
            4 => Theme.Brush("Critical"),
            3 => Theme.Brush("Advisory"),
            2 => Theme.Brush("Advisory"),
            1 => Theme.Brush("Ram"),
            _ => Theme.Brush("Accent"),
        };

    static IEnumerable<IssueInfo> DetectIssues(
        PlayState state,
        CoolingView view,
        LoadReview load,
        string incident
    )
    {
        if (state == PlayState.Recovery)
            yield return new(
                "restore",
                "Restore pending",
                "Open History and retry restoration before another managed launch.",
                "Restore",
                3
            );
        if (view?.Warning is string warning)
            yield return new(
                "cooling",
                view.StoppedFan ? "Check GPU fans" : "Check cooling",
                warning + ". Pause heavy work and inspect cooling.",
                "Cooling",
                view.StoppedFan ? 4 : 3
            );
        bool inGame = state is PlayState.Playing or PlayState.External;
        foreach (var resource in load.Resources.Where(r => r.Active))
        {
            if (resource.Name == "GPU" && inGame)
                continue;
            bool memory = resource.Name is "RAM" or "VRAM";
            string title = memory ? "Low " + resource.Name : "High " + resource.Name + " use";
            yield return new(
                resource.Name,
                title,
                resource.Reading
                    + " · "
                    + resource.State
                    + ". Review competing apps before adding more work.",
                title,
                memory ? 3 : 2
            );
        }
        if (!string.IsNullOrEmpty(incident))
            yield return new("incident", "Recent system incident", incident, "Incident", 1);
    }

    static IEnumerable<IssueInfo> LiveIssues()
    {
        foreach (var issue in DetectIssues(CurrentState, FreshCooling(), review, IncidentNotice))
            yield return issue;
        if (!string.IsNullOrEmpty(displayNotice))
            yield return new("display", "Display mode changed", displayNotice, "Display", 2);
    }

    static IssueInfo[] CurrentIssues() => LiveIssues().OrderByDescending(i => i.Severity).ToArray();

    static bool Muted(IssueInfo item) =>
        item.Severity < 3 && dismissedUntil.GetValueOrDefault(item.Key) > DateTime.UtcNow;

    static IssueInfo ActiveIssue()
    {
        var active = CurrentIssues().Where(i => !Muted(i)).ToArray();
        return active.Length == 0
            ? new("normal", "Monitoring", "", "Monitoring", 0, 0)
            : active[0] with
            {
                Count = active.Length,
            };
    }

    static void RecordIssue(string key, string action)
    {
        try
        {
            var old = File.Exists(IssueFile) ? File.ReadLines(IssueFile).Take(149).ToArray() : [];
            File.WriteAllLines(
                IssueFile + ".tmp",
                new[] { $"{DateTime.Now:MMM dd  HH:mm}    {key}    ·    {action}" }.Concat(old)
            );
            File.Move(IssueFile + ".tmp", IssueFile, true);
            if (page == 2 && showIssues && Control<TextBox>("History").VerticalOffset == 0)
                ShowLog(true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.WriteLine(e);
        }
    }

    static void TrackIssues()
    {
        var items = CurrentIssues();
        foreach (var key in reported.Keys.Where(k => !items.Any(i => i.Key == k)).ToArray())
        {
            reported.Remove(key);
            dismissedUntil.Remove(key);
            RecordIssue(key, "No longer reported");
        }
        foreach (var item in items)
            if (reported.GetValueOrDefault(item.Key) != item.Severity)
            {
                reported[item.Key] = item.Severity;
                RecordIssue(item.Key, IssueLabel(item.Severity) + " · " + item.Title);
                if (item.Severity == 4 && criticalSound && alerts && !testing)
                    System.Media.SystemSounds.Exclamation.Play();
            }
    }

    static void OpenIssue()
    {
        Show();
        var issue = ActiveIssue();
        if (issue.Count > 1)
        {
            Tab(6);
            return;
        }
        InspectIssue(issue);
    }

    static void InspectIssue(IssueInfo issue)
    {
        switch (issue.Key)
        {
            case "restore":
                Tab(2);
                break;
            case "incident":
                OpenTimeline();
                break;
            case "display":
                Tab(1);
                break;
            case "cooling":
            case "normal":
                Tab(6);
                break;
            default:
                OpenReview(dashboard);
                break;
        }
    }

    static string issueIdentity;

    static string IssueExplanation(IssueInfo item)
    {
        if (!bulgarian)
            return item.Detail;
        if (item.Key is "CPU" or "RAM" or "GPU" or "VRAM")
        {
            var resource = review.Resources.First(r => r.Name == item.Key);
            return resource.Reading.Replace("free", "свободни")
                + " · "
                + resource.State.Replace("High", "Високо")
                + ". "
                + WidgetIssueDetail(item);
        }
        return WidgetIssueDetail(item);
    }

    static void PaintIssues()
    {
        var host = Control<StackPanel>("IssueRows");
        var items = CurrentIssues();
        var identity =
            bulgarian.ToString()
            + string.Join("|", items.Select(i => i.Key + i.Severity + Muted(i)));
        if (identity == issueIdentity)
        {
            for (int i = 0; i < items.Length; i++)
                ((TextBlock)((DockPanel)host.Children[i]).Children[^1]).Text =
                    L(items[i].Title, WidgetIssueLabel(items[i]))
                    + "   ·   "
                    + IssueExplanation(items[i]);
            return;
        }
        issueIdentity = identity;
        host.Children.Clear();
        if (items.Length == 0)
            host.Children.Add(
                new TextBlock
                {
                    Text = L(
                        "No active alerts in available readings.",
                        "Няма предупреждения според наличните данни."
                    ),
                    Foreground = Theme.Brush("Accent"),
                }
            );
        foreach (var item in items)
        {
            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 6) };
            void Add(string label, Action action)
            {
                var button = new Button { Content = label, Margin = new Thickness(8, 0, 0, 0) };
                System.Windows.Automation.AutomationProperties.SetName(
                    button,
                    label + " " + item.Title
                );
                DockPanel.SetDock(button, Dock.Right);
                button.Click += (_, _) => Safe(action);
                row.Children.Add(button);
            }
            Add(L("Inspect", "Преглед"), () => InspectIssue(item));
            if (item.Severity < 3)
            {
                void HideFor(int minutes)
                {
                    dismissedUntil[item.Key] =
                        minutes < 0 ? DateTime.MaxValue : DateTime.UtcNow.AddMinutes(minutes);
                    RecordIssue(
                        item.Key,
                        minutes == 0 ? "Resumed"
                            : minutes == 15 ? "Snoozed 15 min"
                            : "Acknowledged for this occurrence"
                    );
                    PaintIssues();
                    PaintAdvisor();
                    PaintWidget();
                }
                if (Muted(item))
                    Add(L("Resume", "Възобнови"), () => HideFor(0));
                else
                {
                    Add(L("15 min", "15 мин"), () => HideFor(15));
                    Add(L("Acknowledge", "Разбрах"), () => HideFor(-1));
                }
            }
            row.Children.Add(
                new TextBlock
                {
                    Text =
                        L(item.Title, WidgetIssueLabel(item)) + "   ·   " + IssueExplanation(item),
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = IssueBrush(item.Severity),
                }
            );
            host.Children.Add(row);
        }
    }
}
