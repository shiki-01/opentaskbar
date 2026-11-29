using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenTaskbar.Models;
using OpenTaskbar.Services;
using OpenTaskbar.Views;

namespace OpenTaskbar;

/// <summary>
/// Tinted app icons: a global tint from Settings and a per-app choice in the app's context menu ("Icon color":
/// follow the global tint, no tint, or an own color). Tinting runs last, after personal overrides and theme packs.
/// </summary>
public partial class MainWindow
{
    private const string IconTintMenuTag = "IconTintMenu";

    private static readonly ConditionalWeakTable<BitmapSource, Dictionary<string, BitmapSource>> s_tintedIcons = new();
    private DockApp? _iconTintMenuApp;

    /// <summary>The icon tinted for the first matching key, or the icon itself when that app is not tinted.</summary>
    private BitmapSource? ApplyIconTint(BitmapSource? icon, params string?[] keys)
    {
        if (icon is null) return null;
        var settings = _preferences.Current;
        var colorText = IconTint.ResolveColor(settings.IconTintColor, settings.IconTintOverrides, keys);
        if (colorText is null || IconTint.ParseColor(colorText) is not { } color) return icon;
        var strength = IconTint.Strength(settings.IconTintStrength);
        var brightness = IconTint.Brightness(settings.IconTintBrightness);
        var cacheKey = FormattableString.Invariant($"{colorText}|{strength:0.###}|{brightness:0.###}");
        var cache = s_tintedIcons.GetOrCreateValue(icon);
        lock (cache)
        {
            if (cache.TryGetValue(cacheKey, out var cached)) return cached;
        }
        var tinted = TintBitmap(icon, color, strength, brightness) ?? icon;
        lock (cache) cache[cacheKey] = tinted;
        return tinted;
    }

    private static BitmapSource? TintBitmap(BitmapSource source, (byte R, byte G, byte B) color, double strength, double brightness)
    {
        try
        {
            var straight = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            var stride = straight.PixelWidth * 4;
            var pixels = new byte[stride * straight.PixelHeight];
            straight.CopyPixels(pixels, stride, 0);
            IconTint.Apply(pixels, color, strength, brightness);
            var result = BitmapSource.Create(straight.PixelWidth, straight.PixelHeight, source.DpiX, source.DpiY,
                PixelFormats.Bgra32, null, pixels, stride);
            result.Freeze();
            return result;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NotSupportedException
            or System.Runtime.InteropServices.COMException)
        {
            AppLog.Warning($"Icon tint failed: {ex.Message}");
            return null;
        }
    }

    // ---- App context menu: "Icon color" ----

    /// <summary>Adds (once) the "Icon color" submenu to an app's context menu and checks the current choice.</summary>
    private void UpdateIconTintMenuItems(ContextMenu contextMenu)
    {
        _iconTintMenuApp = contextMenu.PlacementTarget is FrameworkElement { DataContext: DockApp app } ? app : null;
        var menu = FindMenuItem(contextMenu, IconTintMenuTag);
        if (menu is null)
        {
            if (_iconTintMenuApp is null) return;
            menu = new MenuItem { Header = UiText.Get("IconTintMenu"), Tag = IconTintMenuTag };
            if (TryFindResource("IconPalette") is { } paletteIcon) menu.Icon = paletteIcon;
            menu.Items.Add(CreateTintChoice("IconTintFollowGlobal", "follow"));
            menu.Items.Add(CreateTintChoice("IconTintNone", IconTint.NoTint));
            menu.Items.Add(CreateTintChoice("IconTintCustom", "custom"));
            // Sit right after "Change icon…"/"Restore original icon" when they are there.
            contextMenu.Items.Add(menu);
        }

        var visible = _iconTintMenuApp is not null && _mirrorOf is null;
        menu.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (!visible) return;
        var current = CurrentTintChoice(_iconTintMenuApp!);
        foreach (var item in menu.Items.OfType<MenuItem>())
            item.IsChecked = item.Tag as string == current;
    }

    private MenuItem CreateTintChoice(string labelKey, string choice)
    {
        var item = new MenuItem { Header = UiText.Get(labelKey), Tag = choice, IsCheckable = true };
        item.Click += IconTintChoice_Click;
        return item;
    }

    private string CurrentTintChoice(DockApp app)
    {
        var overrides = _preferences.Current.IconTintOverrides;
        foreach (var key in OverrideKeysFor(app))
        {
            if (key is null || overrides is null) continue;
            foreach (var (candidate, value) in overrides)
            {
                if (!string.Equals(candidate, key, StringComparison.OrdinalIgnoreCase)) continue;
                return string.Equals(value, IconTint.NoTint, StringComparison.OrdinalIgnoreCase) ? IconTint.NoTint : "custom";
            }
        }
        return "follow";
    }

    private void IconTintChoice_Click(object sender, RoutedEventArgs e)
    {
        if (_iconTintMenuApp is not { } app || sender is not MenuItem { Tag: string choice }) return;
        var key = app.DockKey;
        string? value = choice switch
        {
            IconTint.NoTint => IconTint.NoTint,
            "custom" => PickTintColor(IconTint.ResolveColor(_preferences.Current.IconTintColor,
                _preferences.Current.IconTintOverrides, OverrideKeysFor(app)) ?? "#3B82F6"),
            _ => null
        };
        if (choice == "custom" && value is null) return; // picker cancelled

        var overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (candidate, existing) in _preferences.Current.IconTintOverrides ?? new Dictionary<string, string>())
        {
            if (!OverrideKeysFor(app).Any(k => string.Equals(k, candidate, StringComparison.OrdinalIgnoreCase)))
                overrides[candidate] = existing;
        }
        if (value is not null) overrides[key] = value;

        var error = _preferences.Save(_preferences.Current with { IconTintOverrides = overrides.Count == 0 ? null : overrides });
        if (error is not null)
        {
            ReportError(error);
            return;
        }
        RefreshOverridableIcons();
    }

    /// <summary>Opens the color picker on <paramref name="initial"/>; returns "#RRGGBB" or null when cancelled.</summary>
    internal static string? PickTintColor(string initial, Window? owner = null)
    {
        var start = IconTint.ParseColor(initial) is { } c ? Color.FromRgb(c.R, c.G, c.B) : Colors.DodgerBlue;
        var picker = new ThemeBrushPicker(new SolidColorBrush(start));
        if (owner is not null) picker.Owner = owner;
        if (picker.ShowDialog() != true) return null;
        var picked = picker.Result switch
        {
            SolidColorBrush solid => solid.Color,
            LinearGradientBrush { GradientStops.Count: > 0 } gradient => gradient.GradientStops[0].Color,
            _ => (Color?)null
        };
        return picked is { } color ? IconTint.FormatColor(color.R, color.G, color.B) : null;
    }
}
