using OpenTaskbar.Services;

/// <summary>Pure checks for the Quick Settings control selection and the dock menu customization.</summary>
internal static class MenuAndQuickSettingsChecks
{
    public static int Run()
    {
        var checks = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            checks++;
        }

        // Quick Settings: null shows everything, unknown ids are ignored, order follows the dock.
        Check(QuickSettingsItems.Visible(null).SequenceEqual(QuickSettingsItems.All),
            "No selection must show every Quick Settings control.");
        Check(QuickSettingsItems.Visible(["BLUETOOTH", "wifi", "bogus"]).SequenceEqual([QuickSettingsItems.Wifi, QuickSettingsItems.Bluetooth]),
            "The selection must ignore case and unknown ids and keep dock order.");
        Check(QuickSettingsItems.Visible(["bogus"]).SequenceEqual(QuickSettingsItems.All),
            "A selection with nothing usable must fall back to every control.");

        // Wi-Fi and Bluetooth only, step by step from the default.
        IReadOnlyList<string>? selection = null;
        foreach (var id in new[] { QuickSettingsItems.NightLight, QuickSettingsItems.Networks, QuickSettingsItems.Cast,
                     QuickSettingsItems.WindowsPanel, QuickSettingsItems.More })
            selection = QuickSettingsItems.Toggle(selection, id, visible: false);
        Check(selection is not null && selection.SequenceEqual([QuickSettingsItems.Wifi, QuickSettingsItems.Bluetooth]),
            "Hiding the other controls must leave only Wi-Fi and Bluetooth.");
        selection = QuickSettingsItems.Toggle(selection, QuickSettingsItems.Bluetooth, visible: false);
        Check(QuickSettingsItems.Toggle(selection, QuickSettingsItems.Wifi, visible: false) is { } kept
              && kept.SequenceEqual([QuickSettingsItems.Wifi]),
            "The last visible control must not be hidden.");
        var all = QuickSettingsItems.All.Aggregate(selection, (current, id) => QuickSettingsItems.Toggle(current, id, visible: true));
        Check(all is null, "Showing every control again must store no selection.");
        Check(ReferenceEquals(QuickSettingsItems.Toggle(selection, "bogus", visible: false), selection),
            "Unknown controls must leave the selection unchanged.");

        // Dock menu: only hideable tags count, the list stays in menu order and empties to null.
        Check(DockMenuItems.Hideable.Contains("CustomizeDockMenu") && DockMenuItems.Hideable.Contains("RemoveWidgetMenu")
              && DockMenuItems.Hideable.Contains("SettingsMenu") && DockMenuItems.Hideable.Contains("ExitMenu"),
            "Every dock menu item, including Customize, Settings, Exit and contextual items, must be hideable.");
        Check(DockMenuItems.Entries.Select(entry => entry.Tag).Distinct(StringComparer.Ordinal).Count() == DockMenuItems.Entries.Count
              && DockMenuItems.Entries.All(entry => !string.IsNullOrWhiteSpace(entry.LabelKey)),
            "Menu entries must have unique tags and a label for Settings.");
        var hidden = DockMenuItems.Toggle(null, "SignOutMenu", hide: true);
        hidden = DockMenuItems.Toggle(hidden, "OpenLauncherMenu", hide: true);
        Check(hidden is not null && hidden.SequenceEqual(["OpenLauncherMenu", "SignOutMenu"]),
            "Hidden items must be stored in menu order.");
        Check(DockMenuItems.IsHidden(hidden, "SignOutMenu") && !DockMenuItems.IsHidden(hidden, "TaskManagerMenu")
              && !DockMenuItems.IsHidden(hidden, null),
            "Lookup must report exactly the hidden items.");
        Check(ReferenceEquals(DockMenuItems.Toggle(hidden, "NotAMenuItem", hide: true), hidden)
              && !DockMenuItems.IsHidden(["NotAMenuItem"], "NotAMenuItem"),
            "Unknown tags must never be hidden.");
        hidden = DockMenuItems.Toggle(hidden, "SignOutMenu", hide: false);
        hidden = DockMenuItems.Toggle(hidden, "OpenLauncherMenu", hide: false);
        Check(hidden is null, "Showing every item again must store no list.");

        // Separators: no leading, trailing or doubled lines once items are hidden.
        var sep = (true, true);
        static (bool, bool) Item(bool visible) => (false, visible);
        var tidy = DockMenuItems.SeparatorVisibility([Item(false), sep, Item(true), sep, Item(false), sep, Item(true), sep]);
        Check(tidy.SequenceEqual([false, false, true, true, false, false, true, false]),
            "Separators must only stand between visible items, once.");
        Check(DockMenuItems.SeparatorVisibility([sep, sep]).All(visible => !visible),
            "A menu of separators must show none.");
        Check(DockMenuItems.SeparatorVisibility([Item(true), sep, Item(true)]).SequenceEqual([true, true, true]),
            "A separator between two visible items must stay.");

        return checks;
    }
}
