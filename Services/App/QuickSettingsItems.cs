namespace OpenTaskbar.Services;

/// <summary>
/// Which controls the Quick Settings dock widget shows (<c>DockSettings.QuickSettingsItems</c>). A null list shows
/// every control, which is also how settings files written before this option behave. At least one control always
/// stays visible so the widget can never collapse into an empty card.
/// </summary>
public static class QuickSettingsItems
{
    public const string Wifi = "wifi";
    public const string Bluetooth = "bluetooth";
    public const string NightLight = "nightlight";
    public const string Networks = "networks";
    public const string Cast = "cast";
    public const string WindowsPanel = "windows-panel";
    public const string More = "more";

    /// <summary>Every control in dock order.</summary>
    public static IReadOnlyList<string> All { get; } = [Wifi, Bluetooth, NightLight, Networks, Cast, WindowsPanel, More];

    /// <summary>
    /// The controls to show, in dock order: unknown ids are dropped, duplicates removed, and an empty or null list
    /// means "all".
    /// </summary>
    public static IReadOnlyList<string> Visible(IReadOnlyList<string>? selected)
    {
        if (selected is null) return All;
        var chosen = All.Where(id => selected.Contains(id, StringComparer.OrdinalIgnoreCase)).ToArray();
        return chosen.Length == 0 ? All : chosen;
    }

    /// <summary>Whether <paramref name="id"/> is shown.</summary>
    public static bool IsVisible(IReadOnlyList<string>? selected, string id) =>
        Visible(selected).Contains(id, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The stored list after showing or hiding <paramref name="id"/>. Hiding the last visible control is refused
    /// (the list is returned unchanged); showing every control again stores null.
    /// </summary>
    public static IReadOnlyList<string>? Toggle(IReadOnlyList<string>? selected, string id, bool visible)
    {
        if (!All.Contains(id, StringComparer.OrdinalIgnoreCase)) return selected;
        var current = Visible(selected).ToList();
        if (visible)
        {
            if (!current.Contains(id, StringComparer.OrdinalIgnoreCase)) current.Add(id);
        }
        else
        {
            if (current.Count <= 1 && current.Contains(id, StringComparer.OrdinalIgnoreCase)) return selected;
            current.RemoveAll(item => string.Equals(item, id, StringComparison.OrdinalIgnoreCase));
        }

        var ordered = All.Where(item => current.Contains(item, StringComparer.OrdinalIgnoreCase)).ToArray();
        return ordered.Length == All.Count ? null : ordered;
    }
}
