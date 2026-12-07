# uSkinned Theme Design — Layout reference (captured)

**Status:** Reference capture — **not** a clone spec.  
**Intent:** Learn structure and best UX patterns for a future UMBFY Theme Designer that is **similar in clarity**, not a pixel-perfect copy of uSkinned.  
**Source:** Screenshots from a live uSkinned Design node (`Content › Design › UMBFY`), Layout tab.  
**Assets:** [`references/uskinned-layout/`](./uskinned-layout/)

**Full tab set captured.** Colors · Fonts · Design · Spacing · [Content / JavaScript / Advanced](./uskinned-remaining-reference.md).

---

## 1. Shell IA (whole Design node)

uSkinned uses a **horizontal tab strip** on the Design document (not a left-nav of panels):

| Tab | Role (from labels) |
| --- | --- |
| **Layout** | Structure / chrome / global interaction patterns (this capture) |
| **Content** | Logo + favicon — [uskinned-remaining-reference.md](./uskinned-remaining-reference.md) |
| **Colors** | Palette + baseline chrome + content/button/label combinations — [uskinned-colors-reference.md](./uskinned-colors-reference.md) |
| **Spacing** | Widths, padding, radii, shadows — [uskinned-spacing-reference.md](./uskinned-spacing-reference.md) |
| **Fonts** | Font library + typography roles — [uskinned-fonts-reference.md](./uskinned-fonts-reference.md) |
| **Design** | Body / Header / Footer background media — [uskinned-design-reference.md](./uskinned-design-reference.md) |
| **JavaScript** | Custom JS — [uskinned-remaining-reference.md](./uskinned-remaining-reference.md) |
| **Advanced** | Custom CSS — [uskinned-remaining-reference.md](./uskinned-remaining-reference.md) |

**Tree:** `Design › Wireframe | UMBFY | Cosmic Minimal` — multiple named designs under one folder.

**Editor chrome:** Title field on the node · Content / Info · Save / Save and publish. No live preview column in these shots (preview may be elsewhere).

### UX patterns worth keeping (best features)

1. **Top-level tabs** for big domains (Layout vs Colors vs Fonts) — scannable.
2. **Accordion sections** inside a tab for long forms (Site Header → … → Miscellaneous).
3. **Visual card pickers** for layout enums (header 01–20, burger styles, icon sets) — wireframe glyphs, not only dropdowns.
4. **Boolean toggles** with plain-language labels (Show header on scroll, Transparent header, Image zoom).
5. **Breakpoint split** where it matters (header layout / sticky / transparent for **large** vs **small** screens).
6. **Debug value** JSON — transparent stored model for support and authors.

---

## 2. Layout tab — accordion map

Under **Style layout**:

| # | Section | Contents |
| --- | --- | --- |
| 1 | **Site Header** | Large + small header layout pickers; sticky/scroll; transparent |
| 2 | **Navigation** | Mega menu toggle; burger line style |
| 3 | **Icons** | Global directional icons; breadcrumb direction |
| 4 | **Headings** | Heading order (info); heading separators |
| 5 | **Images** | Image zoom on hover; lazy-load blur transition |
| 6 | **Links** | Underline initial/hover per link surface |
| 7 | **Miscellaneous** | Back to top; notification position |
| 8 | **Debug value** | Raw JSON of the Layout property |

Screenshots: `01-layout-accordion.png` … `11-debug-json.png`.

---

## 3. Site Header

### Large screens

- **Header on large screens:** visual grid of **20** layouts (`01`–`20`). Wireframe cards (logo / nav / CTA positions). Example selection: **05**.
- **SHOW HEADER ON SCROLL:** toggle (large) — example **Off**.
- **TRANSPARENT HEADER:** toggle (large) — example **Off**.

### Small screens

- **Header on small screens:** visual grid of **4** layouts (`01`–`04`), hamburger variants. Example: **01**.
- **SHOW HEADER ON SCROLL:** toggle (small) — example **On**.
- **TRANSPARENT HEADER:** toggle (small) — example **Off**.

