using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using OpenTaskbar.Services;
using OpenTaskbar.Views;

namespace OpenTaskbar;

/// <summary>
/// Flexible spacers: <c>spacer:&lt;id&gt;</c> dock items that absorb the free length of a full-width dock so the items
/// after a spacer are pushed to the far end (for example apps on the left, widgets on the right). Spacers are never
/// magnification targets; while magnified slots grow, the spacers give that length back so the strip does not overflow.
/// </summary>
public partial class MainWindow
{
    private readonly Dictionary<string, DockFlexSpacer> _flexSpacerElements = new(StringComparer.OrdinalIgnoreCase);
    private Point _flexSpacerDragStart;
    private DockFlexSpacer? _pressedFlexSpacer;

    /// <summary>Spacers currently placed in the dock strip, flexible and fixed.</summary>
    private IEnumerable<DockFlexSpacer> ActiveFlexSpacers => _dockItemElements.Values.OfType<DockFlexSpacer>();

    /// <summary>Placed spacers that absorb free length; fixed spacers are excluded.</summary>
    private IEnumerable<DockFlexSpacer> ActiveFlexibleSpacers => ActiveFlexSpacers.Where(spacer => spacer.IsFlexible);

    /// <summary>Total resting length of every flexible spacer along the dock axis.</summary>
    private double FlexSpacerRestTotal => ActiveFlexibleSpacers.Sum(spacer => spacer.RestLength);

    /// <summary>Total length the flexible spacers occupy right now (smaller than the rest total while magnified).</summary>
    private double FlexSpacerCurrentTotal => ActiveFlexibleSpacers.Sum(spacer => spacer.CurrentLength);

    /// <summary>Returns the cached element for a spacer token, creating it on first use.</summary>
    private DockFlexSpacer GetOrCreateFlexSpacerElement(string token)
    {
        var fixedWidth = DockFlexSpacerLayout.FixedWidth(_preferences.Current.FixedSpacerWidths, token);
        if (_flexSpacerElements.TryGetValue(token, out var existing))
        {
            existing.FixedLength = fixedWidth;
            existing.ShowsHoverOutline = !_preferences.Current.LockNonAppItems;
            return existing;
        }

        var spacer = new DockFlexSpacer(token)
        {
            ContextMenu = (ContextMenu)FindResource("DockContextMenu"),
            FixedLength = fixedWidth,
            ShowsHoverOutline = !_preferences.Current.LockNonAppItems
        };
        spacer.PreviewMouseLeftButtonDown += FlexSpacer_PreviewMouseLeftButtonDown;
        spacer.PreviewMouseLeftButtonUp += FlexSpacer_PreviewMouseLeftButtonUp;
        spacer.PreviewMouseMove += FlexSpacer_PreviewMouseMove;
        _flexSpacerElements[token] = spacer;
        return spacer;
    }

    /// <summary>
    /// Gives every flexible spacer zero length (used whenever the dock is not full-width); fixed spacers keep their
    /// width in every mode.
    /// </summary>
    private void CollapseFlexSpacers()
    {
        foreach (var spacer in ActiveFlexSpacers) spacer.SetRestLength(spacer.FixedLength ?? 0, IsVertical);
    }

    /// <summary>
    /// Shares the free length of a full-width dock between the spacers. The free length is the apps viewport
    /// (bounded by both its MaxWidth/MaxHeight and the star column/row it sits in) minus the natural length of the
    /// strip without spacers. An overflowing strip has no free length, so the spacers collapse and scrolling works
    /// exactly as it does without them.
    /// </summary>
    private void UpdateFlexSpacerExtents()
    {
        if (!ActiveFlexSpacers.Any()) return;

        var vertical = IsVertical;
        if (!IsFullWidth)
        {
            CollapseFlexSpacers();
            return;
        }

        // Fixed spacers are ordinary content: give them their width first so the strip is measured with it.
        // Flexible spacers keep their current length here and are subtracted below. Resetting them to zero first
        // would change the strip's size on every fit, raise SizeChanged, schedule another fit and never settle.
        foreach (var fixedSpacer in ActiveFlexSpacers.Where(spacer => !spacer.IsFlexible))
            fixedSpacer.SetRestLength(fixedSpacer.FixedLength ?? 0, vertical);
        var spacers = ActiveFlexibleSpacers.ToList();
        if (spacers.Count == 0) return;

        DockScrollViewer.UpdateLayout();
        var current = spacers.Sum(spacer => spacer.CurrentLength);
        DockContents.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var natural = (vertical ? DockContents.DesiredSize.Height : DockContents.DesiredSize.Width) - current;

        double viewport;
        if (vertical)
        {
            var margin = DockScrollViewer.Margin;
            var padding = DockScrollViewer.Padding;
            var row = DockLayoutRoot.RowDefinitions.Count > 1 ? DockLayoutRoot.RowDefinitions[1].ActualHeight : 0;
            var bound = row > 0 ? row - margin.Top - margin.Bottom : double.PositiveInfinity;
            viewport = Math.Min(DockScrollViewer.MaxHeight, bound) - padding.Top - padding.Bottom;
        }
        else
        {
            var margin = DockScrollViewer.Margin;
            var padding = DockScrollViewer.Padding;
            var column = AppsColumn.ActualWidth;
            var bound = column > 0 ? column - margin.Left - margin.Right : double.PositiveInfinity;
            viewport = Math.Min(DockScrollViewer.MaxWidth, bound) - padding.Left - padding.Right;
        }

        var lengths = DockFlexSpacerLayout.Distribute(viewport - natural, spacers.Count);
        for (var i = 0; i < spacers.Count; i++) spacers[i].SetRestLength(lengths[i], vertical);
    }

