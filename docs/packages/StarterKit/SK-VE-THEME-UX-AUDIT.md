# SK-VE-01 / SK-THEME-UX-01 — Technical Audit (Phase 0)

Audit of `feature/starter-kit` for Visual Block Editor and Premium Theme Designer.

## Existing architecture

| Area | Finding |
| --- | --- |
| Block Grid | Native `Umbraco.BlockGrid` only. Config in `BlockGridLayout.cs`. No custom views/actions today. |
| Block open | Native modal (`umb-workspace-editor`). `editorSize` small/medium/large. |
| Property editors | Lit + UUI; Heading, Theme Designer, Component Designer, Media Source, etc. |
| Theme Designer | Split panel + accordion; Simple/Advanced; live iframe via `?umbfyThemePreview=`. |
| Theme preview empty | No sites/pages, absolute URL empty, mixed content, or frame-ancestors — not a missing renderer. |
| CSS tokens | `ThemeRecipe` → `ThemeRecipeBuilder` → `CompilePreviewCss` / published assets. |
| FE render | `UmbfyBlockRenderer` → mappers → Razor or C# markup; `data-umbfy-component` already present. |
| Tests | CleanHost U17/U18, `sk-backoffice-gallery.mjs`, ThemeDesigner unit/vitest. |

## Extension-point feasibility

| Approach | Verdict |
| --- | --- |
| `blockEditorCustomView` + full-size `modal` | **Supported** (Umb 17/18). Prefer this. |
| Document `workspaceAction` “Visual Edit” | Supported fallback / page-level entry. |
| ContentGuard `modal` / `umbOpenModal` | Proven in-repo pattern to copy. |
| Replace Block Grid PE / DOM patch | **Reject**. |

Native block Content/Settings overlay remains available as fallback.

## Reuse

- Theme Designer options (sites/pages URLs) and preview iframe stage.
- `ThemePreviewStore` / postMessage CSS path for theme overrides.
- `UMB_BLOCK_ENTRY_CONTEXT.setContentPropertyValue` / `setSettingsPropertyValue` for Apply.
- Existing Lit property editors inside the Visual Editor panel.
- Heading Editor compact accordion (SK-UX-HEADING-01).

## Must build

1. Shared preview helpers (device widths, page picker, origin-safe messaging, debounce).
2. Visual Editor modal (70/30 preview/editor, Apply/Cancel, draft-only).
3. `blockEditorCustomView` affordance with Visual Edit CTA.
4. Optional `data-umbfy-block-key` for highlight/scroll.
5. Theme Designer category nav + empty-state hardening + visual control polish.
6. Content draft preview bridge (MVP: published page + highlight; full draft session as follow-up).

## Compatibility

No PE alias / content model breaks. Additive manifests and optional data attributes only.
Schema stamp bump only when Block Grid config labels change.
