# Theme Packs

A theme pack restyles OpenTaskbar with colors, fonts and widget styles. All six bundled themes **keep original Windows and application icons**. Custom themes can still include an optional icon pack. OpenTaskbar installs bundled themes into your user theme folder on first launch.

## Where themes live

```
%LOCALAPPDATA%\OpenTaskbar\Themes\
└── my-theme\
    ├── theme.json          ← name, author, description
    ├── icons\
    │   ├── pack.json       ← icon pack
    │   ├── firefox.png     ← matched to firefox.exe without a mapping
    │   └── icons\…
    └── widgets\
        └── pack.json       ← widget pack
```

Both packs are optional. Pick a theme in **Settings → Appearance → Theme → Theme pack**. **Open folder** opens the `Themes` folder; **Reload** rereads the selected theme after you change its files.

The built-in library includes Catppuccin Mocha, Gruvbox Material, Nord, Prism, Solarized and Tokyo Night. **All six preserve original app, Start and Recycle Bin icons, even when older installations still contain icon files.** Their widget styles continue to work. A starter custom theme is in [theme-template](theme-template). Bundled themes are available in [themes](../themes).

## theme.json

```json
{ "name": "My Theme", "author": "You", "description": "Optional.", "preserveOriginalIcons": true }
```

Set `preserveOriginalIcons` to `true` to retain native Windows and app icons even if an `icons/pack.json` file exists. All bundled themes do this automatically, including previously installed copies. Custom themes can omit this flag to use an icon pack.

## Optional custom icon pack: icons\pack.json

```jsonc
{
  "icons": {
    "firefox.exe": "icons/browser.png",
    "Microsoft.WindowsTerminal": "icons/terminal.png",
    "@start": "icons/start.png",
    "@recyclebin": "icons/trash.png",
    "@recyclebin-full": "icons/trash-full.png"
  },
  "fallback": {
    "shape": "Petal",
    "sharpCorner": "TopRight",
    "cornerRadius": 0.42,
    "background": "auto",
    "iconScale": 0.62
  }
}
```

Comments and trailing commas are allowed.

### Icon keys

For each app, the first key that matches wins:

| Key | Example | Matches |
| :--- | :--- | :--- |
| AppUserModelID | `Microsoft.WindowsTerminal_8wekyb3d8bbwe!App` | One Store or packaged app |
| Package name | `Microsoft.WindowsTerminal` | The part of the ID before `_` |
| Full path | `C:\Program Files\App\app.exe` | One install of an app |
| File name | `firefox.exe` | Any `firefox.exe` |
| Name | `firefox` | Same, without the extension |
| Special item | `@start`, `@recyclebin`, `@recyclebin-full`, `@search`, `@taskview`, `@fjord-files` | The Start button, the Recycle Bin empty or full, and the Search, Task View and Fjord Files buttons |

Keys are not case-sensitive. Values are paths relative to the `icons` folder; a path that leads outside it is ignored.

An image named after the executable, such as `firefox.png` in the `icons` folder or in `icons\icons\`, is used without a mapping.

Supported image formats: PNG, ICO, JPG and BMP. A square PNG of 128 to 256 pixels works best.

### Personal icon overrides

Right-click an app icon, or the Start, Search, Task View, Fjord Files or Recycle Bin button, and choose **Change icon…** to use an image of your own. The image is copied into `%LOCALAPPDATA%\OpenTaskbar\Icons\`, so moving or deleting the original file does not break it. **Restore original icon** removes the override.

Personal overrides win over the theme pack and stay when you switch themes. On the Recycle Bin, the override is set for its current state (empty or full); a full Recycle Bin without its own override uses the empty one.

### Fallback plate

Apps the pack has no image for keep their own icon. With a fallback `shape`, that icon is drawn on a plate so the whole dock matches the theme:

| Field | Values | Default |
| :--- | :--- | :--- |
| `shape` | `None`, `Leaf`, `Petal`, `Rounded`, `Circle` | `None` |
| `sharpCorner` | `TopLeft`, `TopRight`, `BottomLeft`, `BottomRight` | `TopRight` |
| `cornerRadius` | `0` to `0.5`, a fraction of the icon size | `0.5` |
| `background` | `auto` (a pale tint of the icon) or a color such as `#FFFFFF` | `auto` |
| `iconScale` | `0.2` to `1.0`, the size of the icon on the plate | `0.64` |

`Leaf` keeps one corner square and rounds the other three. `Petal` keeps `sharpCorner` and the opposite corner square, like many Sailfish OS app icons.

## Widget pack: widgets\pack.json

A widget pack replaces **design tokens**: the named resources in [`Design/`](../Design) that the dock, widgets, menus and Settings are drawn with.

```jsonc
{
  "tokens": {                       // both themes
    "WidgetAccent": "#FF1FC2F0",
    "WidgetAccentFill": { "stops": ["#FF5AD9FF", "#FF1595D3"], "direction": "vertical" },
    "WidgetRadius": 16,
    "DockSheenRadius": "21,21,0,0",
    "InterfaceFont": "Segoe UI Variable Display"
  },
  "dark":  { "DockMaterial": { "stops": ["#FF0E2233", "#FF050E17"] } },   // Dark theme only
  "light": { "DockMaterial": { "stops": ["#FFEAF7FD", "#FFCFE6F3"] } }    // Light theme only
}
```

