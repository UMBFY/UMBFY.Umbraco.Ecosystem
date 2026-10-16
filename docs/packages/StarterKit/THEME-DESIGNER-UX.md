# SK-THEME-UX-01 — Premium Theme Designer

Improves the existing Theme Designer inside the Umbraco Theme content workspace.

## Layout

- **Config (~35–45%)**: category nav + one active pane (compact groups/accordions inside the pane where useful).
- **Preview (~55–65%)**: live site iframe with page selector, Desktop/Tablet/Phone, Refresh, Compare with saved, Open full preview, status line.
- Resizable divider; preferred ratio persisted in `localStorage`.

## Empty preview (root causes)

The preview panel is empty when:

1. No Starter Kit sites/pages exist yet.
2. Options loaded but no page URL was selected.
3. Mixed content / unreachable absolute URL from the backoffice host.
4. Preview API error (shown with Try again).

It is **not** caused by a missing CSS renderer — `ThemePreviewStore` + `?umbfyThemePreview=` remain the path.

## Modes

Simple and Advanced still share one `ThemeRecipe`. Switching modes never discards values.

## Dependency

Uses shared device widths and preview URL helpers from SK-VE-01 (`Client/src/shared/preview.ts`).
Stack Theme Designer PRs on or after the Visual Editor foundation when both land on `feature/starter-kit`.
