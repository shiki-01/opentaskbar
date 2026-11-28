using OpenTaskbar.Services;

/// <summary>Pure checks for flexible dock spacers: tokens, insertion, equal sharing and magnification give-back.</summary>
internal static class FlexSpacerChecks
{
    public static int Run()
    {
        var checks = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            checks++;
        }

        static bool Near(double a, double b) => Math.Abs(a - b) < 1e-6;

        // Tokens.
        Check(DockFlexSpacerLayout.IsSpacerToken("spacer:1") && DockFlexSpacerLayout.IsSpacerToken("SPACER:abc"),
            "Spacer tokens must be recognised case-insensitively.");
        Check(!DockFlexSpacerLayout.IsSpacerToken("spacer:") && !DockFlexSpacerLayout.IsSpacerToken("app:spacer:1")
              && !DockFlexSpacerLayout.IsSpacerToken(null),
            "Only spacer:<id> tokens with an id are spacers.");
        Check(DockFlexSpacerLayout.NextSpacerToken(["app:A", "widget:Clock"]) == "spacer:1",
            "The first spacer must be spacer:1.");
        Check(DockFlexSpacerLayout.NextSpacerToken(["spacer:1", "spacer:3"]) == "spacer:2",
            "A new spacer must reuse the smallest free id so tokens stay unique.");

        // Insertion: after the last launcher item, before widgets and the trailing pinned group.
        string[] lead = ["start", "search"];
        Check(DockFlexSpacerLayout.InsertSpacer(
                    ["start", "app:A", "stack:C:\\Docs", "widget:Clock", "tray", "bin"], "spacer:1", lead)
                .SequenceEqual(["start", "app:A", "stack:C:\\Docs", "spacer:1", "widget:Clock", "tray", "bin"]),
            "A new spacer must separate the launcher items from the widgets.");
        Check(DockFlexSpacerLayout.InsertSpacer(["start", "search", "widget:Clock", "tray"], "spacer:1", lead)
                .SequenceEqual(["start", "search", "spacer:1", "widget:Clock", "tray"]),
            "Without launcher items a spacer must follow the leading shell buttons.");
        Check(DockFlexSpacerLayout.InsertSpacer(["widget:Clock"], "spacer:1", lead)
                .SequenceEqual(["spacer:1", "widget:Clock"]),
            "Without launcher items or shell buttons a spacer must lead the strip.");
        Check(DockFlexSpacerLayout.InsertSpacer(["app:A", "spacer:1"], "spacer:1", lead)
                .SequenceEqual(["app:A", "spacer:1"]),
            "Inserting an existing spacer token must not duplicate it.");

        // Removal.
        string[] withSpacers = ["app:A", "spacer:1", "app:B", "spacer:2", "widget:Clock"];
        Check(DockFlexSpacerLayout.RemoveSpacers(withSpacers, "SPACER:1")
                .SequenceEqual(["app:A", "app:B", "spacer:2", "widget:Clock"]),
            "Removing one spacer must keep the others.");
        Check(DockFlexSpacerLayout.RemoveSpacers(withSpacers).SequenceEqual(["app:A", "app:B", "widget:Clock"]),
            "Removing all spacers must keep every other item in order.");

        // Spacers reorder like any other visible item and keep their slot while hidden (zero length).
        Check(DockItemOrdering.MoveVisibleItem(withSpacers, withSpacers, "spacer:1", 4)
                .SequenceEqual(["app:A", "app:B", "spacer:2", "spacer:1", "widget:Clock"]),
            "A dragged spacer must land at the drop index.");
        Check(DockItemOrdering.MoveVisibleItem(withSpacers, ["app:A", "app:B", "widget:Clock"], "widget:Clock", 0)
                .SequenceEqual(["widget:Clock", "spacer:1", "app:A", "spacer:2", "app:B"]),
            "Zero-length spacers must keep their saved slots when other items move.");

        // Equal sharing of the free length.
        var single = DockFlexSpacerLayout.Distribute(812.6, 1);
        Check(single.Length == 1 && Near(single[0], 812), "One spacer must take the whole floored free length.");
        var shared = DockFlexSpacerLayout.Distribute(100, 3);
        Check(shared.SequenceEqual([34.0, 33.0, 33.0]) && Near(shared.Sum(), 100),
            "Several spacers must share the free length equally, leftover DIPs going to the first ones.");
        var even = DockFlexSpacerLayout.Distribute(300.9, 2);
        Check(even.SequenceEqual([150.0, 150.0]), "An evenly divisible free length must split exactly.");
        Check(DockFlexSpacerLayout.Distribute(-40, 2).All(length => length == 0),
            "An overflowing strip must give every spacer zero length.");
        Check(DockFlexSpacerLayout.Distribute(0.6, 2).All(length => length == 0)
              && DockFlexSpacerLayout.Distribute(double.NaN, 2).All(length => length == 0)
              && DockFlexSpacerLayout.Distribute(double.PositiveInfinity, 2).All(length => length == 0),
            "Sub-pixel or invalid free lengths must give zero-length spacers.");
        Check(DockFlexSpacerLayout.Distribute(500, 0).Length == 0, "No spacers must give no lengths.");
        Check(DockFlexSpacerLayout.Distribute(1e6 + 0.5, 7).Sum() <= 1e6 + 0.5,
            "Shared lengths must never exceed the free length, or scroll indicators would appear.");

        // Magnification takes length back from the spacers, evenly and never below zero.
        var shrunk = DockFlexSpacerLayout.Shrink([100, 100], 30);
        Check(Near(shrunk[0], 85) && Near(shrunk[1], 85), "Slot growth must be taken evenly from every spacer.");
        var uneven = DockFlexSpacerLayout.Shrink([10, 100], 50);
        Check(Near(uneven[0], 0) && Near(uneven[1], 60) && Near(10 + 100 - uneven.Sum(), 50),
            "A spacer that runs out must stay at zero while the others absorb the rest.");
        var exhausted = DockFlexSpacerLayout.Shrink([20, 30], 500);
        Check(exhausted.All(length => length == 0), "Growth beyond the spacer total must leave the spacers at zero.");
        var untouched = DockFlexSpacerLayout.Shrink([40, 60], 0);
        Check(untouched.SequenceEqual([40.0, 60.0]), "No growth must keep the resting lengths.");
        Check(DockFlexSpacerLayout.Shrink([40, -5, double.NaN], double.NaN).SequenceEqual([40.0, 0.0, 0.0]),
            "Invalid rest lengths and growth must be treated as zero.");

        // The give-back must keep the strip length constant: rest + growth - taken == rest while spacers suffice.
        double[] rest = [37, 211, 5];
        foreach (var growth in new[] { 0.3, 12.0, 47.5, 200.0, 252.9 })
        {
            var lengths = DockFlexSpacerLayout.Shrink(rest, growth);
            Check(Near(rest.Sum() - lengths.Sum(), Math.Min(growth, rest.Sum())),
                $"Spacers must give back exactly the slot growth ({growth} DIP) up to their total length.");
        }

        return checks;
    }
}
