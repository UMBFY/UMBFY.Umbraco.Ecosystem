# uSkinned Theme Design — Design tab reference (captured)

**Status:** Reference capture — **not** a clone spec.  
**Intent:** Best UX for site-wide background media (body / header / footer) — similar clarity, not a copy.  
**Source:** uSkinned Design node (`Content › Design › UMBFY`), **Design** tab.  
**Assets:** [`references/uskinned-design/`](./uskinned-design/)  
**Companions:** [Layout](./uskinned-layout-reference.md) · [Colors](./uskinned-colors-reference.md) · [Fonts](./uskinned-fonts-reference.md)

---

## 1. Tab role

Despite the name **Design**, this tab is narrowly about **background images** for three chrome surfaces:

1. **Body** background image  
2. **Header** background image  
3. **Footer** background image  

Each surface repeats the same control pattern: media picker → opacity → placement (scale + anchor).

---

## 2. Shared background editor (per surface)

| Control | Detail |
| --- | --- |
| **Media** | Image picker / drop zone (“Choose”) or selected thumbnail + filename |
| **Opacity** | Discrete horizontal slider (~19 ticks) — 0% … 100% |
| **Background Placement** | Copy: *“Set how background media scales and where it is anchored.”* |
| **Scale / tile mode** | 2×3 button grid: **Cover** · **Full-width** · **Auto** · **Repeat** · **Repeat Horizontal** · **Repeat Vertical** (selected = blue border + check) |
| **Anchor** | 3×3 position pad (8 arrows + center crosshair) — CSS `background-position` |

Screenshots: `01`–`04`.

---

## 3. Surfaces observed

### Body

- Note: *“Only visible on sites with a fixed width or sites with spacing on either side.”*  
- Empty picker in capture · opacity at **100%** (handle far right) · placement modes unselected in first shot · center anchor selected later in flow.

### Header

- Image selected (`bg1.jpg` — purple geometric mesh)  
- Opacity high (~80–90%)  
- Placement: **Cover** selected · anchor e.g. **right-center** or center depending on shot

### Footer

- Image selected (dark honeycomb / pexels texture)  
- Opacity **low** (~10–30%, second tick)  
- Placement: **Cover** · anchor pad visible

---

## 4. Best features to adopt

1. **One reusable Background Placement control** (scale grid + 3×3 anchor) — same UX as Colors’ gradient direction pad.  
2. **Opacity slider with ticks** — clear continuous control.  
3. **Per-chrome media** (body / header / footer) without mixing into Colors.  
4. Honest help text (body bg only when layout shows side gutters).

**Adopt carefully:** body wallpaper is rare on full-bleed modern sites; UMBFY may prefer Header/Footer/Section backgrounds via existing Background Editor + Theme Section Styles rather than a global body image.

---

## 5. Gap map vs UMBFY (0.60)

| uSkinned Design tab | UMBFY today | Direction |
| --- | --- | --- |
| Body / Header / Footer background image | Background Editor on blocks; Header/Footer designers; Page & surfaces colours | Optional Theme “chrome media” or keep media on Header/Footer components |
| Opacity slider | Overlay strength on backgrounds (partial) | Align naming with Background Editor |
| Cover / Full-width / Auto / Repeat* | Cover / contain / position in Background PE | Reuse one Placement control in Theme + PE |
| 3×3 anchor | Position tokens | Same pad component |
| Dedicated Design tab | Split across Colors / Backgrounds / designers | Prefer enriching Background Editor + Header/Footer rather than a thin duplicate tab |

---

## 6. Capture log

| Date | Tab | Status |
| --- | --- | --- |
| 2026-10-18 | Layout | Recorded |
| 2026-10-18 | Colors | Recorded |
| 2026-10-18 | Fonts | Recorded |
| 2026-10-18 | **Design** | **Recorded** |
| 2026-10-18 | Spacing | Recorded — [uskinned-spacing-reference.md](./uskinned-spacing-reference.md) |
| 2026-10-18 | Content / JavaScript / Advanced | Recorded — [uskinned-remaining-reference.md](./uskinned-remaining-reference.md) |
