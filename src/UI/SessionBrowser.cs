using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace KvoStava;

internal static partial class Desktop
{
    static bool showSessions;
    static bool loadingComparisons;
    static SessionFrames[] comparisonRows = [];

    static void ShowSessions()
    {
        showSessions = true;
        showIssues = false;
        Highlight("Runs", true);
        Highlight("SessionLog", false);
        Highlight("IssueLog", false);
        Control<TextBox>("History").Visibility = Visibility.Collapsed;
        var summary = Control<TextBlock>("Summary");
        if (string.IsNullOrWhiteSpace(summary.Text))
            summary.Text = L(
                "Complete a game session to see a summary here.",
                "Завършете игрова сесия, за да видите обобщение."
            );
        summary.Visibility = Control<TextBlock>("RecentTitle").Visibility = Visibility.Visible;
    }

    static void LoadComparisons()
    {
        var first = Control<ComboBox>("NewerRun");
        var second = Control<ComboBox>("OlderRun");
        var previous = first.SelectedItem as string;
        var baseline = second.SelectedItem as string;
        loadingComparisons = true;
        try
        {
            comparisonRows = [];
            first.ItemsSource = second.ItemsSource = null;
            first.Visibility = second.Visibility = Visibility.Collapsed;
            Text(
                "Comparison",
                L("Cannot read recorded sessions.", "Сесиите не могат да се прочетат.")
            );
            comparisonRows = report
                .Measurements()
                .OrderByDescending(x => x.Time)
                .Take(30)
                .ToArray();
            if (comparisonRows.Length > 1)
            {
                first.Visibility = second.Visibility = Visibility.Visible;
                var choices = comparisonRows
                    .Select(x => $"{x.Time.ToLocalTime():g} · {x.Game} · {x.Fps:0} FPS")
                    .ToArray();
                first.ItemsSource = second.ItemsSource = choices;
                first.SelectedIndex = Math.Max(0, Array.IndexOf(choices, previous));
                var old = Array.IndexOf(choices, baseline);
                var match = Array.FindIndex(comparisonRows, 1, x =>
                    Mismatch(comparisonRows[0], x) == null
                );
                second.SelectedIndex = old >= 0 ? old : Math.Max(1, match);
            }
        }
        finally
        {
            loadingComparisons = false;
        }
        DescribeComparison();
    }

    static string Mismatch(SessionFrames a, SessionFrames b)
    {
        if (a.Time == b.Time)
            return L("Select two different sessions.", "Изберете две различни сесии.");
        if (a.Title != b.Title)
            return L("Select two sessions of the same game.", "Изберете две сесии на една игра.");
        if (a.Windows < 2 || b.Windows < 2)
            return L(
                "Each session needs at least two frame samples.",
                "Нужни са поне две измервания за всяка сесия."
            );
        if (string.IsNullOrEmpty(a.Context) || a.Context != b.Context)
            return L(
                "The hardware or game settings differ or are unknown.",
                "Хардуерът или настройките са различни или неизвестни."
            );
        if (string.IsNullOrEmpty(a.Source) || a.Source != b.Source)
            return L(
                "Use the same frame provider for both sessions.",
                "Изберете сесии с един и същ източник на кадри."
            );
        return (a.Time - b.Time).Duration() > TimeSpan.FromDays(30)
            ? L(
                "Select sessions within 30 days of each other.",
                "Изберете сесии с разлика до 30 дни."
            )
            : null;
    }

    static void DescribeComparison()
    {
        if (loadingComparisons)
            return;
        int x = Control<ComboBox>("NewerRun").SelectedIndex,
            y = Control<ComboBox>("OlderRun").SelectedIndex;
        string text;
        if (x < 0 || y < 0)
            text = L(
                "Enable frame sampling in a game profile and complete two matching sessions to compare FPS.",
                "Включете измерването на кадрите в профила и завършете две съпоставими сесии."
            );
        else
        {
            var a = comparisonRows[Math.Max(x, y)];
            var b = comparisonRows[Math.Min(x, y)];
            string Delta(double from, double to) =>
                $"{from:0.0} → {to:0.0} ({to - from:+0.0;-0.0;0.0})";
            text = Mismatch(a, b)
                ?? $"{a.Time.ToLocalTime():g} → {b.Time.ToLocalTime():g} · {b.Source}\n"
                    + L("Cap", "Лимит")
                    + $" {a.Cap} → {b.Cap} FPS   ·   {Policy.Name(a.Intent)} → {Policy.Name(b.Intent)}\n"
                    + $"FPS  {Delta(a.Fps, b.Fps)}     ·     1% low  {Delta(a.Low, b.Low)}     ·     p99  {Delta(a.P99, b.P99)} ms\n"
                    + L(
                        "Sample averages. Scenes and background activity can differ.",
                        "Средни данни от измерванията. Сцените и фоновите задачи може да се различават."
                    );
        }
        var outcomes = ReviewOutcomeHistory.Latest();
        Text(
            "Comparison",
            text
                + (
                    outcomes.Length == 0
                        ? ""
                        : "\n\n"
                            + L("Recent window recovery", "Резултати след затваряне на прозорци")
                            + "\n"
                            + outcomes
                )
        );
    }
}
