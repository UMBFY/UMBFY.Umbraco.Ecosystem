# Theme Designer UX Plan — “Anyone can set up the look”

**Status:** Product plan (post uSkinned reference capture) · **Phase A–E shipped** in 0.61–0.65; Phase E human sessions + Guide screenshots pending CleanHost attach  
**Goal:** A Theme Designer that feels as clear as the best of uSkinned, but **simpler for non-technical users**, powered by the existing UMBFY Theme Engine (recipe, registries, Header/Footer designers).  
**References:** [uskinned-*-reference.md](./references/) · [theme-designer-architecture.md](./theme-designer-architecture.md)

---

## 1. Vision (one sentence)

**Pick a starting look → tune brand colours and fonts with live preview → optionally deepen styles — never touch CSS unless you want to.**

### Success for a non-technical user

| They can… | Without… |
| --- | --- |
| Make the site “look like our brand” in under 10 minutes | Knowing hex, rem, breakpoints, or CSS |
| See the change on **their real pages** while editing | Guessing from abstract panels |
| Use plain words (Soft / Bold / Airy) and **pictures** | Dropdowns of token IDs |
| Stop after Essentials and still have a coherent site | Opening Advanced by accident |
| Undo / compare with saved | Fear of breaking production |

---

## 2. Design principles (non-negotiable)

1. **Jobs, not engineering domains** — organise by what the user wants (“Make it match our logo”), not by CSS categories alone.  
2. **Progressive disclosure** — **Start here** (Essentials) → **More control** → **Developer**. Default = Essentials only.  
3. **One decision at a time** — each panel: one headline, one short help line, one primary control group.  
4. **Show, don’t tell** — visual cards, live specimens, inline previews for colours/buttons/type.  
5. **Safe defaults** — Auto colours, WCAG hint, presets; bad values never ship broken CSS (already Normalize).  
6. **Live preview that works** — desktop/tablet/phone on real site pages; blank preview is a P0 bug.  
7. **Same language everywhere** — Theme, Header, Footer, block Design use the same words (Background, Soft corners…).  
8. **Escape hatch last** — Custom CSS/JS only behind “For developers”.

**We will not** clone uSkinned’s flat 80-key Spacing JSON or 5 breakpoints everywhere. We **will** steal their clarity: visual pickers, inline previews, library-then-assign fonts, structured shadows, named style packs.

---

## 3. Who it’s for

| Persona | Need | Mode they live in |
| --- | --- | --- |
| **Owner / marketer** | Brand colours, logo feel, fonts that “look premium” | Essentials only |
| **Editor** | Pick Content / Button / Section styles on blocks | Style pickers, not Theme |
| **Designer (light)** | Schemes, button packs, header look, spacing density | Essentials + More control |
| **Developer** | Tokens, import/export, Extra CSS/JS, locks | Developer |

---

## 4. User journey (happy path)

```
0. Open Designs hub (gallery of all themes)     ← see who’s who at a glance
1. Create Theme (or open an existing card)
2. Choose a starting preset (Studio / Minimal / Bold…)  ← 30 seconds
3. Essentials:
     Brand colours (main + optional second/accent)
     Fonts (pairing cards)
     Logo size / show name
4. Watch preview update on Home
5. Save and publish · optionally “Use on this site”
6. (Optional) More control: header/footer colours, button styles, section looks
7. (Optional) Developers: custom CSS, locks
```

**First-run checklist** (banner until done):

1. ☐ Starting look chosen  
2. ☐ Brand colour set  
3. ☐ Fonts chosen  
4. ☐ Preview looks right on Home  
5. ☐ Saved & published · site theme assigned  

### 4.1 Designs hub (theme gallery) — inspired by uSkinned Design list

Reference: [uskinned-designs-list-reference.md](./references/uskinned-designs-list-reference.md)

When the user opens **Global Configuration › site › Designs**, they should not only see a tree — they get a **gallery dashboard**:

| Element | Behaviour |
| --- | --- |
| **Create Theme** | Primary button → name + pick preset → opens Essentials |
| **Filter** | Type-ahead by theme name |
| **Theme cards** | Name · Published/Draft · Updated by · **3-colour strip** from recipe (primary / secondary / accent or bg) |
| **Card actions** | Open · Use as site theme · Duplicate · Delete (with confirm) |
| **Active badge** | “Site theme” on the card currently assigned to Site › Design |
| **How-to panel** | Plain steps: (1) Create/open theme (2) Edit colours/fonts (3) Set as site theme (4) Preview a page — **no server paths** in the main tip |
| **Developer note** | Collapsed: where generated CSS lives (`/assets/umbfy/…`) |

**Why:** Non-technical users understand “which look is which” from colour strips; they don’t hunt tree nodes or wonder how assignment works.

---

## 5. Information architecture (proposed)

Keep one Theme Designer property editor. Redesign **nav + modes** for clarity.

### Mode switch (top)

| Mode | Who | What shows |
| --- | --- | --- |
| **Essentials** | Everyone (default) | Preset, brand colours, fonts, logo, density/width shortcuts, WCAG |
| **Styles** | Designers | Content / Button / Section style libraries + schemes |
| **Chrome** | Designers | Header / Footer appearance + sticky/transparent behaviour |
| **Layout** | Designers | Container width, section spacing, corners/shadows, breakpoints (simple) |
| **Developer** | Dev | Tokens, Extra CSS, Extra JS, import/export, locks |

Map from today’s 01–10 groups (don’t throw away registries — regroup presentation).

### Essentials panels (target)

| Panel | Controls (plain language) |
| --- | --- |
| **Starting look** | Preset cards with thumbnail |
| **Brand colours** | Main colour · Second · Accent · Auto · “Text is easy to read” |
| **Page feel** | Light / Warm / Cool / Dark sections (page & surfaces) |
| **Fonts** | Pairing cards (Modern, Editorial…) + optional “Add a font” |
| **Size & space** | Site width (Narrow/Standard/Wide) · Space (Compact/Balanced/Airy) |
| **Corners & buttons** | Soft/Sharp · Square/Pill · Button text Normal/CAPITALS |

### Styles mode (named packs — best of uSkinned Colors)

| Library | User sees | Engine |
| --- | --- | --- |
| **Text looks** | Cards: Default + “Look 1…” with live text sample | Content Styles `umbfy-cN` |
| **Button looks** | Cards: Default + customs with Normal/Hover preview | Button Styles `umbfy-btn-N` |
| **Section looks** | Cards: background + padding sample | Section Styles `umbfy-sN` |
| **Colour packs** | Named schemes for pods (optional rename of schemes UI) | Colour schemes |

### Chrome mode (best of uSkinned Layout + Header colours)

| Panel | Controls |
| --- | --- |
| **Header look** | Link to Header designer for layout cards; Theme owns colours (bg, nav, hover, active, sticky, CTA button style) |
| **Footer look** | Same pattern for footer palette |
| **Header behaviour** | Sticky on/off · Transparent over hero (large/small if we add responsive) |

Layout presets stay in **Header/Footer designers** (visual cards) — Theme does not duplicate 20 numbered headers.

### Layout mode (best of uSkinned Spacing — simplified)

| Panel | Controls (not 80 flat keys) |
| --- | --- |
| **Page width** | Narrow / Standard / Wide / Full |
| **Section space** | Compact / Balanced / Airy (+ optional custom) |
| **Corners** | Sharp → Soft → Rounded → Extra |
| **Shadows** | None / Soft / Strong — advanced: H/V/Blur/Opacity |
| **Breakpoints** | Default / Compact / Wide (presets) — hide raw rem unless Developer |

### Developer mode

| Panel | Controls |
| --- | --- |
| **Custom CSS** | Code editor, theme-scoped (like uSkinned Advanced) |
| **Custom JS** | Optional theme-scoped JS (like uSkinned JS tab) — CSP-aware |
| **Tokens & export** | Copy tokens, import/export recipe JSON |
| **Locks** | What editors may change |

**Branding (logo/favicon):** stay on **Site › Company** (clearer than Design›Content). Theme only: logo height / show name.

---

## 6. Full feature catalogue

### P0 — Must have for “anyone can set up”

