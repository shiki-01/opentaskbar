using System.Windows;
using System.Windows.Controls;
using OpenTaskbar.Services;

namespace OpenTaskbar;

/// <summary>
/// Settings → Dock → Context menu: one check box per dock menu item. This is the way back for items hidden from the
/// dock menu, including "Customize menu", Settings and Exit themselves.
/// </summary>
public partial class SettingsWindow
{
    private bool _dockMenuItemsHooked;
    private bool _updatingDockMenuItems;

    private void DockMenuItemsGrid_Loaded(object sender, RoutedEventArgs e)
    {
        if (!_dockMenuItemsHooked)
        {
            _dockMenuItemsHooked = true;
            _preferences.Changed += DockMenuItems_PreferencesChanged;
            Closed += (_, _) => _preferences.Changed -= DockMenuItems_PreferencesChanged;
        }
        PopulateDockMenuItems();
    }

    private void DockMenuItems_PreferencesChanged(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(new Action(SyncDockMenuItems));

    private void PopulateDockMenuItems()
    {
        DockMenuItemsGrid.Children.Clear();
        foreach (var (tag, labelKey) in DockMenuItems.Entries)
        {
            var box = new CheckBox
            {
                Content = Label(labelKey),
                Tag = tag,
                Margin = new Thickness(0, 3, 12, 3),
                VerticalAlignment = VerticalAlignment.Center
            };
            box.SetResourceReference(StyleProperty, "SettingsCheckbox");
            box.Checked += DockMenuItem_Toggled;
            box.Unchecked += DockMenuItem_Toggled;
            DockMenuItemsGrid.Children.Add(box);
        }
        SyncDockMenuItems();
    }

    /// <summary>Mirrors the saved choice into the check boxes without saving again.</summary>
    private void SyncDockMenuItems()
    {
        _updatingDockMenuItems = true;
        try
        {
            var hidden = _preferences.Current.HiddenDockMenuItems;
            foreach (var box in DockMenuItemsGrid.Children.OfType<CheckBox>())
                box.IsChecked = !DockMenuItems.IsHidden(hidden, box.Tag as string);
        }
        finally
        {
            _updatingDockMenuItems = false;
        }
    }

    private void DockMenuItem_Toggled(object sender, RoutedEventArgs e)
    {
        // These boxes save on their own. Stop the event here so the window-wide PreferenceEdited auto-save does not
        // also run, which would save on every sync (opening Settings included).
        e.Handled = true;
        if (_updatingDockMenuItems || sender is not CheckBox { Tag: string tag } box) return;
        var updated = DockMenuItems.Toggle(_preferences.Current.HiddenDockMenuItems, tag, hide: box.IsChecked != true);
        if (_preferences.Save(_preferences.Current with { HiddenDockMenuItems = updated }) is { } error)
        {
            AppLog.ReportError(error);
            SyncDockMenuItems();
        }
    }

    private static string Label(string key) => key.StartsWith(DockMenuItems.FjordLabelPrefix, StringComparison.Ordinal)
        ? FjordFilesText.Get(key[DockMenuItems.FjordLabelPrefix.Length..])
        : UiText.Get(key);
}
