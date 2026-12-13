using System;
using System.IO;
using System.Linq;

namespace KvoStava;

internal static partial class Desktop
{
    static void CheckGameIntelligence(Action<bool, string> check)
    {
        var title = new Title(
            "Timing fixture",
            "timing-fixture",
            "Fixture",
            237,
            165,
            90,
            8,
            "file"
        );
        var starting = new Policy(title) { Measure = true, Learn = true };
        var profiles = Enum.GetValues<GameIntent>()
            .Select(i => starting.ForIntent(title, i))
            .ToArray();
        check(
            profiles.Length == 6 && profiles.Select(p => p.Intent).Distinct().Count() == 6,
            "six profiles"
        );
        check(
            profiles.All(p => p.Min <= p.Top && p.Top <= DisplayInventory.Ceiling && p.Measure)
                && profiles.Single(p => p.Intent == GameIntent.Quiet) is { Top: <= 75, Eco: true }
                && profiles.Single(p => p.Intent == GameIntent.Picture)
                    is { Top: <= 90, Protect: true }
                && profiles.Single(p => p.Intent == GameIntent.Fast).Protect == false,
            "profile constraints and opt-in preserved"
        );
        var picture = starting.ForIntent(title, GameIntent.Picture);
        picture.Save(title);
        check(Policy.Load(title).Intent == GameIntent.Picture, "persist profile intent");
        var environment = new FrameEnvironment("timing fixture");
        string key = environment.LearningKey(starting);
        check(
            key != environment.LearningKey(picture),
            "invalidate cap learning after profile changes"
        );
        string path = History.PathFor(title);
        File.WriteAllText(path, "old|unmatched|format\n");
        var timing = new Timing
        {
            Reliable = true,
            Fps = 82,
            Low = 70,
            Seconds = 10,
            P99 = 21,
        };
        for (int i = 0; i < 3; i++)
            History.Record(title, 0, "same session", timing, 120, 97, key, "fixture");
        check(History.Suggest(title, 0, key, "fixture") == null, "one session cannot learn a cap");
        History.Record(title, 0, "session two", timing, 120, 97, key, "fixture");
        History.Record(title, 0, "session three", timing, 120, 97, key, "fixture");
        check(
            History.Suggest(title, 0, key, "fixture") is { Sessions: 3, Cap: 75 },
            "matched frame learning"
        );
        check(
            History.Suggest(title, 0, key, "different tool") == null
                && History.Suggest(title, 0, environment.LearningKey(picture), "fixture") == null,
            "different source and settings never reuse a learned cap"
        );
        var measured = new SessionFrames(
            title.ID,
            title.Name,
            DateTime.UtcNow,
            key,
            "fixture",
            GameIntent.Auto,
            120,
            2,
            20,
            84,
            70,
            21
        );
        var prior = measured with { Time = measured.Time.AddDays(-1), Fps = 80, Cap = 144 };
        check(
            measured.Compare([prior]).Contains("Sampled FPS 80 → 84"),
            "matched session comparison"
        );
        check(
            measured.Compare([prior with { Context = "changed driver" }]).Contains("needs two"),
            "reject incompatible session comparison"
        );
        check(
            TileReadiness(
                    new Title("Unknown", "unknown", "", 120, 90, 60, 0, "advice"),
                    new Meter { Capacity = 8, Free = 3 }
                )
                .Contains("unknown"),
            "unprofiled title has no fabricated memory requirement"
        );
    }
}
