# uSkinned Theme Design — Fonts & Typography reference (captured)

**Status:** Reference capture — **not** a clone spec.  
**Intent:** Best UX for UMBFY Font families + Body & headings — similar clarity, not a copy.  
**Source:** uSkinned Design node (`Content › Design › UMBFY`), **Fonts** tab.  
**Assets:** [`references/uskinned-fonts/`](./uskinned-fonts/)  
**Companions:** [uskinned-layout-reference.md](./uskinned-layout-reference.md) · [uskinned-colors-reference.md](./uskinned-colors-reference.md)

---

## 1. Tab shell

**Fonts** tab under **Style fonts** has two big ideas:

1. **Font library** — register faces (System / Google / Adobe / Custom); each entry becomes selectable below.  
2. **Typography** — assign a library font + metrics + **5-breakpoint sizes** to each text role (Body, Headings, Heading sizes, Secondary headings, Intros, Blockquotes, Buttons, Navigation, Logo…).

---

## 2. Font library

Copy: *“Build up a library of fonts… System, Google, Adobe and Custom… available for selection when assigning fonts to typography elements below.”*

### Per font entry

| Control | Detail |
| --- | --- |
| Title | e.g. `Space Grotesk normal 500`, `Inter normal 400` |
| Row actions | Drag reorder · Delete · Expand |
| **Source** | Large cards: **SYSTEM** · **GOOGLE** · **ADOBE** · **CUSTOM** |
| Google fields | Search Google Fonts · Font family · Font style · Font weight |
| Preview | Pangram + A–Z + a–z + 0–9 in the chosen face |
| Add | **+ Add font** |

Examples in capture: Space Grotesk 500, Plus Jakarta Sans 600, Sora 500, Manrope 500, Inter 400.

Screenshots: `01`–`03`.

**Takeaway:** library-first (many faces) then role assignment — stronger than only “heading font / body font”. Adobe + Custom sources are first-class. Live specimen preview per entry.

**UMBFY today:** Font families panel (heading/body + Google/self-host) + pairings. Direction: optional multi-entry **font library** feeding Typography roles.

---

## 3. Shared typography role editor

Every role accordion (Body, H1, Heading Small, …) uses the same control set:

### Metrics

| Field | Unit / options | Examples |
| --- | --- | --- |
| **FONT** | Dropdown from library | Sora, Space Grotesk, Manrope |
| **LINE HEIGHT** | **%** | Body 150 · H1 120 · Intro 140 |
| **LETTER SPACING** | **PX** (can be negative) | 0 · -0.06 · 1.5 |
| **TEXT TRANSFORM** | None / Uppercase / … | Secondary Heading Small → Uppercase |

### Responsive font sizes (5 breakpoints)

| Breakpoint | Notes |
| --- | --- |
| **Desktop** | Full-width row · device icon · **eye** toggle (active = highlighted) |
| **Laptop** | Half grid |
| **Tablet** | Half grid |
| **Mobile (Landscape)** | Half grid |
| **Mobile (Portrait)** | Half grid |

All sizes in **PX**. Eye likely marks which viewport drives the live preview / override.

### Live preview (right)

Same specimen as library: pangram, alphabets, digits — updates with font + transform + spacing.

---

## 4. Typography role catalogue (observed)

| Group | Roles | Notes |
| --- | --- | --- |
| **Typography → Body** | Body | Base body face/size (16px across breakpoints in capture) |
| **Headings** | H1 · H2 · H3 · H4 | Semantic HTML levels; H1 e.g. 50→45→40→35→30 px |
| **Heading Sizes** | Heading Small · Medium · Large | Style scale independent of H1–H4 (e.g. Small 24/24/22/22/20) |
| **Secondary Headings** | Small · Medium · Large | Often uppercase + tracking (eyebrow / kicker) |
| **Intros** | Intro Small · Medium · Large | Lead / standfirst |
| **Blockquotes** | Small · Medium · Large | Quote face |
| **Buttons** | Button Small · Medium · Large | CTA label type |
| **Navigation** | Main Nav · Main Nav Dropdown · Secondary Nav · Sub Nav · Footer Nav · Breadcrumb Nav · Anchor Nav · Accordion Tab Nav | Chrome type per nav surface |
| **Logo** | Logo | Text logo typography (accordion under Logo heading) |

Screenshots: `04`–`13`.

**Takeaway:** splits **semantic headings (H1–H4)** from **display size roles** (Heading Small/Medium/Large) and **secondary / intro / quote / button / nav** — very granular. UMBFY should not copy every role blindly; pick high-value ones.

---

## 5. Best features to adopt

1. **Font library → then assign** (multi-source: System / Google / Adobe / Custom).  
2. **Reusable role editor** (font, LH %, tracking px, transform, 5 sizes, preview).  
3. **Breakpoint size grid** with device icons + preview eye.  
4. **Separate scales:** body · H1–H4 · display sizes · secondary (eyebrow) · intro · button · nav.  
5. **Inline specimen** on every expanded role.  
6. Units **inside** the field (PX / %).

**Adopt carefully / skip:** five breakpoints if UMBFY already uses three (phone/tablet/desktop) — map rather than explode; Adobe only if we ship kit integration; don’t require every nav subtype on day one.

---

## 6. Gap map vs UMBFY (0.60)

| uSkinned Fonts | UMBFY today | Direction |
| --- | --- | --- |
| Multi-entry font library | Heading + body (+ Google hosting) | Expand to library list with style/weight rows |
| Adobe / Custom sources | Google + custom files (partial) | Keep Custom; Adobe later if needed |
| Per-role font pick from library | Global heading/body families | Optional role overrides (H1, button, nav) |
| Line height % · tracking px · transform | Type scale presets / dramatic headings | Expose per-role metrics in Body & headings |
| 5 breakpoint px sizes | Type scale + breakpoints preset | Align to Theme breakpoints (3 or 5) |
| Heading sizes vs H1–H4 | Display roles in type system | Map to existing type roles / Content Styles |
| Secondary / Intro / Blockquote / Button / Nav type | Partial (button case, nav CSS) | Prioritise Button type + Nav type + Eyebrow |
| Live specimen | Limited | Add specimen to Font families + type panels |

---

## 7. Capture log

| Date | Tab | Status |
| --- | --- | --- |
| 2026-10-18 | Layout | Recorded |
| 2026-10-18 | Colors | Recorded |
| 2026-10-18 | **Fonts** | **Recorded** |
| 2026-10-18 | Design | Recorded — [uskinned-design-reference.md](./uskinned-design-reference.md) |
| 2026-10-18 | Spacing | Recorded — [uskinned-spacing-reference.md](./uskinned-spacing-reference.md) |
| 2026-10-18 | Content / JavaScript / Advanced | Recorded — [uskinned-remaining-reference.md](./uskinned-remaining-reference.md) |