| # | Feature | Why | Basis |
| --- | --- | --- | --- |
| P0.1 | **Working live preview** (real pages, D/T/P) | Trust | Fix blank preview |
| P0.2 | **Essentials-only first run** | Reduce overwhelm | Existing Essentials + stronger default |
| P0.3 | **Preset gallery with visuals** | Instant win | Existing presets + thumbnails |
| P0.4 | **Brand colour + Auto + WCAG** | Brand match | Exists — polish copy |
| P0.5 | **Font pairing cards + specimen** | Non-scary type | uSkinned Fonts + our pairings |
| P0.6 | **Plain-language density/width/shape** | Layout without numbers | Exists — promote to Essentials |
| P0.7 | **First-run checklist** | Guided setup | New |
| P0.8 | **Compare with saved / Undo panel** | Safety | Partial — strengthen |
| P0.9 | **Designs hub gallery** (cards + colour strip + Create + “Use on site” + how-to) | Find/assign themes without confusion | uSkinned Design list |

### P1 — “Looks professional” without a designer

| # | Feature | Why | Basis |
| --- | --- | --- | --- |
| P1.1 | **Inline previews** for Content / Button / Section / schemes | See before pick | uSkinned Colors |
| P1.2 | **Button Normal + Hover twin preview** | Instant CTA confidence | uSkinned |
| P1.3 | **Add Text/Button/Section look** with friendly names + stable ids under the hood | Unlimited styles, simple UI | Registries exist |
| P1.4 | **Header/Footer colour panels** with Inherit defaults | Chrome without CSS | R06 exists |
| P1.5 | **Shared solid/gradient control** (optional) | Rich backgrounds | uSkinned — feature-flag |
| P1.6 | **Background placement pad** (cover/repeat + 3×3 anchor) | One control everywhere | Align Background Editor |
| P1.7 | **Style pickers on blocks** with Theme Default cards | Editors reuse Theme looks | PEs exist |

### P2 — Power / polish

| # | Feature | Why |
| --- | --- | --- |
| P2.1 | Font **library** (multi-face) then assign to Body / Headings / Buttons / Nav | uSkinned library-first |
| P2.2 | Per-role type metrics (size per breakpoint) with **3** breakpoints first | Simpler than 5 |
| P2.3 | Structured shadow editor (H/V/Blur/Opacity) behind “Custom shadow” | uSkinned Spacing |
| P2.4 | Logo TRBL / header height small·large | Header polish |
| P2.5 | Label/badge colour packs | Commerce / highlights |
| P2.6 | Theme Custom JS (scoped) | uSkinned JS |
| P2.7 | Theme compare / A-B preset | Marketing |

### P3 — Explicitly out of scope (for now)

- Cloning uSkinned’s 20 numbered header layouts inside Theme Designer  
- Flat mega JSON Spacing tab with 80 keys  
- Adobe Fonts (unless product asks)  
- Per-design logo/favicon displacing Site Company (unless multi-brand requires it)  
- Visual page builder (Component Playground / VE stay separate)

---

## 7. How we achieve it (phased delivery)

### Phase A — Trust & Essentials (ship first)

**Outcome:** Blank preview gone; Essentials path is the product; themes are findable.

1. Fix Theme Designer live preview (P0).  
2. Redesign Essentials strip: Preset → Colours → Fonts → Size & space → Corners.  
3. First-run checklist + stronger empty states.  
4. Pairing cards with font specimen.  
5. Copy pass: no jargon in Essentials (`rem`, `token`, `schema`).  
6. **Designs hub gallery** on the Designs folder (cards, colour strip, Create, Use as site theme, how-to).

**Exit:** Non-tech user can brand a new Agency site in &lt;10 minutes with preview — and find/switch themes from a clear gallery.

### Phase B — Styles you can see

**Outcome:** Registries feel like “looks”, not databases.

1. Inline live previews on Content / Button / Section style cards.  
2. Button Normal/Hover twin preview.  
3. Friendly display names; ids (`umbfy-c1`) secondary/badge only.  
4. Colour scheme editor with same preview card pattern.  
5. Block pickers show Theme Default + named looks with thumbnails.

**Exit:** Editors pick looks on blocks without opening Theme.

### Phase C — Chrome & placement

**Outcome:** Header/Footer colours and backgrounds feel guided.

