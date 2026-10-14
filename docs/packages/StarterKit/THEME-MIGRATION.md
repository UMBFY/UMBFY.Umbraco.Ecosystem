# Theme migration (schema 1 → 2, 0.17.0)

## What changes

Theme recipes (the `design` value of `umbfyTheme` nodes) move from `schemaVersion: 1` to `2`.

Schema 2 is **additive**:

- **New nullable sections:** `spacing` and `motion`.
- **New nullable fields:**
  - `type`: `headingLineHeight`, `headingTracking`, `bodyTracking`, `paragraphSpacing`.
  - `shape`: `cards`, `images`, `inputs`, `dropdowns`, `borderWidth`, `cardShadow`, `dropdownShadow`, `headerShadow`.
- **New values:** `shape.corners` accepts `subtle` and `pill`; `layout.width` accepts `fluid`.
- **New lock panel:** `motion`.

`null` or missing means **inherit**: the 0.16 value is used.

0.18.0 adds three more optional fields to schema 2 (`type.bodyWeight`, `layout.sectionWidth`,
`layout.headingAlign`). The schema version stays 2: older 0.17 recipes simply don't have them.

## How the migration runs

There is no database migration. `ThemeRecipe.Normalize()` is the migration:

1. A schema 1 recipe is read as-is; its new fields are absent and stay `null`.
2. `schemaVersion` is set to 2.
3. Unknown values in the new fields become `null` (inherit). Unknown values in required fields fall back to their defaults, as before.
4. The recipe is written back as schema 2 the next time the Theme is saved. Unsaved Themes keep working unchanged.

Because null fields are not written (`WhenWritingNull`), a migrated recipe only gains `"schemaVersion": 2`
until an editor changes something.

## Compatibility guarantees and evidence

| Guarantee | Evidence |
| --- | --- |
| Schema 1 recipes compile to **byte-identical** theme CSS | 12 golden SHA-256 hashes from 0.16.0 (all built-in looks, dark mode, custom fonts, overrides) in `DesignTokenFoundationTests` |
| Sites render the same with the new stylesheet | Computed-style comparison of 0.16.0 vs 0.17.0 `umbfy-site.css` on 7 sites × 3 pages × 2 viewports: 6,476 elements × 31 properties, **0 differences** |
| Locks set before 0.17 still hold | The `layout` lock also covers `spacing`; tested |
| Locks cannot be bypassed | The server compares every save with the saved recipe and cancels changes to locked panels (including `spacing` under `layout`, and the new `motion` panel) |

## Rolling back

Schema 2 recipes contain only additive fields. 0.16 ignores unknown JSON fields, and its `Normalize()`
replaces values it does not know (`subtle` or `pill` corners, `fluid` width) with defaults. A downgraded
site therefore still renders, but without its 0.17 choices. Downgrades are not part of the test suite;
re-check any Theme that used new values.

## For package developers

- Add new choices as **nullable** fields and emit tokens only when set.
- In `umbfy-site.css`, read new tokens as `var(--umbfy-<token>, <the previous expression>)`.
- If a new rule could outrank component rules (as heading letter-spacing could), wrap the selector in `:where()`.
- Re-run the golden hash tests. A changed hash for a schema 1 recipe is a breaking change.
