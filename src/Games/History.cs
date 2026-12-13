using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace KvoStava;

internal sealed record FrameEvidence(int Cap, int Sessions, DateTime Latest, DateTime Through);

internal sealed record FrameObservation(
    DateTime Time,
    string Context,
    string Source,
    int Tier,
    string Session,
    double Fps,
    int Cap,
    int Gpu,
    double Low
);

static class History
{
    public static string PathFor(Title t) =>
        Path.Combine(LocalData.Root, "Frames-" + t.ID + ".txt");

    static FrameObservation Parse(string line)
    {
        try
        {
            var row = JsonSerializer.Deserialize<FrameObservation>(line);
            return row is { Session.Length: > 0, Fps: >= 30 and <= 500, Cap: >= 30 and <= 240 }
                ? row
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static FrameEvidence Suggest(Title title, int tier, string context, string source)
    {
        if (string.IsNullOrEmpty(context) || string.IsNullOrEmpty(source))
            return null;
        try
        {
            string path = PathFor(title);
            if (!File.Exists(path))
                return null;
            var now = DateTime.UtcNow;
            var sessions = File.ReadLines(path)
                .Select(Parse)
                .Where(r =>
                    r != null
                    && r.Tier == tier
                    && r.Context == context
                    && r.Source == source
                    && r.Time >= now.AddDays(-30)
                    && r.Time <= now
                    && r.Gpu >= 92
                    && r.Fps < r.Cap * .93
                )
                .GroupBy(r => r.Session)
                .Select(g => (Fps: g.Average(r => r.Fps), Latest: g.Max(r => r.Time)))
                .OrderByDescending(g => g.Latest)
                .Take(5)
                .ToArray();
            if (sessions.Length < 3)
                return null;
            var fps = sessions.Select(g => g.Fps).Order().ToArray();
            if (fps[^1] > fps[0] * 1.25)
                return null;
            return new(
                Math.Max(30, (int)(fps[fps.Length / 2] * .95 / 5) * 5),
                sessions.Length,
                sessions[0].Latest,
                sessions[^1].Latest.AddDays(30)
            );
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.WriteLine(error);
            return null;
        }
    }

    public static void Record(
        Title title,
        int tier,
        string session,
        Timing frame,
        int cap,
        int gpu,
        string context,
        string source
    )
    {
        if (
            string.IsNullOrEmpty(context)
            || string.IsNullOrEmpty(source)
            || !frame.Reliable
            || frame.Stutters > 1
            || frame.Fps < 30
            || frame.Fps > 500
            || frame.Fps > cap * 1.1
            || frame.Low < frame.Fps * .45
        )
            return;

        string path = PathFor(title);
        var previous = File.Exists(path) ? File.ReadAllLines(path) : [];
        var row = new FrameObservation(
            DateTime.UtcNow,
            context,
            source,
            tier,
            session,
            frame.Fps,
            cap,
            gpu,
            frame.Low
        );
        string temporary = path + ".tmp";
        File.WriteAllLines(temporary, previous.TakeLast(59).Append(JsonSerializer.Serialize(row)));
        File.Move(temporary, path, true);
    }
}
