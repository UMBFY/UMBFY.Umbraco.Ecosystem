# ADR-0021: Starter Kit visual property editors: one primitive, stable ids, server-side truth

- **Status:** Proposed
- **Date:** 2026-12-13
- **Scope:** Starter Kit

## Context

The Starter Kit ships 29 backoffice property editor UIs (12 JSON-schema editors, 17 Site Builder editors) and
39 Lit elements. The shared primitives they need already exist and are **under-used**:

- `UmbfyVisualChoiceBase` (`property-editors/visual-choice.element.ts`) renders a tile grid with an
  inherit/default choice and keyboard behaviour. Only `columns-picker` extends it.
- `shared/visual-controls.ts` exposes `optionGrid`, `swatchPicker`, `specimenPicker`, `stopSlider`, `segmented`,
  `onRadioKeys` and `controlStyles`.
- `shared/visual-choices.ts` holds the `VisualChoiceSet` catalogue — the drawings, labels and default/inherit
  entries editors offer.
- `shared/contracts.ts` declares the stored value shapes under `SCHEMA_VERSION`
  (`umbfy.starterkit.property-editor-value/1`), with `StyleValueMode = "inherit" | "preset" | "custom"`.

Seven editors (`layout-picker`, `variant-picker`, `button-style-picker`, `spacing-picker`, `page-layout-picker`,
`breadcrumb-style-picker`, `breadcrumb-placement-picker`, 2,588 lines together) extend `UmbLitElement` directly
and re-implement selection chrome, keyboard handling and inherit semantics. Each re-implementation is a place
where the inherit/reset rule, the focus ring or the stored value shape can drift, and #433 and #436 are about to
add section styles, button styles, effects and component defaults on top of that surface.

Three further forces:

1. **#433 needs a selector contract before it starts.** Section styles and button styles are chosen by id. Which
   ids, who validates them, and what happens when one is missing must be settled before either side is built.
2. **ADR-0020 made the theme's values native.** Theme choices an editor offers now come from the Theme node's
   native properties, so editors must read them through a scoped, authorised API rather than hold their own copy.
3. **Labels and indices are not identity.** A value stored as a label breaks on rename; a value stored as an
   index breaks on reorder. #433 requires ids that survive rename, reorder, duplicate and reset.

## Decision

### 1. One primitive, three composition points

Every Starter Kit visual choice is rendered by `UmbfyVisualChoiceBase` or, where the shape is not a tile grid, by
a function from `shared/visual-controls.ts`. A new editor adds a `VisualChoiceSet` to `shared/visual-choices.ts`
and a thin element that maps the stored value; it does not add selection chrome, keyboard handling, focus styling
or inherit rendering of its own. Native Umbraco editors (toggle, media, link, RTE, numeric, text) stay in use for
simple settings; the Starter Kit adds an editor only where a visual choice earns it.

The seven editors above are refactored onto the primitive **without changing a stored value**. Their existing
value readers stay, so content saved by the current editors keeps loading.

### 2. Values are stable ids under a versioned shape

- A stored choice is an **id**, never a label and never an index. Section style and button style ids come from
  `StyleRegistry`: sequential, immutable, monotonic, and unchanged by rename, reorder or duplicate.
- Value shapes live in `shared/contracts.ts` under `SCHEMA_VERSION`. A shape is extended additively; a field is
  never repurposed, and an unknown field is carried forward untouched on save.
- **Inherit, explicit none and a value are three distinct states**, as `StyleValueMode` already encodes.
  An empty value means inherit; an explicit `none`/`0`/`off` is a value. A reset writes inherit, never a
  hard-coded default.
- A **missing or unknown id falls back safely** and is reported: the editor shows the id with a warning and
  offers the inherited value, and the renderer uses the inherited value. It never silently drops the stored id,
  so a style restored later resumes working, and never throws on the render path.

### 3. The server decides what is valid

Choices an editor offers are read from a **scoped, authorised** Starter Kit API, so the backoffice never
reimplements the catalogue and never reaches data the user may not see. Every value is validated server-side on
save, by the same normalisation the renderer uses: an id that does not resolve, or a value outside its supported
range, is clamped or dropped server-side exactly as ADR-0020's theme projection does. A client that sends an
unsupported value cannot produce CSS or markup the package would not otherwise produce.

### 4. Accessibility and workspace are part of the contract

Keyboard navigation (arrow keys within a group, `onRadioKeys`), a visible focus ring, an accessible name per
option, a disabled/missing state, label and help text, and usability at narrow workspace widths are properties of
the primitive, not of each editor. Conditional display hides a control that does not apply but **retains its
stored value**, so turning an option back on restores what was there.

### 5. Out of scope for V1

No advanced animation preview, no custom workspace view, no editor-side CSS compilation, no second value
contract. Heading tag selection is a compact native field (#435), not a preview.

## Consequences

- #433 can be specified against ids and the three-state inherit model without waiting for the editor refactor.
- The seven refactors are mechanical and individually testable, so they can land as small PRs.
- A bug class disappears: an editor that stores a label or an index, or that treats empty as `none`.
- Cost: the primitive becomes a shared surface, so a change to it must keep every editor's stored values working.
  That is exactly what the tests below hold.

## Enforced by

- Client unit tests: each refactored editor loads a value saved by its previous shape and emits the same value.
- `shared/contracts.ts` schema-version test: a shape change is additive and the version is explicit.
- Server-side tests: an unresolvable id and an out-of-range value normalise to the inherited value rather than
  reaching the renderer.
- Accessibility tests on the primitive: keyboard traversal, accessible names, focus visibility, disabled state.

Extends ADR-0013 (theme engine) and ADR-0020 (native theme persistence). ADR-0011 (additive schema) applies
unchanged: no property, data type or stored value is deleted by this work.
