# uSkinned Theme Design — Spacing reference (captured)

**Status:** Reference capture — **not** a clone spec.  
**Intent:** Best UX for layout metrics (widths, padding, radii, shadows) — similar clarity, not a copy.  
**Source:** uSkinned Design node (`Content › Design › UMBFY`), **Spacing** tab.  
**Assets:** [`references/uskinned-spacing/`](./uskinned-spacing/)  
**Full payload:** [`uskinned-spacing/06-debug-value.json`](./uskinned-spacing/06-debug-value.json)

---

## 1. Tab shell — accordion index

Under **Style spacing**:

| # | Section | Role |
| --- | --- | --- |
| 1 | **Site** | Container width, viewport padding, site box-shadow; also Notification + Back to top metrics in UI scroll |
| 2 | **Header** | Fixed width, heights, breakpoint, mega-nav column metrics, header shadow |
| 3 | **Logo** | TRBL padding for small vs large header |
| 4 | **General** | Item padding, border width/radius, general box-shadow |
| 5 | **Footer** | Fixed width / max width |
| 6 | **Components** | Max width, section padding by breakpoint, intro/outro/center/banner content widths (%) |
| 7 | **Forms** | Border width / radius |
| 8 | **Buttons** | Border, radius, shadow, padding S/M/L |
| 9 | **Modal windows** | Component/pod max widths, overlay opacity |
| 10 | **Debug value** | Full JSON |

Screenshots: `01`–`05` + `06-debug-value.json`.

---

## 2. Patterns (best UX)

1. **Numeric fields with unit inside** (`PX`, `%`) — same as Fonts.  
2. **Small vs Large screen pairs** (and sometimes 5 breakpoints for component padding/widths).  
3. **Box-shadow as 4 numbers:** horizontal · vertical · blur · opacity % (not a single CSS string).  
4. **TRBL padding grids** (Logo, Buttons).  
5. **Fixed-width toggle + max width** (Site, Header, Footer).  
6. **Debug value** for the whole Spacing object.

---

## 3. Section → JSON map (from Debug value)

### Site (+ utilities in same scroll)

| UI | Keys (examples from capture) |
| --- | --- |
| Fixed width | `fixedWidth: false` |
| Site width | `siteWidth: 1600` |
| Site padding S/L | `sitePaddingSmall/Large: 0` |
| Site box shadow | `siteBoxShadowHorizontal/Vertical/Blur/Opacity` → `0,0,100,10` |
| Notification padding | `notificationPaddingBottom/Side` × Small/Large |
| Back to top size | `backToTopSizeSmall: 45`, `…Large: 60` |
| Back to top padding | `backToTopPaddingBottom/Side` × Small/Large |

### Header

| UI | Keys |
| --- | --- |
| Fixed width + max | `headerFixedWidth: true`, `headerWidth: 1350` |
| Heights + breakpoint | `headerSmallHeight: 60`, `headerBreakpoint: 992`, `headerLargeHeight: 90` |
| Main nav columns | `mainNavSingleColumnWidth: 240`, `mainNavMultiColumnItems: 8`, `mainNavMultiColumnWidth: 480` |
| Header shadow | `headerBoxShadow*` → `0,2,2,5` |

### Logo

| UI | Keys |
| --- | --- |
| Small header TRBL | `logoSmallPaddingTop/Right/Bottom/Left: 10` |
| Large header TRBL | `logoLargePadding*: 15/20/15/20` |

### General

| Keys | Capture |
| --- | --- |
| `componentMaximumWidth` | 1350 |
| `generalPaddingSmallItems` / `LargeItems` | 15 / 30 |
| `generalBorderWidth` / `generalBorderRadius` | 1 / 4 |
| `generalBoxShadow*` | 2,2,2,2 |

### Footer

| Keys | Capture |
| --- | --- |
| `footerFixedWidth` / `footerWidth` | true / 1200 |

### Components

| Keys | Capture |
| --- | --- |
| Section padding | `componentPaddingFullLayout: 15`, Desktop 60 → Portrait mobile 30 |
| Intro / Outro / Center / Banner widths | `%` per Desktop→Portrait mobile (e.g. center 50→100) |

### Forms / Buttons / Modals

| Area | Keys (capture) |
| --- | --- |
| Forms | `formBorderWidth: 1`, `formBorderRadius: 0` |
| Buttons | border 1 · radius 4 · shadow 0s · padding S `6/10/6/10`, M `8/12…`, L `10/14…` |
| Modals | `modalComponentMaxWidth: 1800`, `modalPodMaxWidth: 645`, `modalOpacity: 75` |

---

## 4. Full Debug value

See [`06-debug-value.json`](./uskinned-spacing/06-debug-value.json) (verbatim from the product).

---

## 5. Best features to adopt

1. **Spacing as its own tab** — widths, density, radii, shadows in one place (UMBFY splits Layout / Spacing / Shape).  
2. **Shadow as structured fields** (H/V/Blur/Opacity) — editable without CSS literacy.  
3. **Responsive pairs + 5-step component padding/width** — maps to Theme breakpoints.  
4. **Button size padding TRBL** — pairs well with Button Styles registry.  
5. **Component content width %** (intro/outro/center/banner) — useful “measure” tokens beyond container width.  
6. Always keep a **debug JSON** view for support.

**Don’t copy blindly:** mega flat key list; merge shadow/radius into Theme **shape** + **layout** rather than duplicating; skip notification/back-to-top unless we ship those utilities.

---

## 6. Gap map vs UMBFY (0.60)

| uSkinned Spacing | UMBFY today | Direction |
| --- | --- | --- |
| Site width / fixed / padding | Containers & widths · Section spacing | Keep; optional site gutter pair |
| Box-shadow H/V/Blur/Opacity | Shape shadows presets | Optional structured shadow editor |
| Header height S/L + breakpoint | Header designer sticky/height (partial) | Explicit small/large header height tokens |
| Logo TRBL per header size | Logo size in Layout | Optional padding tokens |
| Component padding 5 breakpoints | Section spacing density | Align to Theme breakpoints |
| Intro/center/banner width % | Layout / component layouts | Measure tokens or Content Styles |
| Button padding S/M/L | Button Styles size | Add padding fields to button registry |
| Form / modal metrics | Limited | Forms + modal when those kits mature |

---

## 7. Capture log

| Date | Tab | Status |
| --- | --- | --- |
| 2026-10-18 | Layout | Recorded |
| 2026-10-18 | Colors | Recorded |
| 2026-10-18 | Fonts | Recorded |
| 2026-10-18 | Design | Recorded |
| 2026-10-18 | **Spacing** | **Recorded** (+ full debug JSON) |
| 2026-10-18 | Content / JavaScript / Advanced | Recorded — [uskinned-remaining-reference.md](./uskinned-remaining-reference.md) |
