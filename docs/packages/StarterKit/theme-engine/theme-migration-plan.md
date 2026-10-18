# Theme Migration Plan

**Status:** Complete for THEME-R03 / R04 / R07 as implemented (THEME-12 compatibility notes)  
**Source:** `ThemeRecipe.Normalize`, registry `Normalize()` methods, `StyleRegistry`

## Goals

1. Existing Theme `design` JSON continues to load.
2. Content that stores custom style ids (slugs or roles) keeps working.
3. New styles from Theme Designer use sequential ids only.
4. Soft limits replace old hard caps of 6/8 customs.

## Schema 2 → 3

| Step | Behaviour |
| --- | --- |
| Parse | `ThemeRecipe.Parse` deserializes any prior version |
| Normalize | Sets `schemaVersion` to **3** (`CurrentSchemaVersion`) |
| Defaults | Injects missing Default Content / Button / Section styles |
| Counters | Computes `nextId` as one past the highest sequential id present (or keeps stored `nextId` if higher) |
| Optional fields | Schema-2 null = inherit fields unchanged |
| Header/Footer | Absent → remain null (inherit chrome defaults) |
| Soft max | Trim customs to SoftMax 48 (Default always kept) |

No separate migrator class: **Normalize is the migration**.

## Legacy slug retention

Older Theme Designer builds created custom styles with **slug ids** (`ColorSchemes.IsValidId`: `^[a-z][a-z0-9-]{1,31}$`), e.g. `cta`, `hero-title`.

Registry `Normalize()`:

| Registry | Keep if |
| --- | --- |
| Content | Default **or** sequential `umbfy-cN` **or** valid slug that is not a built-in type-preset id |
| Button | Default **or** sequential `umbfy-btn-N` **or** valid slug that is not a built-in button id |
| Section | Default **or** sequential `umbfy-sN` **or** valid colour-scheme-shaped slug |

Invalid / unknown ids are **dropped**. Duplicate ids are skipped.

### Why not auto-remap?

`StyleRegistry.EnsureSequential` can allocate a sequential id for a non-registry id, but **Normalize does not call it**. Remapping would break stored component properties that still reference the slug (`ButtonStyleValue.variant`, `text-style.{slug}`, etc.). Retention preserves content compatibility.

Future THEME-12 work may add an explicit remap + content rewrite; not implemented here.

## Client allocation (new styles)

Theme Designer `allocate*StyleId` / server `StyleRegistry.Allocate` issue the next sequential id and bump `nextId`. Soft limit `SOFT_STYLE_LIMIT` / `SoftMaxStyles` (48) gates the Add button.

Deprecated client constants `MAX_BUTTON_STYLES` / `MAX_TEXT_STYLES` now alias the soft limit (old 6/8 caps removed).

## Dual button models

| Model | Status |
| --- | --- |
| Recipe `buttons.styles` + ExtraCss | **Authoritative** for Theme Designer customs + Default |
| Built-in `ButtonStyleCatalog.BuiltIn` | Always offered in pickers / `For(recipe)` |
| `ButtonStylePreset` on `ThemeConfiguration` / `EffectiveTheme` | Still compiled by `ThemeCssCompiler` for NeutralDefaults / theme config presets — separate from recipe registry ExtraCss |

Button Style Picker lists palette styles (built-ins + theme customs). Legacy slug customs remain selectable if present in the recipe.

## Content style roles

| Storage | CSS |
| --- | --- |
| Built-in type roles (`type.h2`, …) | Site + token CSS |
| Custom Content Style | property role `text-style.{id}` → classes `.umbfy-type-preset--{id}` / `.umbfy-content--{id}` |

Slug or sequential `id` both work as long as ExtraCss was generated for that id.

## Compatibility checklist

| Case | Expected |
| --- | --- |
| Empty recipe | Normalize → schema 3 + three Default styles |
| Schema 1/2 JSON | Loads; upgrades to 3 on save |
| Slug custom button `cta` | Kept; CSS still `.umbfy-btn--cta` |
| New button from designer | `umbfy-btn-N`; `nextId` advances |
| Deleted `umbfy-btn-2` while `nextId` is 5 | Next add is `umbfy-btn-5` (or higher), never reuses 2 |
| >48 styles | Trimmed on normalize |

## Tests / evidence

- Server: `StyleRegistryTests` — allocate, id patterns, normalize inject/legacy/soft-max, catalog CSS, chrome vars, schema bump.
- Client: Theme Designer element test adds a button and asserts `/^umbfy-btn-\d+$/` + `nextId > 1`.
- Host matrix: see [theme-validation-report.md](./theme-validation-report.md).
