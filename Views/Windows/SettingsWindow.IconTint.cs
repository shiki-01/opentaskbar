using System.Globalization;
using System.Windows;
using System.Windows.Media;
using OpenTaskbar.Services;

namespace OpenTaskbar;

/// <summary>
/// Settings → Dock → Icon tint: turn tinting on, pick the color and the strength. Each change is saved at once;
/// the dock reloads its icons when preferences change. Apps choose their own color (or none) in their context menu.
/// </summary>
public partial class SettingsWindow
{
    private const string DefaultTintColor = "#3B82F6";
    private bool _syncingIconTint;
    private string _lastTintColor = DefaultTintColor;

    private void IconTintEnabledBox_Loaded(object sender, RoutedEventArgs e) => SyncIconTint();

    private void SyncIconTint()
    {
        _syncingIconTint = true;
        try
        {
            var settings = _preferences.Current;
            if (IconTint.ParseColor(settings.IconTintColor) is not null) _lastTintColor = settings.IconTintColor!;
            IconTintEnabledBox.IsChecked = settings.IconTintColor is not null;
            IconTintStrengthSlider.Value = Math.Round(IconTint.Strength(settings.IconTintStrength) * 100);
            IconTintStrengthValue.Text = Math.Round(IconTintStrengthSlider.Value).ToString(CultureInfo.InvariantCulture) + "%";
            IconTintBrightnessSlider.Value = Math.Round(IconTint.Brightness(settings.IconTintBrightness) * 100);
            IconTintBrightnessValue.Text = FormatSigned(IconTintBrightnessSlider.Value);
            var color = IconTint.ParseColor(_lastTintColor)!.Value;
            IconTintSwatch.Background = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
        }
        finally
        {
            _syncingIconTint = false;
        }
    }

    private void IconTintEnabledBox_Changed(object sender, RoutedEventArgs e)
    {
        // Saved here; keep the window-wide PreferenceEdited auto-save out of it (it would also fire on sync).
        e.Handled = true;
        if (_syncingIconTint) return;
        SaveIconTint(IconTintEnabledBox.IsChecked == true ? _lastTintColor : null, _preferences.Current.IconTintStrength);
    }

    private void IconTintColorButton_Click(object sender, RoutedEventArgs e)
    {
        if (MainWindow.PickTintColor(_lastTintColor, this) is not { } picked) return;
        _lastTintColor = picked;
        // Picking a color turns tinting on: that is what the user is trying to see.
        SaveIconTint(picked, _preferences.Current.IconTintStrength);
    }

    private void IconTintStrengthSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (IconTintStrengthValue is not null)
            IconTintStrengthValue.Text = Math.Round(e.NewValue).ToString(CultureInfo.InvariantCulture) + "%";
    }

    private void IconTintBrightnessSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (IconTintBrightnessValue is not null) IconTintBrightnessValue.Text = FormatSigned(e.NewValue);
    }

    private static string FormatSigned(double percent)
    {
        var rounded = Math.Round(percent);
        return (rounded > 0 ? "+" : "") + rounded.ToString(CultureInfo.InvariantCulture) + "%";
    }

    /// <summary>
    /// Saves strength and brightness when a slider drag or key press ends, so icons are not re-tinted on every tick.
    /// </summary>
    private void IconTintStrengthSlider_Commit(object sender, RoutedEventArgs e)
    {
        if (_syncingIconTint) return;
        var settings = _preferences.Current;
        var strength = Math.Round(IconTintStrengthSlider.Value) / 100;
        var brightness = Math.Round(IconTintBrightnessSlider.Value) / 100;
        if (Math.Abs(strength - IconTint.Strength(settings.IconTintStrength)) < 0.001
            && Math.Abs(brightness - IconTint.Brightness(settings.IconTintBrightness)) < 0.001) return;
        SaveIconTint(settings.IconTintColor, strength, brightness);
    }

    private void SaveIconTint(string? color, double strength, double? brightness = null)
    {
        var updated = _preferences.Current with
        {
            IconTintColor = color,
            IconTintStrength = strength,
            IconTintBrightness = brightness ?? _preferences.Current.IconTintBrightness
        };
        if (_preferences.Save(updated) is { } error) AppLog.ReportError(error);
        SyncIconTint();
    }
}
