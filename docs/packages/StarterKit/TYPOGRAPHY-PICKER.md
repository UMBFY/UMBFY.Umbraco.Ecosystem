# Typography Picker (Heading Style / Text Style / Card Title Style)

Since 0.34.0 (SK-08.12) the picker separates **what the text is** from **how it looks**:

| Choice | Stored as | Effect |
| --- | --- | --- |
| HTML element | `element` (`h1`–`h6`, `p`, `div`; per data type) | Document outline / semantics only |
| Look (preset) | `roleId` (theme typography role) | `umbfy-type-{role}` class, sizes from the active theme |
| Tablet / phone look | `responsive.tablet/mobile.roleId` | `umbfy-md-type-*` / `umbfy-sm-type-*` |
| Weight, line height, letter spacing, font, case | `weight`, `lineHeight`, `letterSpacing`, `family`, `transform` | `umbfy-fw-*`, `umbfy-lh-*`, `umbfy-ls-*`, `umbfy-ff-*`, `umbfy-tt-*` |
| Colour | `colorTokenId` (theme token) | existing token classes |
| Alignment | `alignment` (empty follows the section) | `umbfy-text-*` |

Only classes are emitted: no inline font sizes, no font URLs, no free CSS.

## Editor (0.87)

Every choice is visual; there are no drop-down lists.

- **HTML element:** pills (H2, Paragraph…) with **Default** showing the data type's element.
- **Look:** an "Aa" tile per preset at its size (theme styles first), with **Theme default**.
- **Alignment:** pictures for **Follow section** (default: the section's Width & Alignment), Left, Centre, Right
  and Justify. Left is stored as `start` and stays left in a centred section.
- **Text colour:** **Automatic** (readable on the background), Text, Muted, Link, Brand.
- **More text options:** weight, line height, letter spacing, font, capitals, and the tablet / phone look, each as
  pills with a **Default** that keeps the look's own value.

With the block's Heading editor (`headingEditor`, Heading Style), the picker offers the look tiles, colour and
fine-tuning only; tag, size and alignment are set on the heading itself.

## Presets

| Preset | Theme role | | Preset | Theme role |
| --- | --- | --- | --- | --- |
| Display XL | `type.display-xl` | | Heading S | `type.h5` |
| Display L | `type.display-l` | | Body L | `type.body-large` |
| Display M | `type.h1` | | Body M | `type.body` |
| Heading XL | `type.h2` | | Body S | `type.body-small` |
| Heading L | `type.h3` | | Caption | `type.caption` |
| Heading M | `type.h4` | | Eyebrow | `type.label` |

The picker shows each preset with the size, weight and line height of the **theme of the page being edited**
(design palette API, see [THEME-COLOR-PALETTE.md](./THEME-COLOR-PALETTE.md#design-palette-api)).

## Data types

| Data type | Key | Elements | Default |
| --- | --- | --- | --- |
| UMBFY - Heading Style | `a1000001-5555-4000-8000-000000000020` | h1–h6, p (`h1` only when `allowH1`) | h2 |
| UMBFY - Text Style | `a1000001-5555-4000-8000-000000000021` | p, div | p |
| UMBFY - Card Title Style | `a1000001-5555-4000-8000-000000000022` | h2–h6, p | h3 |

Configuration: `elements` (comma list), `defaultElement`, `allowH1`.

## Semantics rules

- Empty value: the component renders exactly as before (its own element and classes).
- A Hero keeps its configured heading level (`h1` by default) unless the editor picks another element.
- The heading level is never derived from the look: a "Display XL" `h2` stays an `h2`.
- Server: `UmbfyTextStyle.Resolve` only accepts elements from the data type's allowed list, so stored values
  cannot inject other tags.