1. Chrome mode: Header/Footer palettes with plain labels + Inherit.  
2. Deep-link “Edit header layout” → Header designer (visual cards).  
3. Unify Background Placement control (scale + anchor + opacity) in Theme + Background Editor.  
4. Optional solid/gradient for page/header/footer surfaces.

**Exit:** Sticky/transparent/header colours adjustable without a developer.

### Phase D — Type library & spacing depth

**Outcome:** Typography and spacing match “designer light” needs.

1. Multi-font library (System/Google/Custom) → assign Body/Headings/Buttons.  
2. Optional per-role sizes at **phone / tablet / desktop**.  
3. Custom shadow structured fields; button padding S/M/L if needed.  
4. Developer: Custom CSS polish + optional Custom JS.

**Exit:** Agency sites can match brand guidelines without hand CSS 90% of the time.

### Phase E — Measure & harden *(0.65.0)*

See [THEME-DESIGNER-PHASE-E.md](./THEME-DESIGNER-PHASE-E.md).

1. ~~Telemetry hooks~~ — `umbfy:theme-designer` events.  
2. ~~Accessibility automated audit~~ — preset AA + Custom CSS gate.  
3. Usability protocol documented — **5 human sessions pending**.  
4. Editor Guide screenshot checklist — **capture on CleanHost pending**.

---

## 8. Mapping: uSkinned → UMBFY (where it lives)

| uSkinned tab | UMBFY home | Notes |
| --- | --- | --- |
| Content (logo/favicon) | Site › Company | Theme: logo size only |
| Colors | Essentials + Styles mode | Palette list = future; schemes + registries = now |
| Fonts | Essentials + Phase D library | Pairings first |
| Spacing | Layout mode (simplified) | Not 80 keys |
| Layout | Header/Footer designers + Chrome mode | Visual cards stay in designers |
| Design (bg images) | Background Editor + Chrome media | Shared placement control |
| JavaScript | Developer › Custom JS | Later |
| Advanced | Developer › Custom CSS | Exists |

---

## 9. UI patterns (reuse everywhere)

| Pattern | Use |
| --- | --- |
| **Visual option cards** | Presets, header layouts, pairings, shape |
| **Swatch + label** | Colours |
| **Inline preview card** | Schemes, content/button/section looks |
| **Twin state preview** | Buttons Normal/Hover |
| **Specimen box** | Fonts / type roles |
| **Segmented Soft/Sharp** | Shape, density |
| **3×3 pad** | Gradient direction, bg anchor |
| **Unit-in-field** | Only when numbers are unavoidable |
| **Inherit** | Chrome colours default |

---

## 10. Risks & mitigations

| Risk | Mitigation |
| --- | --- |
| Too many modes confuse users | Default Essentials; other modes behind “More” |
| Preview still blank | Phase A gate — no Styles polish until preview green |
| Duplicate Header settings | Theme = appearance; Designer = layout; deep links |
| Gradient/JS complexity | Feature flags; off by default |
| Registry IDs scare users | Show “Look name”; id in badge / advanced only |

---

## 11. Definition of done (product)

- [x] Non-technical user completes Essentials checklist without training *(Phase A UI)*  
- [x] Live preview reliable on Home + one inner page *(same-origin fix, Phase A)*  
- [x] Content/Button/Section looks have visible samples *(Phase B)*  
- [x] Header/Footer colours adjustable with Inherit *(Phase C)*  
- [x] Developer CSS path documented; JS optional *(Phase D + Editor Guide)*  
- [ ] Editor Guide updated with **screenshots** *(Phase E — capture on CleanHost; checklist in PHASE-E doc)*  
- [x] No regression on recipe schema 3 / registries *(tests green through 0.65)*  
- [x] Telemetry hooks for Essentials vs All + checklist *(0.65)*  
- [x] Automated a11y audit on presets *(0.65)*  

### Phase E remaining (operational)

1. Usability sessions (5 non-tech users brand a kit) — protocol in PHASE-E doc.  
2. Wire host analytics to `umbfy:theme-designer` if desired.  
3. Fresh Editor Guide screenshots after 0.65 CleanHost install.

---

*This plan intentionally prefers fewer, clearer controls over feature parity with uSkinned. Parity is measured by “can a non-tech user achieve a polished brand look?”, not by matching every field.*
