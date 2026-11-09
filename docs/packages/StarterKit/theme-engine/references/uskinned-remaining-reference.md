# uSkinned Theme Design — Content, JavaScript, Advanced (captured)

**Status:** Reference capture — **not** a clone spec. Completes the Design-node tab set.  
**Source:** uSkinned Design node (`Content › Design › UMBFY`).  
**Assets:** [`uskinned-content/`](./uskinned-content/) · [`uskinned-javascript/`](./uskinned-javascript/) · [`uskinned-advanced/`](./uskinned-advanced/)

Companions: [Layout](./uskinned-layout-reference.md) · [Colors](./uskinned-colors-reference.md) · [Fonts](./uskinned-fonts-reference.md) · [Design](./uskinned-design-reference.md) · [Spacing](./uskinned-spacing-reference.md)

---

## 1. Content tab

**Role:** Branding media for this design (not page content).

| Field | UI | Notes |
| --- | --- | --- |
| **Website logo** | Media picker (“+ Choose”) | Primary logo for the design |
| **Favicon** | Media picker + help: *“A favicon is a small icon… browser tabs and favourites.”* | Site icon |

Screenshot: `uskinned-content/01-logo-favicon.png`.

### Takeaway / UMBFY gap

uSkinned keeps **logo + favicon on the Design document**. UMBFY already owns these on **Global Configuration › Company** (site-level). Prefer site-level branding; optional per-theme logo override only if multi-design switching needs it.

**Best feature:** short favicon explainer next to the picker.

---

## 2. JavaScript tab

| Control | Detail |
| --- | --- |
| Heading | **Custom JS** |
| Help | *“Add custom JavaScript that will only be applied to this design. DO NOT enclose your code with `<script></script>`. These tags will be created for you.”* |
| Editor | Large code area (placeholder `...` in capture) |

Screenshot: `uskinned-javascript/01-custom-js.png`.

### Takeaway / UMBFY gap

Theme-scoped script injection. UMBFY Theme Designer **Advanced** already covers CSS/tokens/import — a **theme ExtraJs** (or site-level custom scripts) would be the parallel. Prefer CSP-safe delivery (hashed asset, no inline if policy requires).

**Best features:** clear “no script tags” warning; scope = this design only.

---

## 3. Advanced tab

| Control | Detail |
| --- | --- |
| Heading | **Custom CSS** |
| Help | *“Add optional CSS that should only apply to this design theme.”* |
| Editor | Multiline code editor (line numbers; empty in capture) |

Screenshot: `uskinned-advanced/01-custom-css.png`.

### Takeaway / UMBFY gap

Direct match for UMBFY Theme Designer **10. Advanced › CSS & developer** (overrides / ExtraCss). Keep syntax-highlighted editor + theme-scoped publish into hashed theme assets.

**Best features:** design-scoped CSS; simple single editor (don’t overbuild).

---

## 4. Full Design-node tab checklist

| Tab | Status | Doc |
| --- | --- | --- |
| Layout | Recorded | [uskinned-layout-reference.md](./uskinned-layout-reference.md) |
| Content | **Recorded** | this doc §1 |
| Colors | Recorded | [uskinned-colors-reference.md](./uskinned-colors-reference.md) |
| Spacing | Recorded | [uskinned-spacing-reference.md](./uskinned-spacing-reference.md) |
| Fonts | Recorded | [uskinned-fonts-reference.md](./uskinned-fonts-reference.md) |
| Design | Recorded | [uskinned-design-reference.md](./uskinned-design-reference.md) |
| JavaScript | **Recorded** | this doc §2 |
| Advanced | **Recorded** | this doc §3 |

---

## 5. Synthesis — what to build toward (not clone)

Priority UX from the full uSkinned capture:

1. **Clear domain tabs** (or equivalent left-nav groups) with one job each.  
2. **Palette + baseline + named combinations** (Colors) with live previews.  
3. **Font library → role assignment** with breakpoint metrics (Fonts).  
4. **Structured spacing** (widths, TRBL, H/V/Blur/Opacity shadows) + debug JSON (Spacing).  
5. **Reusable placement controls** (gradients, background anchors) (Colors / Design).  
6. **Layout chrome** with visual cards + responsive pairs (Layout).  
7. **Escape hatches:** Custom CSS + Custom JS scoped to the theme (Advanced / JavaScript).  
8. **Branding pickers** with plain-language help (Content) — site-level for UMBFY.

UMBFY should map these onto existing Theme recipe + Header/Footer designers + Background Editor, not re-create uSkinned’s document model.