**Takeaway for UMBFY:** we already split Header **layout** (Header designer presets) from Theme Designer **appearance**. uSkinned puts **layout pickers + sticky/transparent** in the Design/Layout tab with **responsive pairs**. A strong UMBFY version could offer responsive header layout/sticky/transparent **either** in Header designer **or** as Theme “chrome behaviour” — without duplicating 20 opaque numbered layouts unless we have real wireframes.

---

## 4. Navigation

| Control | Type | Example |
| --- | --- | --- |
| **MEGA MENU** | Toggle — “Style modal window links in the main navigation as a mega menu.” | Off in one shot; JSON shows `mainNavModalMegaStyle: true` in the capture dump |
| **NUMBER OF LINES** (burger) | Visual cards: **2 even**, **2 uneven**, **3 even**, **3 uneven** | **2 even** selected |

**Takeaway:** burger icon style + mega-menu behaviour are **theme-global**, not per-page. UMBFY Menu designer already owns mega structure; a Theme Layout-like panel could own **burger glyph** and global mega presentation tokens.

---

## 5. Icons

| Control | Options | Example |
| --- | --- | --- |
| **Directional icons** (nav dropdowns, back-to-top, etc.) | Triangle · **Arrow** · Chevron | Arrow |
| **Breadcrumb icon direction** | **Forward** · Backward | Forward |

**Takeaway:** one global “chevron language” — high value, low cost. Maps cleanly to CSS / icon sprite tokens.

---

## 6. Headings

| Control | Notes |
| --- | --- |
| **Heading order** | Read-only in Visual Designer; “go to design node **current design** …” — structural setting lives on the Design document, not the visual overlay. |
| **Heading separators** | Multi-select style cards: Above headings · Below headings · **Above secondary headings** · Below secondary headings |

**Takeaway:** separators are global ornament tokens. UMBFY already has rich heading type scales; separators would be **optional chrome**, not a replacement for Content Styles / Heading Editor.

---

## 7. Images

| Control | Type | Example |
| --- | --- | --- |
| **IMAGE ZOOM** | Toggle — global hover zoom | On |
| **BLUR TRANSITION** (lazy load) | Toggle — blur-in while lazy loading | On |

**Takeaway:** site-wide media motion/performance defaults — good Theme “Images / Motion” candidates.

---

## 8. Links

Per **surface**, two toggles: **UNDERLINE ON INITIAL** · **UNDERLINE ON HOVER**.

Surfaces observed:

- Logo link  
- Main navigation links  
- Secondary navigation links  
- Content links  
- Footer links  
- Button links  

Example capture: all underline toggles **Off**.

**Takeaway:** granular link decoration by chrome surface — aligns with Theme Header/Footer palettes + body link tokens. Prefer a compact matrix UI over six identical accordion blocks if we adopt this.

---

## 9. Miscellaneous

| Feature | Controls | Example |
| --- | --- | --- |
| **Back to top** | DISPLAY toggle · POSITION Left / Center / **Right** | Display On, Right |
| **Notification** | POSITION Left / Center / Right | **Left** |

**Takeaway:** utility chrome placement — optional Theme utilities, or Site Settings / Global config.

---

## 10. Stored JSON model (Debug value)

Exact keys from the capture (`11-debug-json.png`):

```json
{
  "headerSmall": "header-01-sm",
  "headerLarge": "header-05-lg",
  "showHeaderScrollSmall": true,
  "showHeaderScrollLarge": false,
  "transparentLargeHeader": false,
  "transparentSmallHeader": false,
  "burgerNavStyle": "expand-2-bars expand-even-lines",
  "mainNavModalMegaStyle": true,
  "arrowStyle": "directional-icons-arrow",
  "headingStyles": "has-secondary-heading-seperator-above",
  "headingOrder": "secondary-heading-first",
  "breadcrumbDirection": "breadcrumb-forward",
  "logoLinkUnderlineInitial": false,
  "logoLinkUnderlineHover": false,
  "mainNavLinkUnderlineInitial": false,
  "mainNavLinkUnderlineHover": false,
  "secondaryNavLinkUnderlineInitial": false,
  "secondaryNavLinkUnderlineHover": false,
  "contentLinkUnderlineInitial": false,
  "contentLinkUnderlineHover": false,
  "footerLinkUnderlineInitial": false,
  "footerLinkUnderlineHover": false,
  "buttonLinkUnderlineInitial": false,
  "buttonLinkUnderlineHover": false,
  "displayBackToTopOption": true,
  "backToTopHorizontalPosition": "position-right",
  "notificationHorizontalPosition": "position-left",
  "imageZoomEffect": true,
  "imageBlur": true
}
```