    /// <summary>
    /// Takes the length magnified slots currently occupy beyond their rest size back from the spacers, so the
    /// strip keeps its resting extent and the items after a spacer stay anchored to the far end. The magnification
    /// budget on a dock with spacers equals their rest total, so the give-back always covers the growth.
    /// </summary>
    private void ShrinkFlexSpacersForAppliedSlots()
    {
        var spacers = ActiveFlexibleSpacers.ToList();
        if (spacers.Count == 0) return;
        // Use the slot sizes actually written (sub-pixel writes are skipped), so the strip length stays exact.
        var slotGrowth = 0.0;
        foreach (var target in _magnificationTargets)
        {
            if (_appliedSlotSizes.TryGetValue(target.Button, out var applied))
                slotGrowth += Math.Max(0.0, applied - target.BaseSize);
        }
        var lengths = DockFlexSpacerLayout.Shrink(spacers.Select(spacer => spacer.RestLength).ToArray(), slotGrowth);
        for (var i = 0; i < spacers.Count; i++) spacers[i].ApplyLength(lengths[i]);
    }

    /// <summary>Returns every spacer to its resting length once magnification overrides are cleared.</summary>
    private void RestoreFlexSpacers()
    {
        foreach (var spacer in ActiveFlexSpacers) spacer.RestoreRestLength();
    }

    // ---- Drag to reorder ----