A value's type follows the token it replaces:

| Token type | Value | Examples |
| :--- | :--- | :--- |
| Brush | `"#AARRGGBB"`, or a gradient: `stops` (2 or more colors) and `direction` (`vertical`, `horizontal`, `diagonal`) | `WidgetAccent`, `TextPrimary`, `DockMaterial`, `WidgetCard` |
| Corner radius, thickness | A number, `"x,y"` or `"left,top,right,bottom"` | `WidgetRadius`, `DockRadius`, `WidgetSpacing` |
| Size | A number | `WidgetHeight`, `TextSizeWidgetValue` |
| Font | A font family name | `InterfaceFont` |

Brushes and colors change at once. Sizes, radii and fonts are read when a view is first built, so they take effect after OpenTaskbar restarts. Unknown tokens and values of the wrong type are skipped and written to `%LOCALAPPDATA%\OpenTaskbar\log.txt`.

The dock and menu glass (`DockMaterial`, `MenuMaterial`) take their colors from the theme. Their alpha comes from the per-surface **Surfaces** settings in Settings → Appearance; a theme pack can change the source colors, but the user's Glass/Solid/None mode and opacity always win. The widget panel reuses `MenuMaterial` as its source with an independent style. The Dynamic Island uses `DynamicIslandMaterial`; its custom background color and opacity in Settings → Widgets take precedence. Choose **Use theme color** to follow the active theme again.

Token names are listed in [Design/Tokens/](../Design/Tokens/) (`Typography`, `Spacing`, `Radii`, `Layout`, `Motion`), [Design/Palettes/Dark.xaml](../Design/Palettes/Dark.xaml), and [Design/Widgets.xaml](../Design/Widgets.xaml).

## Dock style tokens

These tokens tune the dock's geometry and hover/indicator look. Put them in `widgets/pack.json` like any other token (in `tokens`, `dark` or `light`). The dock lays itself out again as soon as the theme is saved in the theme editor (press Enter in a number field or leave it), reloaded with **Reload**, or selected, so no restart is needed.

```jsonc
{
  "tokens": {
    "DockContentPaddingStart": 16,      // inner gap before the first item
    "DockContentPaddingEnd": 16,        // inner gap after the last item
    "DockSideInsetLeft": 24,            // floating dock: gap to the left screen edge
    "DockSideInsetRight": 24,
    "DockFullWidthSideInsetLeft": 0,    // full-width dock (Fill mode is always flush)
    "DockFullWidthSideInsetRight": 0,
    "DockHoverScale": 1.3,              // magnification peak, 1.0 to 2.0
    "DockButtonHover": "#22FFFFFF",     // plate behind a hovered app icon
    "DockButtonPressed": "#33FFFFFF",
    "DockIndicatorRunningWidth": 12,    // a pill instead of a dot
    "DockIndicatorRunningHeight": 3,
    "DockIndicatorRunningRadius": 1.5,
    "DockIndicatorRunningOpacity": 0.5,
    "DockIndicatorActiveWidth": 18,
    "DockIndicatorActiveHeight": 3,
    "DockIndicatorActiveRadius": 1.5,
    "DockIndicatorActiveOpacity": 1,
    "DockIndicatorGap": 2,              // distance from the screen-side edge
    "PinnedTrayIconSpacing": 3          // gap on each side of a pinned tray icon
  }
}
```

| Token | Default | Range | Notes |
| :--- | :--- | :--- | :--- |
| `DockContentPaddingStart`, `DockContentPaddingEnd` | `10` | 0 to 64 | Top and bottom on side docks |
| `DockSideInsetLeft`, `DockSideInsetRight` | `12` | 0 to 200 | Top and bottom on side docks |
| `DockFullWidthSideInsetLeft`, `DockFullWidthSideInsetRight` | `6` | 0 to 200 | Ignored in Fill mode |
| `DockHoverScale` | `1.5` | 1.0 to 2.0 | `1` keeps icons at rest size |
| `DockButtonHover`, `DockButtonPressed` | transparent | Brush | App icons only; shell buttons use `ShellButtonHover` and `ShellButtonPressed` |
| `DockIndicatorRunningWidth`, `…Height`, `…Radius`, `…Opacity` | `4`, `4`, `2`, `0.4` | Number | A running app; a radius of half the size draws a dot, `0` a square |
| `DockIndicatorActiveWidth`, `…Height`, `…Radius`, `…Opacity` | `5`, `5`, `2.5`, `1` | Number | The foreground app |
| `DockIndicatorGap` | `1` | 0 to 12 | Side docks add 1 |
| `PinnedTrayIconSpacing` | `1` | 0 to 16 | The space between two icons is twice this |

The indicator color follows `AccentBrush`. Values outside a range are clamped; values of the wrong type are skipped and logged.

## Licensing

Custom icon packs should only contain images you have permission to distribute. App logos may be trademarks. Bundled themes do not ship replacement app icons.
