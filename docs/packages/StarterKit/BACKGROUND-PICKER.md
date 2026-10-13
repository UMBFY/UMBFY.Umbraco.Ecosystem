# Background Picker (0.34.0, SK-08.12)

The Background editor (`Umbfy.StarterKit.PropertyEditorUi.BackgroundEditor`) on sections, components and cards.

| Kind | Fields | Output |
| --- | --- | --- |
| Theme default | — | nothing (component default) |
| Colour scheme | `schemeId` | `umbfy-scheme umbfy-scheme--{id} umbfy-has-bg` |
| Gradient | `gradient.from`/`to` (scheme ids), `type` linear/radial, `angle` 0–360 | `background-image` from scheme variables, text from the `from` scheme |
| Image | `mediaKey`, `position` (center/top/bottom/left/right) or focal point, `mobileMediaKey`, overlay `schemeId` + `overlayOpacity` (0–0.95) | `--umbfy-bg-image`, phone image below 40rem, overlay in the scheme's background colour and text in its foreground |
| Custom colour | `customColor` (hex) | as before (advanced) |
| Transparent | — | as before |
| Theme colour (older) | `colorTokenId` | as before, still rendered; the picker suggests a scheme |

The preview uses the page's theme (design palette) and shows the contrast verdict of the chosen scheme. Images go
through Umbraco media only (no URLs). Values are validated on save and unknown scheme ids are ignored when
rendering, so a removed custom scheme falls back to the component's default background.
