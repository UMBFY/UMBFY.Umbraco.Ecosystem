# SK-VE-01 / SK-THEME-UX-01 — Test evidence

## Automated (executed)

| Suite | Result |
| --- | --- |
| Client Vitest (`npm test` in StarterKit Client) | Pass — 99 tests |
| `VisualEditorPreviewTests` (AnnotateBlockKey, query key) | Pass |
| `BackofficeBundleAssetTests` (0.49.0 + VE manifests) | Pass |
| `tsc --noEmit` / Vite build | Pass |

## Real browser validation (CleanHost U17/U18)

| Scenario | Status |
| --- | --- |
| Visual Editor overlay open/close on Hero | **Blocked** — CleanHost backoffice session not exercised in this agent run |
| Live highlight + device toggles | **Blocked** (same) |
| Apply / Cancel / discard confirm | **Blocked** (same) |
| Theme Designer category nav + preview before/after | **Blocked** (same) |
| Colour / typography live preview | **Blocked** (same) |
| Unauthorized preview access | Covered in principle by existing Theme Designer auth + noindex/cache bypass; **not re-probed** in browser |

Store future screenshots under `artifacts/starter-kit/sk-ve-theme-ux/` when CleanHost validation runs.

## Known MVP limits

- Visual Editor iframe shows **published** page HTML; draft bridge is follow-up.
- Visual Editor Content tab: heading / description / supporting text; native editor for media/buttons.
- Theme Designer still uses published pages + preview CSS tokens (unchanged architecture).
