# Theme Header & Footer Palettes

**Status:** Complete for THEME-R06 (as implemented)  
**Source:** `ChromeAppearance.cs`, Theme Designer `#headerChromeSection` / `#footerChromeSection`, `umbfy-site.css` chrome variables

Theme Designer owns **appearance** (colours / CTA style hints). Site **Header Designer** and **Footer Designer** remain responsible for **layout** (rows, columns, menus, structure).

## Recipe models

### `header` — `RecipeHeaderAppearance`

| Field | Allowed values | Notes |
| --- | --- | --- |
| `background` | `transparent`, `solid`, colour-scheme id, `color.*` token, `#hex` | Specials accepted via `TokenOrSpecial` |
| `navText` | scheme id / `color.*` / `#hex` | |
| `navHover` | same | |
| `navActive` | same | |
| `dropdownBackground` | same | |
| `dropdownText` | same | |
| `dropdownHoverBackground` | same | |
| `stickyBackground` | same | |
| `stickyNavText` | same | |
| `logoVariant` | `light`, `dark`, or null | Hint only — not emitted as CSS by `ChromeAppearanceCss` today |
| `ctaButtonStyleId` | button registry / built-in / scheme-shaped id | Validated by `StyleRegistry.IsButtonId` or `ColorSchemes.IsValidId` |

Empty after normalize → field omitted (`IsEmpty`).

### `footer` — `RecipeFooterAppearance`

| Field | Allowed values |
| --- | --- |
| `background` | `transparent`, `inherit`, scheme / `color.*` / `#hex` |
| `headingText` | colour token rules |
| `bodyText` | |
| `link` | |
| `linkHover` | |
| `mutedText` | |
| `bottomBarBackground` | |
| `bottomBarText` | |
| `newsletterBackground` | |
| `newsletterButtonStyleId` | same validation as header CTA |

## CSS variables (`ChromeAppearanceCss`)

Emitted in `ThemeRecipeBuilder` **ExtraCss** onto `[data-umbfy-theme]`:

### Header

| Variable | Source field | Resolve |
| --- | --- | --- |
| `--umbfy-header-bg` | `background` | `transparent` / `solid` → `var(--umbfy-color-surface-primary)` / scheme `bg` / `#hex` |
| `--umbfy-header-nav` | `navText` | scheme `fg` / `--umbfy-{color-…}` / `#hex` |
| `--umbfy-header-nav-hover` | `navHover` | |
| `--umbfy-header-nav-active` | `navActive` | |
| `--umbfy-header-dropdown-bg` | `dropdownBackground` | |
| `--umbfy-header-dropdown-text` | `dropdownText` | |
| `--umbfy-header-dropdown-hover-bg` | `dropdownHoverBackground` | |
| `--umbfy-header-sticky-bg` | `stickyBackground` | |
| `--umbfy-header-sticky-nav` | `stickyNavText` | |

`logoVariant` and `ctaButtonStyleId` are stored for designers / consumers; they are **not** written by `ChromeAppearanceCss`.

### Footer

| Variable | Source field |
| --- | --- |
| `--umbfy-footer-bg` | `background` (`inherit` supported) |
| `--umbfy-footer-heading` | `headingText` |
| `--umbfy-footer-text` | `bodyText` |
| `--umbfy-footer-link` | `link` |
| `--umbfy-footer-link-hover` | `linkHover` |
| `--umbfy-footer-muted` | `mutedText` |
| `--umbfy-footer-bottom-bg` | `bottomBarBackground` |
| `--umbfy-footer-bottom-text` | `bottomBarText` |
| `--umbfy-footer-newsletter-bg` | `newsletterBackground` |

`newsletterButtonStyleId` is not emitted as a CSS variable.

## Site CSS consumption

`umbfy-site.css` is theme-agnostic layout chrome. Header/footer components already read many `--umbfy-header-*` / `--umbfy-footer-*` variables (with neutral fallbacks). Theme palette vars from ExtraCss override those defaults when set on `[data-umbfy-theme]`.

Header Designer modifiers (e.g. `umbfy-header--bg-solid`, sticky/scroll classes) continue to set local variables on the component; theme palette and designer classes coexist — layout classes stay site-owned.

## Theme Designer UI

Sections **06. Header Styles** / **07. Footer Styles** (`headerChrome` / `footerChrome`):

- Scheme / special selects for each colour field.
- Button style `<select>` for CTA / newsletter button ids (built-ins + registry).
- Summary: “Custom header/footer palette” vs “Default” when objects are null.
