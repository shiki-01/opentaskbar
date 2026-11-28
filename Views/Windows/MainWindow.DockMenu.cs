using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using OpenTaskbar.Services;

namespace OpenTaskbar;

/// <summary>
/// User-chosen items of the dock's background context menu. "Customize menu" lists every item with a check mark;
/// unchecked items are collapsed whenever the menu opens and the separators around them are tidied up. Holding Shift
/// while opening the menu shows every item once, and Settings → Dock lists them too, so nothing is ever lost.
/// </summary>
public partial class MainWindow
{
    /// <summary>Hides the items the user turned off and rebuilds the "Customize menu" check list.</summary>
    private void ApplyDockMenuCustomization(ContextMenu contextMenu)
    {
        if (FindMenuItem(contextMenu, DockMenuItems.CustomizeTag) is not { } customize) return;
        var hidden = _preferences.Current.HiddenDockMenuItems;
        // Shift is the escape hatch: everything the user hid shows up for this one opening.
        var revealAll = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

        if (_mirrorOf is not null) customize.Visibility = Visibility.Collapsed;
        else if (!DockMenuItems.IsHidden(hidden, DockMenuItems.CustomizeTag) || revealAll) customize.Visibility = Visibility.Visible;

        // Only collapse: other code decides when an item is relevant, and a hidden item must stay hidden.
        if (!revealAll)
        {
            foreach (var item in contextMenu.Items.OfType<MenuItem>())
            {
                if (DockMenuItems.IsHidden(hidden, item.Tag as string)) item.Visibility = Visibility.Collapsed;
            }
        }
        TidyDockMenuSeparators(contextMenu);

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
        // Hiding takes effect in the open menu at once. A shown item comes back the next time the menu opens, when
        // the code that decides whether it is relevant (a spacer, a widget, an icon) has run again.
        if (!hide) return;
        item.Visibility = Visibility.Collapsed;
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
