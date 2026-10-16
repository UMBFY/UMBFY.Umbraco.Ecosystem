# SK-THEME-UX-01 — Premium Theme Designer

Improves the existing Theme Designer inside the Umbraco Theme content workspace.

## Layout

- **Config (~35–45%)**: category nav + one active pane (compact groups/accordions inside the pane where useful).
- **Preview (~55–65%)**: live site iframe **or** shared Visual Draft Canvas, with page selector, Desktop/Tablet/Phone, Refresh, Compare with saved, Open full preview, status line.
- Resizable divider; preferred ratio persisted in `localStorage`.

## Live preview (unsaved)

1. Recipe edits call `theme-designer/preview` → CSS compiled into `ThemePreviewStore` (no publish).
2. **With a page**: iframe loads `?umbfyThemePreview=token`; subsequent edits use origin-scoped `postToPreview` (`umbfy-theme-preview`) — no open `*`.
3. **Without a page**: sample Hero is rendered via authenticated `draft-render/block` (same path as SK-VE-01) with unsaved `themeCss` injected into an `iframe[srcdoc]` canvas. CSS updates patch in place.

Published pages are never mutated by preview CSS.

## Empty / error states

- Preview API error → Try again.
- Mixed content / unreachable page URL → error state (page mode).
- No sites/pages → **draft canvas fallback** (not a blank panel).

## Modes

Simple and Advanced still share one `ThemeRecipe`. Switching modes never discards values.

## Dependency

Stacks on SK-VE-01 (`0.50.0`): `Client/src/shared/preview.ts`, `visual-draft.ts`, `draft-render` API.
Package **0.51.0** merges Theme UX layout with the shared draft canvas foundation.
