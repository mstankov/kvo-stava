using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace KvoStava;

internal sealed record ReviewOutcome(DateTime Time, string Headline, string Detail);

internal static class ReviewOutcomeHistory
{
    static string PathFor => Path.Combine(LocalData.Root, "review-outcomes.jsonl");

    internal static void Record(DateTime now, RecoveryResult result)
    {
        if (!result.Complete)
            return;
        try
        {
            string path = PathFor;
            string temporary = path + ".tmp";
            var previous = File.Exists(path) ? File.ReadAllLines(path) : [];
            var row = JsonSerializer.Serialize(
                new ReviewOutcome(now, result.Headline, result.Detail)
            );
            File.WriteAllLines(temporary, previous.TakeLast(14).Append(row));
            File.Move(temporary, path, true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.WriteLine(error);
        }
    }

    internal static string Latest()
    {
        try
        {
            if (!File.Exists(PathFor))
                return "";
            return string.Join(
                "\n\n",
                File.ReadLines(PathFor)
                    .Reverse()
                    .Select(Parse)
                    .OfType<ReviewOutcome>()
                    .Take(3)
                    .Select(row =>
                        $"{row.Time.ToLocalTime():MMM d HH:mm} · {row.Headline}\n{row.Detail}"
                    )
            );
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.WriteLine(error);
            return "Recent review outcomes are unavailable.";
        }
    }

    static ReviewOutcome Parse(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<ReviewOutcome>(text);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

internal static partial class Desktop
{
    static string SessionComparison()
    {
        string comparison = report.Comparison();
        string outcomes = ReviewOutcomeHistory.Latest();
        return outcomes.Length == 0
            ? comparison
            : comparison + "\n\nRecent window recovery\n" + outcomes;
    }
}
