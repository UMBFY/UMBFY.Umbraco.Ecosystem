# Block element compositions (schema v13)

Shared Umbraco **element compositions** for Block Grid content/settings. Property **aliases stay the same** (`heading`, `buttons`, `background`, …) so published JSON, mappers, Visual Editor and UFM labels do not change.

## Compositions

| Alias | Fields | Used by |
| --- | --- | --- |
| `umbfyBlockHeading` | `heading` (Heading Editor, full width) | Most marketing content elements |
| `umbfyBlockActions` | `buttons` (Button Group, full width) | Hero, Text, Feature/Card grids, Content+Media, CTA, Pricing |
| `umbfyBlockChrome` | `background`, `spacing`, `responsive` (full width) | Section settings + Hero settings |

**Not shared (stay on the element):** layout `variant` (Hero uses `HeroVariant`; others use `ComponentVariant`), media, item lists, and other block-specific fields.

## Full-width editors

Umbraco 17 property appearance only exposes **label on top** for this. Visual PEs set `LabelOnTop = true` so Heading, Background, Spacing, etc. use the full panel. The page Block Grid data type also sets `maxPropertyWidth` to `100%`.

## Upgrade

Installer version `starter-kit-component-schema-v13`:

1. Creates the three compositions.
2. Removes matching **local** properties and **saves** the element type.
3. Reloads the element, then attaches the composition (Umbraco rejects `AddContentType` if the alias still exists locally in the same unsaved unit of work).
4. Flips `LabelOnTop` on existing appearance / visual aliases.

If a conflict remains, that composition is skipped for that element and logged — the rest of schema install continues.
