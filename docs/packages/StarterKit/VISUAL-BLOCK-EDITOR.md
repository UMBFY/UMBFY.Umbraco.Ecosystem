# SK-VE-01 — Visual Block Editor

Full-screen overlay for editing Starter Kit Block Grid elements beside a live website preview.

## Entry point

Supported approach: Umbraco `blockEditorCustomView` + `modal` (see Phase 0 audit).

1. Editor selects a supported block in Block Grid.
2. Custom view shows a compact card with **Visual Edit**.
3. Overlay opens (draft-only). Native Content/Settings edit remains available.

Aliases: `UMBFY.StarterKit.Modal.VisualEditor`,
`Umbfy.StarterKit.BlockEditorCustomView.VisualEdit`.

## Layout

- Desktop: ~70% preview / ~30% editor, resizable divider (ratio in `localStorage`).
- Narrow: Preview / Edit tabs.
- Header: element name, draft badge, device toggles, page selector, close.
- Footer: unsaved indicator, preview status, Refresh, Cancel, Apply Changes.

## Preview

- Loads an authorized site page from Theme Designer options (`theme-designer/options`).
- Appends `?umbfyVisualEdit=1` so the page head installs the shared preview bridge.
- Parent posts `{ type: "umbfy-visual-select", blockKey, component, label }`.
- Rendered blocks include `data-umbfy-block-key="{contentKey}"` for highlight + scroll.
- Responses are `noindex` and bypass UMBFY output cache.

**MVP:** published page HTML. Unsaved block text is applied to the Umbraco draft on **Apply**;
live draft HTML in the iframe is a follow-up (shared session with Theme Designer).

## Apply / Cancel

- **Apply** writes content/settings via `UMB_BLOCK_ENTRY_CONTEXT.setContentPropertyValue` /
  `setSettingsPropertyValue`. Does not save or publish the document.
- **Cancel** / close with dirty state confirms discard of overlay-only changes.

## Shared foundation

`Client/src/shared/preview.ts` — device widths, messaging contracts, debounce, panel ratio,
visual-edit URLs. Theme Designer reuses `PREVIEW_DEVICE_WIDTH`.

## Compatibility

Additive manifests and optional HTML attributes only. No content model or PE alias changes.
