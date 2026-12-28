# uSkinned Theme Design — Colors reference (captured)

**Status:** Reference capture — **not** a clone spec.  
**Intent:** Best UX patterns for UMBFY Theme Designer colours / schemes / button styles — similar clarity, not a copy.  
**Source:** Screenshots from uSkinned Design node (`Content › Design › UMBFY`), **Colors** tab.  
**Assets:** [`references/uskinned-colors/`](./uskinned-colors/)  
**Companion:** [uskinned-layout-reference.md](./uskinned-layout-reference.md)

---

## 1. Tab shell

**Colors** sits in the same horizontal Design tabs as Layout. Page heading: **Style colors**.

Big idea from the UI copy: *“Manage palette, baseline, content, button, and label color combinations from one place.”*

So Colors is **five layers**:

1. **Shared palette** (token swatches for pickers)  
2. **Baseline colours** (global chrome + body/content/button defaults)  
3. **Content colours** (named combinations `c1`, `c2`, … for pods/components)  
4. **Button colours** (named combinations `c1-btn`, …)  
5. **Label colours** (named badge/pill combinations)

---

## 2. Color palette (shared swatches)

| UI | Detail |
| --- | --- |
| Badge | “18 palette colors” |
| Grid | Large swatches · drag reorder · delete |
| Action | **+ Add palette colour** |
| Purpose | “Your choices will appear within the color picker for easy selection.” |

**Takeaway:** a **curated brand palette** feeds all pickers (baseline, schemes, buttons). UMBFY today leans on main/secondary/accent + schemes; a first-class **palette list** would match this clarity.

Screenshot: `01-palette-and-baseline.png`.

---

## 3. Baseline colours (site chrome defaults)

Intro: *“Build up the baseline color palette of your theme.”*

Accordion of **surfaces**, each with optional **SOLID / GRADIENT** fill and role swatches.

### 3.1 Shared fill editor (Solid vs Gradient)

Used on Body, Header, Navigation dropdowns, Content, Button, Footer, Content colours, Button colours, Labels:

| Control | Options |
| --- | --- |
| Fill mode | **SOLID** · **GRADIENT** |
| Solid | Single **Background** (or Color) swatch |
| Gradient | **Color 1** · **Color 2** · **LINEAR** / **RADIAL** · **Direction** 3×3 arrow pad (8 directions, no center) |

Screenshots: `02-body-gradient.png`, `07-navigation-dropdowns.png`.

### 3.2 Baseline surfaces observed

| Surface | Fields | Preview |
| --- | --- | --- |
| **Body** | Solid/Gradient background | Accordion swatch |
| **Header** | Solid/Gradient · Background · Text · Borders · Highlight | — |
| **Logo** | Link · Link hover | — |
| **Main navigation** | Link · Link hover · Link active | Header swatch = link colour |
| **Secondary navigation** | Link · Link hover | — |
| **Navigation dropdowns** | Fill (solid/gradient) · Link · Link hover · Link active | — |
| **Content** | Background · Heading · Secondary heading · Text · Link · Link hover · Border · Highlight background · Highlight text | **Live preview card** (headings, body, link, mark, bordered cells) |
| **Button** | Default: fill · Background · Text · Border · Hover: fill · Background · Text hover · Border hover | **Normal / Hover** button previews |
| **Footer** | Background · Heading · Secondary heading · Text · Link · Link hover · Border · Highlight | Live preview card (dark footer sample) |

Screenshots: `03-header.png` … `10-footer.png`.

**Takeaway for UMBFY:** maps closely to Theme **Header/Footer chrome palettes** + page surfaces + default Content/Button styles — but uSkinned adds:

- Solid/**gradient** on chrome and content  
- **Secondary heading** + **highlight** (mark) roles  
- **Inline live previews** beside Content / Button / Footer  
- Explicit **Logo** link colours separate from main nav  

---

## 4. Content colours (named combinations)

Copy: *“Build up a full range of content color combinations. These are used across pods and components.”*

| Pattern | Detail |
| --- | --- |
| IDs | `c1`, `c2`, `c3`, … (sequential) |
| Row chrome | Swatch · id · drag · delete · expand |
| Fields (per item) | Same role set as baseline **Content** (solid/gradient + bg/headings/text/links/border/highlights) |
| Preview | Live sample card per expanded item |
| Action | **+ Add content** |

Screenshots: `11-content-colours-c1.png`, `12-content-colours-list.png`.

**UMBFY parallel:** Content Style registry (`umbfy-cN` / `umbfy-content-default`) + Colour schemes. uSkinned’s **content colours** are essentially **named surface schemes with typography roles**, previewed inline — strong UX target for Theme Designer **04. Content Styles** / schemes UI.

---

## 5. Button colours (named combinations)

Copy: *“Build up a full range of button color combinations to be used throughout the site.”*

| Pattern | Detail |
| --- | --- |
| IDs | e.g. `c1-btn` |
| Default state | SOLID/GRADIENT · Background (+ text/border in grid) |
| Hover state | SOLID/GRADIENT · Background · Hover text · Hover border |
| Preview | Default + Hover buttons (“Primary action”) |
| Action | **+ Add button** |

Screenshot: `13-button-colours.png` (also baseline button in `09-button-baseline.png`).

**UMBFY parallel:** Button Style registry (`umbfy-btn-N`). Adopt **default/hover split + live twin preview**; keep UMBFY kind/scheme/shape/size model rather than colour-only if we already have richer button recipes.

---

## 6. Label colours (named combinations)

Copy: *“Build up a full range of label color combinations to be used to highlight text… Product Pages…”*

| Pattern | Detail |
| --- | --- |
| IDs | Label 1, … |
| Fields | SOLID/GRADIENT · Background · Text |
| Preview | Pill “Featured label” |
| Action | **+ Add label** |

Screenshot: `14-label-colours.png`.

**UMBFY parallel:** no first-class Label style registry yet — candidate for badges/chips (commerce / highlights) or a thin Content Style “pill” preset.

---

## 7. Best features to adopt (Colors)

1. **One Colors tab** that owns palette + baseline chrome + reusable content/button/label combinations.  
2. **Shared palette** feeding every picker.  
3. **Solid / Gradient** with linear/radial + direction pad (reusable control).  
4. **Role-complete content schemes:** background, H1-like heading, secondary heading, text, link, link hover, border, highlight bg/text.  
5. **Inline live previews** for Content / Button / Footer (and button Normal vs Hover).  
6. **Sequential named registries** (`c1`, `c1-btn`) with reorder/delete — same idea as `umbfy-cN` / `umbfy-btn-N`.  
7. **Baseline vs combination:** baseline = site defaults; combinations = pickable packs for pods.

**Avoid copying blindly:** gradient everywhere (performance / contrast risk); product-specific “Label” naming; opaque `c1` without friendly titles (UMBFY should keep display names + stable ids).

---

## 8. Gap map vs UMBFY Theme Engine (0.60)

| uSkinned Colors | UMBFY today | Direction |
| --- | --- | --- |
| 18-swatch palette list | Main / second / accent (+ schemes) | Optional **palette** array for picker chips |
| Baseline Body / Header / Nav / Footer | Colors + Header/Footer chrome + Page & surfaces | Align field names; add secondary heading / highlight / border where missing |
| Solid + Gradient backgrounds | Mostly solid tokens / ExtraCss | Shared gradient value type if product wants it |
| Content colours `cN` + preview | Content Styles + Colour schemes | Richer scheme editor + **inline preview** |
| Button colours `cN-btn` + hover preview | Button Styles registry | Twin Normal/Hover preview in Button Styles panel |
| Label colours | — | New small registry or Content Style kind |
| Logo link colours | Logo media + header fg | Optional logo link tokens under Header Styles |

---

## 9. Capture log

| Date | Tab | Status |
| --- | --- | --- |
| 2026-10-18 | Layout | Recorded |
| 2026-10-18 | **Colors** | **Recorded** |
| 2026-10-18 | Fonts | Recorded — [uskinned-fonts-reference.md](./uskinned-fonts-reference.md) |
| 2026-10-18 | Design | Recorded — [uskinned-design-reference.md](./uskinned-design-reference.md) |
| 2026-10-18 | Spacing | Recorded — [uskinned-spacing-reference.md](./uskinned-spacing-reference.md) |
| 2026-10-18 | Content / JavaScript / Advanced | Recorded — [uskinned-remaining-reference.md](./uskinned-remaining-reference.md) |
