using System.Windows;
using System.Windows.Controls;
using OpenTaskbar.Services;

namespace OpenTaskbar;

/// <summary>
/// User-chosen items of the dock's background context menu. "Customize menu" lists every hideable item with a check
/// mark; unchecked items are collapsed whenever the menu opens and the separators around them are tidied up.
/// </summary>
public partial class MainWindow
{
    /// <summary>Hides the items the user turned off and rebuilds the "Customize menu" check list.</summary>
    private void ApplyDockMenuCustomization(ContextMenu contextMenu)
    {
        if (FindMenuItem(contextMenu, DockMenuItems.CustomizeTag) is not { } customize) return;
        var hidden = _preferences.Current.HiddenDockMenuItems;

        // Only collapse: other code decides when an item is relevant, and a hidden item must stay hidden.
        foreach (var item in contextMenu.Items.OfType<MenuItem>())
        {
            if (DockMenuItems.IsHidden(hidden, item.Tag as string)) item.Visibility = Visibility.Collapsed;
        }
        TidyDockMenuSeparators(contextMenu);

        customize.Visibility = _mirrorOf is null ? Visibility.Visible : Visibility.Collapsed;
        customize.Items.Clear();
        foreach (var item in contextMenu.Items.OfType<MenuItem>())
        {
            if (item.Tag is not string tag || !DockMenuItems.Hideable.Contains(tag, StringComparer.Ordinal)) continue;
            var check = new MenuItem
            {
                Header = item.Header,
                IsCheckable = true,
                IsChecked = !DockMenuItems.IsHidden(hidden, tag),
                StaysOpenOnClick = true
            };
            var target = item;
            check.Click += (_, _) => SetDockMenuItemHidden(contextMenu, target, tag, hide: !check.IsChecked);
            customize.Items.Add(check);
        }
    }

    private void SetDockMenuItemHidden(ContextMenu contextMenu, MenuItem item, string tag, bool hide)
    {
        var updated = DockMenuItems.Toggle(_preferences.Current.HiddenDockMenuItems, tag, hide);
        var error = _preferences.Save(_preferences.Current with { HiddenDockMenuItems = updated });
        if (error is not null)
        {
            ReportError(error);
            return;
        }
        // Reflect the change in the open menu. Showing an item again restores it; whether it is relevant right now
        // is decided again the next time the menu opens.
        item.Visibility = hide ? Visibility.Collapsed : Visibility.Visible;
        TidyDockMenuSeparators(contextMenu);
    }

    private static void TidyDockMenuSeparators(ContextMenu contextMenu)
    {
        var entries = contextMenu.Items.OfType<Control>().ToArray();
        var visibility = DockMenuItems.SeparatorVisibility(
            entries.Select(entry => (entry is Separator, entry.Visibility == Visibility.Visible)).ToArray());
        for (var i = 0; i < entries.Length; i++)
        {
            if (entries[i] is Separator separator)
                separator.Visibility = visibility[i] ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
