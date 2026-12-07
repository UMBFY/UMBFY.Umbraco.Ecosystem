# SK-UX-HEADING-01 — Audit (Phase 1)

Audit of the Heading Editor on `feature/starter-kit` (post #196 / 0.46) before the compact accordion redesign.

## Existing files and architecture

| Area | Location |
| --- | --- |
| Lit PE | `Client/src/property-editors/heading-editor.element.ts` (`umbfy-sk-heading-editor`) |
| Manifest | `Client/src/property-editors/manifests.ts` — alias `Umbfy.StarterKit.PropertyEditorUi.HeadingEditor` |
| Value model | `Components/HeadingValue.cs` + TS `HeadingValue` interface |
| Data type | `UMBFY - Heading Editor` → `Umbraco.Plain.Json` |
| Hero map | `ComponentBlockMappers` → `HeroContent` / `FoundationMarkupRenderer` |
| Front CSS | `Client/public/umbfy-site.css` (`.umbfy-heading--*`) |
| Block labels | `BlockGridLayout.cs` / `FooterGridLayout.cs` — `Hero: {=heading}` etc. |
| Tests | `HeadingEditorTests.cs` |

**Contracts retained:** PE alias, data type name/key, JSON keys `text`, `element`, `eyebrow`, `eyebrowPosition`, `eyebrowAlign`, `weight`, `line`, `schemaVersion`.

## Current UX problems

1. Settings always open — no accordion; sidebar feels long.
2. Level is a native `<select>`, not an H1–H6/P chip group.
3. No eyebrow **None**; no **line width** (Short/Medium/Long); preview lines are full-width `box-shadow` insets.
4. Editable preview inputs compete with settings; no compact collapsed summary.
5. Block labels `{=heading}` stringify Plain.Json → `Edit Hero: [object Object]`.

## Fields to retain

All existing JSON fields; additively:

| Field | Change |
| --- | --- |
| `eyebrowPosition` | Add `none` (keep `top` / `bottom`) |
| `weight` | Add `d` (Display); keep `s` / `m` / `l` |
| `lineWidth` | New: `s` / `m` / `l` (40 / 80 / 120px via tokens) |
| `line` | Unchanged placements |
| `eyebrowAlign` | Still L/C/R; applied to whole heading block |

Accordion open/closed is UI-only (not stored).

## Proposed UI

1. Compact live preview (read-only).
2. One **Heading Settings** accordion with summary e.g. `H2 · Large · Below heading`.
3. Inside: text → tag chips → typography → eyebrow + position → line + width → alignment → weight retained as typography sizes.

## Compatibility risks

- Unknown `eyebrowPosition` / `weight` / `lineWidth` → defaults (`top`, `m`, `m`).
- Eyebrow line placements with `eyebrowPosition: none` → effective line `none` on render.
- Label UFM requires schema stamp bump so Block Grid config is rewritten.

## Test requirements

- Unit: normalize tag, single-select, eyebrow none, line + width, align, legacy plain text, empty/invalid.
- Block label assertion uses UFM `${heading.text || 'Untitled'}` (no `?.` / `typeof` — Heximal cannot parse them).
- Client vitest for `normalizeHeadingValue`.
- Manual backoffice + frontend when host available; capture real screenshots.
