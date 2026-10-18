# Theme Style Registry

**Status:** Complete for THEME-R03 / R04 / R07 (as implemented)  
**Source:** `StyleRegistry.cs`, `TextStyleCatalog.cs`, `ButtonStyleCatalog.cs`, `SectionStyleCatalog.cs`, `theme-designer.ts`  
**See also:** [theme-configuration-schema.md](./theme-configuration-schema.md), [theme-css-generation.md](./theme-css-generation.md)

## Shared rules (`StyleRegistry`)

| Rule | Implementation |
| --- | --- |
| Soft max | `SoftMaxStyles = 48` per registry (includes Default). Client: `SOFT_STYLE_LIMIT = 48`. Deprecated aliases: `MAX_BUTTON_STYLES`, `MAX_TEXT_STYLES`. |
| Defaults (immutable ids) | `umbfy-content-default`, `umbfy-button-default`, `umbfy-section-default` |
| Sequential prefixes | Content `umbfy-c`, Button `umbfy-btn-`, Section `umbfy-s` |
| ID patterns | `^umbfy-c([1-9][0-9]{0,5})$`, `^umbfy-btn-([1-9][0-9]{0,5})$`, `^umbfy-s([1-9][0-9]{0,5})$` |
| Allocation | `Allocate(prefix, nextId, existingIds)` floors to ≥1 past every existing sequential number, returns `(id, nextId+1)` |
| Counter | Registry `nextId` never decreases; deleted numbers are **not** reused |
| Soft trim | If count > 48 after normalize, keep Default + first 47 customs |

Client mirrors: `allocateContentStyleId`, `allocateButtonStyleId`, `allocateSectionStyleId`.

`StyleRegistry.EnsureSequential` remaps non-registry ids to a new sequential id. **Normalize does not call it** — legacy slugs stay (see [theme-migration-plan.md](./theme-migration-plan.md)).

## Content Style registry (THEME-R03)

| Concern | Detail |
| --- | --- |
| Types | `RecipeTextStyle` / `RecipeTextStyles` / `TextStyleCatalog` |
| Default | `CreateDefault()` → id `umbfy-content-default`, name `Default Content`, `roleId: type.body`, `group: Body` |
| Customs | `umbfy-c1` … `umbfy-cN` from the designer |
| Storage role | Custom styles store as typography role `text-style.{id}` (`TextStyleCatalog.RolePrefix`) |
| Built-in reserved ids | `display-xl`, `display-l`, … `eyebrow` — customs must not shadow these |
| Legacy | Slug ids that pass `ColorSchemes.IsValidId` and are not built-ins are kept |

### CSS selectors (`TextStyleCatalog.Css`)

For each style `id`:

```css
.umbfy-type-preset--{id} { /* font tokens from role + optional weight / scheme / gradient */ }
.umbfy-content--{id} { /* same rules */ }
```

Role suffix drives `--umbfy-type-{role}-size|weight|line-height|letter-spacing`. Scheme/gradient add background + padding + radius.

## Button Style registry (THEME-R04)

| Concern | Detail |
| --- | --- |
| Types | `RecipeButtonStyle` / `RecipeButtons` / `ButtonStyleCatalog` |
| Default | `umbfy-button-default`, solid / brand |
| Built-in picker styles | Always available on every theme: `primary`, `secondary`, `outline`, `ghost`, `text`, `destructive` (`ButtonStyleCatalog.BuiltIn`) |
| Customs | `umbfy-btn-1` … `umbfy-btn-N` |
| Legacy | Slug ids valid as colour-scheme ids and not built-in button ids are kept |

### CSS selectors (`ButtonStyleCatalog.Css`)

```css
.umbfy-btn.umbfy-btn--{id} { … }
.umbfy-btn.umbfy-btn--{id}:hover { … }
.umbfy-button--{id} { … }
.umbfy-button--{id}:hover { … }
```

Base variants (`solid` / `outline` / `ghost` / `link`) set fill, colour, border; optional shape / size / case / weight append declarations.

## Section Style registry (THEME-R07)

| Concern | Detail |
| --- | --- |
| Types | `RecipeSectionStyle` / `RecipeSectionStyles` / `SectionStyleCatalog` |
| Default | `umbfy-section-default`, `padding: normal` |
| Customs | `umbfy-s1` … `umbfy-sN` |
| Legacy | Slug ids that pass `ColorSchemes.IsValidId` are kept |

### CSS selectors (`SectionStyleCatalog.Css`)

```css
.umbfy-section--{id} {
  /* optional background scheme or gradient + color */
  /* optional box-shadow, border-radius, padding-block */
}
```

## Designer UX (implemented)

Theme Designer sections **04 Content Styles**, **05 Button Styles**, **08 Section Styles**:

- Inject Default if missing (`ensureDefault*`).
- Add clones Default fields with a new sequential id and bumps `nextId`.
- Default cannot be removed; customs can.
- Soft-limit message when `styles.length >= SOFT_STYLE_LIMIT`.

## What is not implemented

- Usage scan before delete (blocked delete when content references a style).
- Forced remapping of every legacy slug to sequential ids on save (slugs are retained).
- Hard product caps of 6/8 customs (replaced by soft 48).
