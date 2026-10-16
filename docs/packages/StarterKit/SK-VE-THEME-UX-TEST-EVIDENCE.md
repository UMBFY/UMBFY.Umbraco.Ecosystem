# SK-VE-01 / SK-THEME-UX-01 — Test evidence

Updated for **0.50.0** (Visual Draft Canvas) and **0.51.0** (Theme Designer on shared canvas).

## Automated (executed)

| Suite | Result |
| --- | --- |
| Client Vitest (`npm test` in StarterKit Client) | See latest run on this branch |
| `DraftBlockRenderTests` | Pass (Hero wrap, payload guard, alias allow-list) |
| `VisualEditorPreviewTests` (AnnotateBlockKey, query key) | Pass |
| `BackofficeBundleAssetTests` (version + VE manifests) | Pass |
| `tsc --noEmit` / Vite build | See latest run |

## Functional coverage (unit / service)

| Scenario | Status |
| --- | --- |
| VisualDraftStore dirty / rollback / revision | **PASS** (Vitest) |
| Rich text `{ markup }` preserve | **PASS** (Vitest) |
| Hero variant normalize + visual choices | **PASS** (Vitest) |
| `postToPreview` origin-scoped (no open `*`) | **PASS** (Vitest) |
| Sample Hero draft for Theme canvas fallback | **PASS** (Vitest) |
| Draft render document wrapper + theme CSS / patch script | **PASS** (.NET) |
| Draft render rejects unknown aliases / oversized payload | **PASS** (.NET) |

## Real browser validation (CleanHost U17/U18)

| Scenario | Status |
| --- | --- |
| Hero open → type heading → canvas updates before Apply | **NOT RUN** — CleanHost backoffice session not exercised in this agent run |
| Eyebrow / variant / media / background before Apply | **NOT RUN** |
| Cancel / Close / Escape discard confirm + rollback | **NOT RUN** (handlers implemented; browser confirm pending) |
| Apply → Umbraco draft only (no publish) | **NOT RUN** |
| Theme colour / typography before Save | **NOT RUN** |
| Draft canvas fallback when no site pages | **NOT RUN** |
| Desktop / tablet / mobile | **NOT RUN** |
| Unauthorized draft-render / preview | Controllers require Content + CanRead; **not re-probed** in browser |

Do **not** treat mockups as evidence. Store future screenshots under `artifacts/starter-kit/sk-ve-theme-ux/` when CleanHost validation runs.

## Known remaining limits

- Draft render fully wires Foundation Hero; other marketing aliases return a placeholder section until their mappers are hooked the same way.
- Visual Editor Content tab still hosts heading / description / supporting / variants; native PEs for media/buttons/backgrounds remain the settings path for full fidelity (canvas re-renders when settings change via Apply from parent).
- Full-page chrome (site header/nav/footer) in the draft canvas is not yet composed around the ephemeral block — canvas is component + theme CSS; live page iframe remains available in Theme Designer when pages exist.
- Umbraco 17/18 CleanHost browser matrix: **BLOCKED** pending host session.
