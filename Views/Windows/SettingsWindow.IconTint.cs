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

    /// <summary>Saves the strength when the drag or key press ends, so icons are not re-tinted on every tick.</summary>
    private void IconTintStrengthSlider_Commit(object sender, RoutedEventArgs e)
    {
        if (_syncingIconTint) return;
        var strength = Math.Round(IconTintStrengthSlider.Value) / 100;
        if (Math.Abs(strength - IconTint.Strength(_preferences.Current.IconTintStrength)) < 0.001) return;
        SaveIconTint(_preferences.Current.IconTintColor, strength);
    }

    private void SaveIconTint(string? color, double strength)
    {
        if (_preferences.Save(_preferences.Current with { IconTintColor = color, IconTintStrength = strength }) is { } error)
            AppLog.ReportError(error);
        SyncIconTint();
    }
}
