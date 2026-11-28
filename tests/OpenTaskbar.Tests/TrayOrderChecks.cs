using OpenTaskbar.Models;
using OpenTaskbar.Services;

/// <summary>The background-apps button trails the strip until dragged, then keeps its saved slot.</summary>
internal static class TrayOrderChecks
{
    public static int Run()
    {
        var checks = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            checks++;
        }

        var settings = new DockSettings() with { ShowTrayButton = true, ShowRecycleBin = true };
        string[] saved = ["start", "app:a", "tray", "app:b"];
        Check(DockItemOrdering.ApplyPinnedGroups(saved, settings).SkipWhile(t => t != "app:a")
                .SequenceEqual(["app:a", "app:b", "tray", "bin"]),
            "Until it is dragged, the tray button must trail the strip before the Recycle Bin.");
        Check(DockItemOrdering.ApplyPinnedGroups(saved, settings with { TrayButtonFollowsOrder = true }).SkipWhile(t => t != "app:a")
                .SequenceEqual(["app:a", "tray", "app:b", "bin"]),
            "After a drag, the tray button must keep its saved slot.");
        Check(DockItemOrdering.ApplyPinnedGroups(["app:a", "app:b"], settings with { TrayButtonFollowsOrder = true })
                .SkipWhile(t => t != "app:a").SequenceEqual(["app:a", "app:b", "tray", "bin"]),
            "A followed order without a tray slot must still show the tray button at the end.");
        Check(!DockItemOrdering.ApplyPinnedGroups(saved, settings with { ShowTrayButton = false, TrayButtonFollowsOrder = true })
                .Contains("tray"),
            "A hidden tray button must not appear, wherever it was saved.");
        Check(!DockItemOrdering.IsFixedInPlace("tray") && DockItemOrdering.IsFixedInPlace("start") && DockItemOrdering.IsFixedInPlace("bin")
              && !DockItemOrdering.IsFixedInPlace("app:a"),
            "Only the leading shell buttons and the Recycle Bin must be fixed in place.");
        return checks;
    }
}
