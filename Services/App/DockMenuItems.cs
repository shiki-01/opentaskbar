namespace OpenTaskbar.Services;

/// <summary>
/// Which items of the dock's background context menu the user hid (<c>DockSettings.HiddenDockMenuItems</c>).
/// Items are identified by their menu item <c>Tag</c>. Every item can be hidden, including Settings, Exit and the
/// customization submenu itself; Settings → Dock → Context menu always lists them again, and holding Shift while
/// opening the menu shows every item for that one time.
/// </summary>
public static class DockMenuItems
{
    /// <summary>Tag of the submenu that lists the items below with check marks.</summary>
    public const string CustomizeTag = "CustomizeDockMenu";

    /// <summary>Prefix of a label key that lives in the Fjord Files catalog instead of UiText.</summary>
    public const string FjordLabelPrefix = "fjord:";

    /// <summary>Every hideable item in menu order, with the localization key of its label.</summary>
    public static IReadOnlyList<(string Tag, string LabelKey)> Entries { get; } =
    [
        ("OpenLauncherMenu", "OpenLauncher"), ("PinApplicationMenu", "PinApplication"), ("AddStackMenu", "AddStack"),
        ("NewGroup", "NewGroup"), ("AddFlexSpacerMenu", "AddFlexSpacer"), ("AddFixedSpacerMenu", "AddFixedSpacer"),
        ("ProfilesMenu", "Profiles"), ("FocusModeMenu", "FocusMode"), ("LockItemsMenu", "LockDockItems"),
        ("UpdateMenu", "CheckForUpdates"), ("TaskManagerMenu", "TaskManager"), ("FjordFilesMenu", FjordLabelPrefix + "Title"),
        ("OpenFileExplorerMenu", "OpenFileExplorer"), ("OpenRunDialogMenu", "OpenRunDialog"), ("OpenTerminalMenu", "OpenTerminal"),
        ("OpenTerminalAdminMenu", "OpenTerminalAdmin"), ("OpenDeviceManagerMenu", "OpenDeviceManager"),
        ("OpenDiskManagementMenu", "OpenDiskManagement"), ("OpenComputerManagementMenu", "OpenComputerManagement"),
        ("OpenEventViewerMenu", "OpenEventViewer"), ("OpenNetworkConnectionsMenu", "OpenNetworkConnections"),
        ("LockWorkstationMenu", "LockWorkstation"), ("SignOutMenu", "SignOut"), ("RestartComputerMenu", "RestartComputer"),
        ("ShutDownComputerMenu", "ShutDownComputer"), ("SettingsMenu", "Settings"), (CustomizeTag, "CustomizeDockMenu"),
        ("RemoveWidgetMenu", "RemoveWidget"), ("RemoveFlexSpacerMenu", "RemoveFlexSpacer"), ("SetSpacerWidthMenu", "SetSpacerWidth"),
        ("MakeSpacerFlexibleMenu", "MakeSpacerFlexible"), ("RemoveAllFlexSpacersMenu", "RemoveAllFlexSpacers"),
        ("ChangeIconMenu", "ChangeIcon"), ("ResetIconMenu", "ResetIcon"), ("ExitMenu", "Exit")
    ];

    /// <summary>Every hideable item, in menu order.</summary>
    public static IReadOnlyList<string> Hideable { get; } = Entries.Select(entry => entry.Tag).ToArray();

    /// <summary>Whether <paramref name="tag"/> is hidden by the user.</summary>
    public static bool IsHidden(IReadOnlyList<string>? hidden, string? tag) =>
        tag is not null && hidden is not null
        && Hideable.Contains(tag, StringComparer.Ordinal)
        && hidden.Contains(tag, StringComparer.Ordinal);

    /// <summary>
    /// The stored list after hiding or showing <paramref name="tag"/>, in menu order; null when nothing is hidden.
    /// Tags that cannot be hidden leave the list unchanged.
    /// </summary>
    public static IReadOnlyList<string>? Toggle(IReadOnlyList<string>? hidden, string tag, bool hide)
    {
        if (!Hideable.Contains(tag, StringComparer.Ordinal)) return hidden;
        var set = new HashSet<string>(hidden?.Where(item => Hideable.Contains(item, StringComparer.Ordinal)) ?? [], StringComparer.Ordinal);
        if (hide) set.Add(tag);
        else set.Remove(tag);
        var ordered = Hideable.Where(set.Contains).ToArray();
        return ordered.Length == 0 ? null : ordered;
    }

    /// <summary>
    /// Separator visibility for a menu whose items may be hidden: a separator is shown only when a visible item
    /// comes before it (since the last shown separator) and another visible item comes after it, so hiding items
    /// never leaves doubled, leading or trailing lines. Non-separator entries keep their visibility.
    /// </summary>
    public static bool[] SeparatorVisibility(IReadOnlyList<(bool IsSeparator, bool Visible)> entries)
    {
        var result = new bool[entries.Count];
        var itemSinceLastSeparator = false;
        for (var i = 0; i < entries.Count; i++)
        {
            var (isSeparator, visible) = entries[i];
            if (!isSeparator)
            {
                result[i] = visible;
                if (visible) itemSinceLastSeparator = true;
                continue;
            }

            var itemAfter = false;
            for (var j = i + 1; j < entries.Count; j++)
            {
                if (entries[j].IsSeparator) continue;
                if (entries[j].Visible) { itemAfter = true; break; }
            }
            result[i] = itemSinceLastSeparator && itemAfter;
            if (result[i]) itemSinceLastSeparator = false;
        }
        return result;
    }
}
