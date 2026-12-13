using System;

namespace KvoStava;

internal sealed record RecoveryResult(string Headline, string Detail, bool Complete);

internal sealed class RecoveryAttempt(
    AppClose target,
    string label,
    DateTime requested,
    ReviewMeasurement before
)
{
    DateTime? closedAt;
    internal AppClose Target => target;
    internal string Label => label;

    internal RecoveryResult Observe(DateTime now, bool windowClosed, LoadReview load)
    {
        if (!closedAt.HasValue)
        {
            if (!windowClosed)
                return now - requested >= TimeSpan.FromSeconds(24)
                    ? new(
                        $"Window close unconfirmed for {label}.",
                        "Check the app for a save prompt or open dialog.",
                        true
                    )
                    : null;
            closedAt = now;
        }

        string headline = label + " window closed";
        if (before == null)
            return new(headline, "Too few recent samples to compare resource use.", true);
        var afterStart = now.AddSeconds(-7);
        if (afterStart < closedAt.Value)
            afterStart = closedAt.Value.AddTicks(1);
        var after =
            now - closedAt.Value >= TimeSpan.FromSeconds(6) ? load.Measure(afterStart, now) : null;
        if (after != null)
        {
            var changes = before.Compare(after);
            if (changes.Length > 0)
                return new(
                    headline,
                    "System before → after · "
                        + string.Join("   ·   ", changes)
                        + "\nOther work can affect these readings. The app may still be running.",
                    true
                );
            if (now - closedAt.Value >= TimeSpan.FromSeconds(12))
                return new(headline, "Comparable readings were unavailable.", true);
        }
        return now - closedAt.Value >= TimeSpan.FromSeconds(12)
            ? new(headline, "Too few recent samples to compare resource use.", true)
            : new(headline, "Measuring system load after the window closed…", false);
    }
}
