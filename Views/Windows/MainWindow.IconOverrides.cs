using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenTaskbar.Models;
using OpenTaskbar.Services;

namespace OpenTaskbar;

/// <summary>
/// Personal icon overrides: "Change icon…" / "Restore original icon" on app icons and on the Start, Search,
/// Task View, Fjord Files and Recycle Bin buttons. The picked image is copied into the Icons folder and wins over
/// the theme pack, which in turn wins over the original icon. Theme packs can also draw the shell buttons through
/// the <c>@search</c>, <c>@taskview</c> and <c>@fjord-files</c> icon keys.
/// </summary>
public partial class MainWindow
{
    private const string ChangeIconMenuTag = "ChangeIconMenu";
    private const string ResetIconMenuTag = "ResetIconMenu";
    private const string IconOverrideSeparatorTag = "IconOverrideDivider";

    private readonly Dictionary<Button, (Image Image, UIElement Glyph)> _shellIconHosts = [];
    private string? _iconOverrideMenuKey;

    private static string IconOverridesFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpenTaskbar", IconOverrides.FolderName);

    /// <summary>
    /// Gives the Start, Search and Fjord Files buttons the dock menu as their own context menu, so the menu knows
    /// which button was right-clicked, and prepares the image hosts the shell buttons use for replaced icons.
    /// </summary>
    private void InitializeIconOverrides()
    {
        var dockMenu = (ContextMenu)FindResource("DockContextMenu");
        foreach (var button in new[] { StartButton, SearchButton, FjordFilesButton })
            button.ContextMenu ??= dockMenu;

        foreach (var button in new[] { SearchButton, TaskViewButton, FjordFilesButton })
        {
            if (button.Content is not Grid grid) continue;
            var glyph = grid.Children.OfType<ContentControl>().FirstOrDefault();
            if (glyph is null) continue;
            var image = new Image
            {
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            image.SetResourceReference(WidthProperty, "DockApplicationIconSize");
            image.SetResourceReference(HeightProperty, "DockApplicationIconSize");
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            grid.Children.Add(image);
            _shellIconHosts[button] = (image, glyph);
        }
        ApplyShellButtonIcons();
    }

    /// <summary>The personal override image for the first matching key, or null.</summary>
    private BitmapSource? LoadOverrideIcon(params string?[] keys)
    {
        var file = IconOverrides.FindFileName(_preferences.Current.IconOverrides, keys);
        if (file is null) return null;
        var path = Path.Combine(IconOverridesFolder, file);
        return File.Exists(path) ? ThemePacks.LoadIconFile(path) : null;
    }

    /// <summary>Override lookup keys for an app: its dock key, then its executable path.</summary>
    private static string?[] OverrideKeysFor(DockApp app) => [app.DockKey, app.ExecutablePath];

    /// <summary>Override lookup keys for a running window that has no DockApp yet.</summary>
    private static string?[] OverrideKeysFor(string executablePath, string? appUserModelId) =>
        [DockApp.BuildDockKey(executablePath, null, appUserModelId), executablePath];

    /// <summary>Search, Task View and Fjord Files: personal override, then the theme pack, then the vector glyph.</summary>
    private void ApplyShellButtonIcons()
    {
        foreach (var (button, (image, glyph)) in _shellIconHosts)
        {
            var key = ShellIconKey(button);
            if (key is null) continue;
            var source = LoadOverrideIcon(key) ?? ThemePacks.ApplyIcon(null, null, specialKey: key);
            image.Source = source;
            image.Visibility = source is null ? Visibility.Collapsed : Visibility.Visible;
            glyph.Visibility = source is null ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private string? ShellIconKey(object? element) => element switch
    {
        _ when ReferenceEquals(element, StartButton) => IconOverrides.StartKey,
        _ when ReferenceEquals(element, SearchButton) => IconOverrides.SearchKey,
        _ when ReferenceEquals(element, TaskViewButton) => IconOverrides.TaskViewKey,
        _ when ReferenceEquals(element, FjordFilesButton) => IconOverrides.FjordFilesKey,
        _ when ReferenceEquals(element, RecycleBinButton) => _recycleBinFull == true
            ? IconOverrides.RecycleBinFullKey
            : IconOverrides.RecycleBinKey,
        _ => null
    };

    /// <summary>Reloads every icon a personal override or theme pack can replace.</summary>
    private void RefreshOverridableIcons() => ThemePacks_Changed(this, EventArgs.Empty);

    // ---- Context menu ----

    /// <summary>
    /// Adds (once) and shows "Change icon…" / "Restore original icon" when the menu belongs to an app icon or one of
    /// the replaceable shell buttons, and remembers which key the commands act on.
    /// </summary>
    private void UpdateIconOverrideMenuItems(ContextMenu contextMenu)
    {
        var target = contextMenu.PlacementTarget as FrameworkElement;
        _iconOverrideMenuKey = target?.DataContext is DockApp app && ReferenceEquals(contextMenu, TryFindResource("AppContextMenu"))
            ? app.DockKey
            : ShellIconKey(target);

        var change = FindMenuItem(contextMenu, ChangeIconMenuTag);
        if (change is null)
        {
            if (_iconOverrideMenuKey is null) return;
            change = new MenuItem { Header = UiText.Get("ChangeIcon"), Tag = ChangeIconMenuTag };
            if (TryFindResource("IconEdit") is { } editIcon) change.Icon = editIcon;
            change.Click += ChangeIcon_Click;
            var reset = new MenuItem { Header = UiText.Get("ResetIcon"), Tag = ResetIconMenuTag };
            if (TryFindResource("IconReset") is { } resetIcon) reset.Icon = resetIcon;
            reset.Click += ResetIcon_Click;
            contextMenu.Items.Add(new Separator { Tag = IconOverrideSeparatorTag });
            contextMenu.Items.Add(change);
            contextMenu.Items.Add(reset);
        }

        var available = _iconOverrideMenuKey is not null && _mirrorOf is null;
        var hasOverride = available
            && IconOverrides.FindFileName(_preferences.Current.IconOverrides, _iconOverrideMenuKey) is not null;
        SetMenuItemVisibility(contextMenu, ChangeIconMenuTag, available);
        SetMenuItemVisibility(contextMenu, ResetIconMenuTag, hasOverride);
        SetSeparatorVisibility(contextMenu, IconOverrideSeparatorTag, available);
    }

    private void ChangeIcon_Click(object sender, RoutedEventArgs e)
    {
        if (_iconOverrideMenuKey is not { } key) return;
        var filter = string.Join(';', IconOverrides.ImageExtensions.Select(ext => "*" + ext));
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = UiText.Get("ChangeIcon"),
            Filter = $"{UiText.Get("IconImageFilter")} ({filter})|{filter}",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true) return;

        var error = ImportIconOverride(key, dialog.FileName);
        if (error is not null) ReportError(UiText.Format("IconImportFailed", error));
    }

    private void ResetIcon_Click(object sender, RoutedEventArgs e)
    {
        if (_iconOverrideMenuKey is not { } key) return;
        SaveIconOverrides(IconOverrides.Without(_preferences.Current.IconOverrides, key));
    }

    /// <summary>Copies the image into the Icons folder, checks that it decodes and saves the override. Returns an error.</summary>
    private string? ImportIconOverride(string key, string sourcePath)
    {
        try
        {
            if (!IconOverrides.IsSupportedImage(sourcePath)) return Path.GetExtension(sourcePath);
            var info = new FileInfo(sourcePath);
            if (!info.Exists) return sourcePath;
            if (info.Length > IconOverrides.MaxImageBytes) return $"{info.Length / 1024 / 1024} MB";

            Directory.CreateDirectory(IconOverridesFolder);
            var fileName = IconOverrides.NewFileName(key, sourcePath, DateTime.UtcNow.Ticks.ToString("x"));
            var target = Path.Combine(IconOverridesFolder, fileName);
            File.Copy(sourcePath, target, overwrite: true);
            if (ThemePacks.LoadIconFile(target) is null)
            {
                TryDeleteIconFile(target);
                return Path.GetFileName(sourcePath);
            }

            SaveIconOverrides(IconOverrides.With(_preferences.Current.IconOverrides, key, fileName));
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return ex.Message;
        }
    }

    private void SaveIconOverrides(IReadOnlyDictionary<string, string>? overrides)
    {
        var error = _preferences.Save(_preferences.Current with { IconOverrides = overrides });
        if (error is not null)
        {
            ReportError(error);
            return;
        }
        DeleteUnreferencedIconFiles();
        RefreshOverridableIcons();
    }

    private void DeleteUnreferencedIconFiles()
    {
        try
        {
            if (!Directory.Exists(IconOverridesFolder)) return;
            var names = Directory.EnumerateFiles(IconOverridesFolder).Select(Path.GetFileName).OfType<string>();
            foreach (var name in IconOverrides.UnreferencedFiles(_preferences.Current.IconOverrides, names))
                TryDeleteIconFile(Path.Combine(IconOverridesFolder, name));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warning($"Icon override cleanup failed: {ex.Message}");
        }
    }

    private static void TryDeleteIconFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warning($"Icon override file '{path}' could not be deleted: {ex.Message}");
        }
    }
}
