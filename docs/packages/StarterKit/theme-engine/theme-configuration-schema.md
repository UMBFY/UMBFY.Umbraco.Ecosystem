# Theme Configuration Schema

**Status:** Complete for THEME-R03–R07 (as implemented)  
**Source of truth:** `ThemeRecipe.cs`, catalogs under `ThemeEngine/Designer/`, client mirror `Client/src/shared/theme-designer.ts`  
**See also:** [theme-style-registry.md](./theme-style-registry.md), [theme-migration-plan.md](./theme-migration-plan.md)

Stored as JSON on the Theme node `design` property. Parsed with `ThemeRecipe.Parse` → `Normalize()`. Serialization uses `JsonSerializerDefaults.Web` (camelCase) and omits nulls.

## Schema versions

| Version | Constant | What it means |
| --- | --- | --- |
| 1 | (historical) | Brand colours, fonts, type, shape, layout, dark mode, overrides, locks |
| 2 | SK-08.4.1 | Optional spacing, motion, per-element shape/type; null = inherit |
| **3** | `ThemeRecipe.CurrentSchemaVersion` | Content / Button / Section registries with sequential IDs + `nextId`; Header / Footer appearance objects |

`Normalize()` **always writes** `schemaVersion: 3`. Opening or saving a v1/v2 recipe upgrades the stored version.

## Top-level fields (`schemaVersion` 3)

| JSON field | Type | Notes |
| --- | --- | --- |
| `schemaVersion` | `number` | Always `3` after normalize |
| `basedOn` | `string?` | Built-in theme id (informational) |
| `colors` | `RecipeColors` | Brand palette (required object; defaults applied) |
| `palette` | `{ schemes[] }?` | Custom colour schemes (max 8); omitted when empty |
| `buttons` | `{ styles[], nextId }` | Button Style registry (THEME-R04) |
| `text` | `{ styles[], nextId }` | Content Style registry (THEME-R03) |
| `sections` | `{ styles[], nextId }` | Section Style registry (THEME-R07) |
| `header` | `RecipeHeaderAppearance?` | Header chrome palette (THEME-R06); omitted when empty |
| `footer` | `RecipeFooterAppearance?` | Footer chrome palette (THEME-R06); omitted when empty |
| `fonts` | `RecipeFonts` | Heading / body / hosting |
| `type` | `RecipeType` | Base size, scale, weights, optional inherit fields |
| `shape` | `RecipeShape` | Corners, buttons, shadows, optional per-element |
| `layout` | `RecipeLayout` | Width, density, optional section width / heading align |
| `logo` | `RecipeLogo?` | Size / height / showName |
| `spacing` | `RecipeSpacing?` | Schema-2 optional spacing |
| `motion` | `RecipeMotion?` | Schema-2 optional motion |
| `breakpoints` | `{ preset? }?` | `compact` \| `standard` \| `wide` |
| `darkMode` | `"off"` \| `"auto"` | Default `"off"` |
| `overrides` | `Record<string,string>?` | Advanced token overrides (max 100, validated) |
| `locks` | `string[]?` | Panels: `colors`, `fonts`, `type`, `shape`, `layout`, `motion`, `advanced` |

There is no separate `ThemeConfiguration` DTO for recipe storage; `ThemeConfiguration` in the Theme Engine is the resolved token/preset model used by inheritance and the CSS compiler.

## Registry objects

### `text` — Content Styles (`RecipeTextStyles`)

```json
{
  "styles": [
    {
      "id": "umbfy-content-default",
      "name": "Default Content",
      "roleId": "type.body",
      "group": "Body",
      "weight": null,
      "scheme": null,
      "gradientFrom": null,
      "gradientTo": null,
      "gradientAngle": null
    }
  ],
  "nextId": 1
}
```

| Field | Allowed |
| --- | --- |
| `id` | `umbfy-content-default`, `umbfy-c{n}` (`n` ≥ 1), or **legacy slug** matching colour-scheme id rules |
| `roleId` | `type.{suffix}` where suffix is a known type role (`h2`, `body`, …); else derived from `group` |
| `group` | `Display`, `Heading`, `Body`, `Small` |
| `weight` | `regular`, `medium`, `semibold`, `bold`, or null |
| `scheme` / gradients | Valid colour-scheme ids; gradient pair clears solid `scheme` |

### `buttons` — Button Styles (`RecipeButtons`)

```json
{
  "styles": [
    {
      "id": "umbfy-button-default",
      "name": "Default Button",
      "base": "solid",
      "scheme": "brand",
      "shape": null,
      "size": null,
      "case": null,
      "weight": null
    }
  ],
  "nextId": 1
}
```

| Field | Allowed |
| --- | --- |
| `id` | `umbfy-button-default`, `umbfy-btn-{n}`, or legacy slug |
| `base` | `solid`, `outline`, `ghost`, `link` |
| `scheme` | Colour-scheme id (default `brand`) |
| `shape` | `square`, `rounded`, `pill`, or null (theme) |
| `size` | `compact`, `normal`, `roomy`, or null |
| `case` | `normal`, `uppercase`, or null |
| `weight` | `regular`, `semibold`, `bold`, or null |

### `sections` — Section Styles (`RecipeSectionStyles`)

```json
{
  "styles": [
    {
      "id": "umbfy-section-default",
      "name": "Default Section",
      "padding": "normal"
    }
  ],
  "nextId": 1
}
```

| Field | Allowed |
| --- | --- |
| `id` | `umbfy-section-default`, `umbfy-s{n}`, or legacy slug |
| `scheme` / gradients | Colour-scheme ids; angle default 180 when gradient set |
| `shadow` | `none`, `subtle`, `soft`, `elevated`, or null |
| `radius` | `none`, `small`, `medium`, `large`, or null |
| `padding` | `compact`, `normal`, `spacious`, or null |

### `header` / `footer` — chrome appearance

See [theme-header-footer-palettes.md](./theme-header-footer-palettes.md). Omitted from JSON when `IsEmpty` after normalize.

## `Normalize()` behaviour (schema 3)

1. Sets `SchemaVersion = 3`.
2. Normalizes colours, fonts, type, shape, layout, optional blocks.
3. **Always** runs `(Buttons ?? new).Normalize()`, `(Text ?? new).Normalize()`, `(Sections ?? new).Normalize()` — so empty recipes gain default styles and `nextId ≥ 1`.
4. Header/Footer: normalize then drop if empty.
5. Drops unknown locks, unsafe overrides, empty optional objects.

Client helpers `ensureDefaultContentStyles` / `ensureDefaultButtonStyles` / `ensureDefaultSectionStyles` mirror the default-injection rules for the Theme Designer UI.
