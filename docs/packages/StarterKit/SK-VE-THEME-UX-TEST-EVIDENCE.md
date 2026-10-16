# SK-VE-01 — Test evidence (0.50.0 Visual Draft Canvas)

## Automated (executed)

| Suite | Result |
| --- | --- |
| Client Vitest | **PASS** (includes VisualDraftStore, RTE shape, variants, origin-scoped `postToPreview`) |
| `DraftBlockRenderTests` | **PASS** |
| `VisualEditorPreviewTests` | **PASS** |
| `BackofficeBundleAssetTests` | **PASS** (0.50.0 + VE manifests) |
| `tsc --noEmit` / Vite build | **PASS** |

## VE-FIX checklist

| ID | Fix | Status |
| --- | --- | --- |
| VE-FIX-01 | Cancel / Close / Escape share discard confirm | **Implemented** (browser confirm **NOT RUN**) |
| VE-FIX-02 | Rich text `{ markup }` preserved | **PASS** (unit) |
| VE-FIX-03 | Immediate canvas update (patch + draft-render) | **Implemented** (browser **NOT RUN**) |
| VE-FIX-04 | Visual Hero variant tiles (no free-text id) | **PASS** (unit + UI) |
| VE-FIX-05 | Origin-scoped `postToPreview` | **PASS** (unit) |

## Real browser (CleanHost U17/U18)

| Scenario | Status |
| --- | --- |
| Hero live edit before Apply | **NOT RUN** |
| Cancel / Apply lifecycle | **NOT RUN** |
| U17 / U18 matrix | **BLOCKED** — CleanHost session not exercised in this agent run |

Screenshots belong under `artifacts/starter-kit/sk-ve-theme-ux/` when available. Mockups are not evidence.

## Remaining limits

- Full site chrome (header/nav/footer) not yet composed around ephemeral draft blocks.
- Non-Hero marketing aliases return a placeholder draft section until Foundation mappers are wired the same way.
- CleanHost browser evidence still required for merge **PASS**.