Notes:

- Header layouts are **string tokens** (`header-05-lg`, `header-01-sm`), not free-form CSS.
- Burger style is a **space-joined token list** (`expand-2-bars expand-even-lines`).
- Heading separator is a **single class-like token** (typo “seperator” in their payload).
- Booleans dominate interaction chrome; enums use stable ids.

---

## 11. UMBFY today vs this Layout tab

| uSkinned Layout capability | UMBFY today (Starter Kit Theme Engine) | Suggested direction |
| --- | --- | --- |
| Tabbed Design doc (Layout / Colors / …) | Theme Designer left-nav **01–10** + separate Header/Footer/Menu designers | Keep UMBFY’s recipe model; optionally present **Layout-like** groups with visual cards |
| 20 / 4 header layout cards | Header designer style grid (Standard, Floating, Landing, …) | Enrich wireframe cards; add **small-screen** variant if missing |
| Sticky + transparent per breakpoint | Header designer sticky / transparent-over-hero | Add explicit **large vs small** sticky/transparent if product wants parity |
| Burger line styles | Limited / CSS defaults | Small Theme or Menu token set |
| Mega menu global flag | Menu designer mega entries | Keep structure in Menu; optional Theme presentation flag |
| Directional + breadcrumb icons | Partial (breadcrumb PE exists) | Global icon language tokens |
| Heading separators | Not a first-class Theme control | Optional ornament under Typography / Content Styles |
| Link underline matrix | Link + hover colours; not per-surface underline | Compact matrix under Colors or Layout |
| Image zoom / blur lazy | Component / site CSS ad hoc | Theme motion / media defaults |
| Back to top / notification position | Not Theme Designer | Site utilities or Theme miscellaneous |
| Debug JSON | Recipe + Advanced import/export | Keep Advanced JSON; optional per-panel debug |

**Do not copy:** numbered opaque layouts without our own wireframes; uSkinned naming; Visual Designer vs Design-node split if it fights Umbraco content model.

**Do adopt:** responsive pairs, visual enums, accordion within a domain tab, surface-scoped link rules, debug transparency.

---

## 12. Capture log

| Date | Tab | Status |
| --- | --- | --- |
| 2026-10-18 | **Layout** (full accordion + debug JSON) | **Recorded** |
| 2026-10-18 | **Colors** | **Recorded** — [uskinned-colors-reference.md](./uskinned-colors-reference.md) |
| 2026-10-18 | **Fonts** | **Recorded** — [uskinned-fonts-reference.md](./uskinned-fonts-reference.md) |
| 2026-10-18 | **Design** | **Recorded** — [uskinned-design-reference.md](./uskinned-design-reference.md) |
| 2026-10-18 | **Spacing** | **Recorded** — [uskinned-spacing-reference.md](./uskinned-spacing-reference.md) |
| 2026-10-18 | **Content / JavaScript / Advanced** | **Recorded** — [uskinned-remaining-reference.md](./uskinned-remaining-reference.md) |

**All Design-node tabs captured.** Further screenshots can deepen individual sections.

---

## 13. Related UMBFY docs

- [theme-designer-architecture.md](../theme-designer-architecture.md) — target 01–10 IA  
- [theme-header-footer-palettes.md](../theme-header-footer-palettes.md) — chrome colours  
- [THEME-DESIGNER.md](../../THEME-DESIGNER.md) — product overview  
- [HEADER-STYLES.md](../../HEADER-STYLES.md) / [FOOTER-STYLES.md](../../FOOTER-STYLES.md) — layout presets outside Theme recipe