    private void FlexSpacer_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not DockFlexSpacer spacer) return;
        _pressedFlexSpacer = spacer;
        _flexSpacerDragStart = e.GetPosition(DockContents);
    }

    private void FlexSpacer_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e) => _pressedFlexSpacer = null;

    private void FlexSpacer_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _pressedFlexSpacer is null
            || !ReferenceEquals(sender, _pressedFlexSpacer) || _preferences.Current.LockNonAppItems)
        {
            return;
        }

        var diff = _flexSpacerDragStart - e.GetPosition(DockContents);
        if (Math.Abs(diff.X) <= SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(diff.Y) <= SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        var spacer = _pressedFlexSpacer;
        _pressedFlexSpacer = null;
        if (Mouse.Captured is UIElement captured) captured.ReleaseMouseCapture();
        ResetMagnification(immediate: true);
        e.Handled = true;
        try
        {
            // The token travels as a plain string, the same channel the movable shell buttons use.
            DragDrop.DoDragDrop(spacer, spacer.Token, DragDropEffects.Move);
        }
        finally
        {
            CancelLiveDrag();
        }
    }

    // ---- Dock context menu ----

    /// <summary>Shows "Remove spacer" only on a spacer and "Remove all spacers" only while any spacer is saved.</summary>
    private void UpdateFlexSpacerMenuItems(ContextMenu contextMenu)
    {
        var spacer = _contextTargetElement as DockFlexSpacer;
        var onSpacer = spacer is not null;
        var anySaved = (_preferences.Current.DockItemOrder ?? []).Any(DockFlexSpacerLayout.IsSpacerToken);
        SetMenuItemVisibility(contextMenu, "AddFlexSpacerMenu", _mirrorOf is null);
        SetMenuItemVisibility(contextMenu, "AddFixedSpacerMenu", _mirrorOf is null);
        SetMenuItemVisibility(contextMenu, "RemoveFlexSpacerMenu", onSpacer);
        SetMenuItemVisibility(contextMenu, "SetSpacerWidthMenu", onSpacer && _mirrorOf is null);
        SetMenuItemVisibility(contextMenu, "MakeSpacerFlexibleMenu", spacer is { IsFlexible: false } && _mirrorOf is null);
        SetMenuItemVisibility(contextMenu, "RemoveAllFlexSpacersMenu", anySaved && !onSpacer);
        if (FindMenuItem(contextMenu, "LockItemsMenu") is { } lockItem) lockItem.IsChecked = _preferences.Current.LockNonAppItems;
    }

    private void AddFlexSpacer_Click(object sender, RoutedEventArgs e)
    {
        var order = BuildEffectiveDockOrder();
        var token = DockFlexSpacerLayout.NextSpacerToken(order);
        SaveFlexSpacerOrder(DockFlexSpacerLayout.InsertSpacer(order, token, DockItemOrdering.PinnedLeadTokens));
    }

    /// <summary>Adds a spacer that keeps a fixed width (DockFlexSpacerLayout.DefaultFixedWidth) in every layout.</summary>
    private void AddFixedSpacer_Click(object sender, RoutedEventArgs e)
    {
        var order = BuildEffectiveDockOrder();
        var token = DockFlexSpacerLayout.NextSpacerToken(order);
        var tokens = DockFlexSpacerLayout.InsertSpacer(order, token, DockItemOrdering.PinnedLeadTokens);
        SaveFlexSpacerOrder(tokens, DockFlexSpacerLayout.WithFixedWidth(
            _preferences.Current.FixedSpacerWidths, tokens, token, (int)DockFlexSpacerLayout.DefaultFixedWidth));
    }

    /// <summary>Asks for a width and makes the right-clicked spacer fixed at it.</summary>
    private void SetSpacerWidth_Click(object sender, RoutedEventArgs e)
    {
        var target = (sender as MenuItem)?.Parent is ContextMenu menu ? menu.PlacementTarget : null;
        if ((target ?? _contextTargetElement) is not DockFlexSpacer spacer) return;
        var current = spacer.FixedLength ?? DockFlexSpacerLayout.DefaultFixedWidth;
        var text = TextPrompt.Ask(UiText.Get("SetSpacerWidth"), UiText.Get("SpacerWidthPrompt"),
            ((int)current).ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (text is null) return;
        if (DockFlexSpacerLayout.ParseFixedWidth(text) is not { } width)
        {
            ReportError(UiText.Get("SpacerWidthPrompt"));
            return;
        }
        var order = BuildEffectiveDockOrder();
        SaveFlexSpacerOrder(order, DockFlexSpacerLayout.WithFixedWidth(_preferences.Current.FixedSpacerWidths, order, spacer.Token, width));
    }

    /// <summary>Turns the right-clicked fixed spacer back into a flexible one.</summary>
    private void MakeSpacerFlexible_Click(object sender, RoutedEventArgs e)
    {
        var target = (sender as MenuItem)?.Parent is ContextMenu menu ? menu.PlacementTarget : null;
        if ((target ?? _contextTargetElement) is not DockFlexSpacer spacer) return;
        var order = BuildEffectiveDockOrder();
        SaveFlexSpacerOrder(order, DockFlexSpacerLayout.WithFixedWidth(_preferences.Current.FixedSpacerWidths, order, spacer.Token, null));
    }

    /// <summary>Locks or unlocks dragging of widgets and spacers (app icons stay movable).</summary>
    private void LockItems_Click(object sender, RoutedEventArgs e)
    {
        var locked = (sender as MenuItem)?.IsChecked ?? !_preferences.Current.LockNonAppItems;
        var error = _preferences.Save(_preferences.Current with { LockNonAppItems = locked });
        if (error is not null)
        {
            ReportError(error);
            return;
        }
        foreach (var spacer in ActiveFlexSpacers) spacer.ShowsHoverOutline = !locked;
    }

    private void RemoveFlexSpacer_Click(object sender, RoutedEventArgs e)
    {
        var target = (sender as MenuItem)?.Parent is ContextMenu menu ? menu.PlacementTarget : null;
        if ((target ?? _contextTargetElement) is not DockFlexSpacer spacer) return;
        SaveFlexSpacerOrder(DockFlexSpacerLayout.RemoveSpacers(BuildEffectiveDockOrder(), spacer.Token));
    }

    private void RemoveAllFlexSpacers_Click(object sender, RoutedEventArgs e) =>
        SaveFlexSpacerOrder(DockFlexSpacerLayout.RemoveSpacers(BuildEffectiveDockOrder()));

    private void SaveFlexSpacerOrder(IReadOnlyList<string> tokens) =>
        SaveFlexSpacerOrder(tokens, DockFlexSpacerLayout.WithFixedWidth(_preferences.Current.FixedSpacerWidths, tokens, "", null));

    private void SaveFlexSpacerOrder(IReadOnlyList<string> tokens, IReadOnlyDictionary<string, int>? fixedWidths)
    {
        var settings = _preferences.Current;
        var sameOrder = settings.DockItemOrder is { } saved && saved.SequenceEqual(tokens, StringComparer.OrdinalIgnoreCase);
        var sameWidths = (settings.FixedSpacerWidths?.Count ?? 0) == (fixedWidths?.Count ?? 0)
            && (fixedWidths ?? new Dictionary<string, int>()).All(pair =>
                DockFlexSpacerLayout.FixedWidth(settings.FixedSpacerWidths, pair.Key) == pair.Value);
        if (sameOrder && sameWidths) return;
        _suspendDockPreferenceApply = true;
        try
        {
            var error = _preferences.Save(settings with { DockItemOrder = tokens, FixedSpacerWidths = fixedWidths });
            if (error is not null)
            {
                ReportError(error);
                return;
            }
            foreach (var stale in _flexSpacerElements.Keys.Where(key => !tokens.Contains(key, StringComparer.OrdinalIgnoreCase)).ToList())
                _flexSpacerElements.Remove(stale);
            RebuildDockOrder();
            ResizeDockToContent();
            _replacementSession?.RefreshPosition();
        }
        finally
        {
            _suspendDockPreferenceApply = false;
        }
    }
}
