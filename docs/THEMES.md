# Neo360 themes

A theme is a folder, or a `.zip` of that folder, with a `theme.json` file. Copy the folder to a USB stick, then in Neo360 open Settings, Themes, Import theme, and pick the folder with the controller browser.

Neo360 copies a valid theme into `LocalState\themes` and applies it immediately. A bad theme shows an error and leaves the current theme in place.

## theme.json

| Field | Meaning |
| --- | --- |
| `name` | Name shown in the theme picker. |
| `id` | Folder name used after import. Letters, numbers, and dashes. |
| `layout` | `metro` for the tab pivot, or `blade` for the NXE-style category list. |
| `accent` | Tile accent, `#RRGGBB`. |
| `background` | Page background, `#RRGGBB`. |
| `text` | Main text color, `#RRGGBB`. |
| `tile` | Default tile color, `#RRGGBB`. |
| `focus` | Focus highlight, `#RRGGBB`. |
| `cornerRadius` | Tile corner radius in pixels. |
| `tileSize` | Base tile size in pixels. |
| `pivot` | Pivot header style. Use `metro` or `blade`. |
| `font` | Relative path to a `.ttf` or `.otf` file inside the theme folder. |
| `bootText` | Text shown by the boot animation. |
| `bootVideo` | Relative path to a boot video. |
| `backgrounds` | Map of tab name to a background image or video: `home`, `games`, `music`, `video`, `settings`. |
| `sounds` | Map of `navigate`, `select`, `back`, and `boot` to `.wav` files. |
| `banner` colors | `bannerBackground` and `bannerText` style the cover banner. |
| `icons` | Map of system or emulator id to an image inside the theme folder. |

Paths must stay inside the theme folder. Missing files, bad colors, and `..` paths are rejected.

## Built-in themes

- Neo360, the default
- Classic 360, an original recreation of the 2011 dashboard colors
- Midnight
- Sunset

Built-in themes use original colors only. They do not include Microsoft logos, sounds, or fonts. You can add your own files in a custom theme.

See `themes/usb-sample` for a folder you can copy and edit.
