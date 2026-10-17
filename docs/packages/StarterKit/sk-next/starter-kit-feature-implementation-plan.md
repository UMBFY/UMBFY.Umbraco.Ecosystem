# Feature Implementation Plan

## Phase order (mandatory)

| Phase | ID | Goal | Depends on |
| --- | --- | --- | --- |
| **1 (current)** | SK-NEXT-01 | Backoffice Component Catalog / Playground | Audit docs |
| 2 | SK-NEXT-02 | Theme Designer 2.0 IA | Phase 1 |
| 3 | SK-NEXT-03 | Maps + trusted embeds + missing variants | Phase 1 inventory |
| 4 | SK-NEXT-04 | Install wizard + Help Center | Phase 1–2 polish |
| 5 | SK-NEXT-05 | Reusable sections / templates | Phase 1 |

Do not start phases 2–5 until Phase 1 PR is ready and documented.

## SK-NEXT-01 acceptance criteria

1. Backoffice dashboard in Content section: searchable catalog by playground group.
2. Each registered component shows: identity, category, variants, capabilities, view folder, element aliases, validation status, dependencies.
3. Utility (unregistered) forms/media/layout blocks appear with clear “utility” status.
4. Preview uses real sample markup from `IComponentLibraryDocument` (iframe/srcdoc) — not a Visual Editor.
5. Management API under `umbfy/starter-kit/components` for catalog + preview.
6. Unit tests for catalog DTO mapping and API contract / client helpers.
7. Docs updated (`COMPONENT-CATALOG.md` + sk-next deliverables).
8. PR targets `feature/starter-kit`; draft; no merge/release.

## Out of scope (Phase 1)

- Visual Editor
- Theme Designer regroup
- New Maps / embed components
- Help Center / wizard
- Section preset library
- Publishing NuGet packages

## Risks

| Risk | Mitigation |
| --- | --- |
| Preview without CleanHost theme URL | Embed compiled CSS + site CSS in library document HTML |
| Catalog vs Block Grid duplication | Playground is documentation/preview only; editors still use Block Grid |
| Taxonomy clash with registry categories | Map playground groups without changing stored `Category` |
