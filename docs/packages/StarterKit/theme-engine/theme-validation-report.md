# Theme Validation Report

**Status:** Checklist for Umbraco 17 / 18 (THEME-R09)  
**Rule:** Items marked **Pass** only with execution evidence. Others are **Unit-tested**, **Partial**, or **Needs CleanHost**.

Date of this doc: 2026-10-17. Branch: `cursor/theme-engine-r03-r09-styles-1edb` (programme docs + registered code).

## Evidence categories

| Tag | Meaning |
| --- | --- |
| **Unit-tested** | Asserted in `UMBFY.Umbraco.StarterKit.Tests` and/or Client Vitest |
| **Needs CleanHost** | Requires a running Umbraco 17/18 site (CleanHost / Docker) with backoffice + front-end |
| **Not verified** | No automated or CleanHost evidence yet |

## Checklist

### Recipe & registries (R03 / R04 / R07)

| # | Check | Status | Evidence |
| --- | --- | --- | --- |
| 1 | `ThemeRecipe.CurrentSchemaVersion == 3` | **Unit-tested** | `StyleRegistryTests.ThemeRecipe_Parse_BumpsSchemaAndAlwaysHasRegistries` |
| 2 | Default Content / Button / Section injected when missing | **Unit-tested** | `StyleRegistryTests` — `*_Normalize_InjectsDefault_*`, `ThemeRecipe_EmptyNormalize_InjectsAllThreeDefaults`; client `ensureDefault*` in designer |
| 3 | Sequential id allocation never reuses deleted numbers | **Unit-tested** | `StyleRegistryTests.Allocate_*` (+ client Vitest add-button → `umbfy-btn-\d+` / `nextId`) |
| 4 | Soft max 48 truncates on normalize | **Unit-tested** | `*_Normalize_SoftMaxKeepsDefault` for text / buttons / sections |
| 5 | Legacy slug customs retained | **Unit-tested** | `*_Normalize_InjectsDefault_PreservesLegacy_*`; also `DesignEditorTests` ExtraCss for slug `cta` |
| 6 | Content / Button / Section catalog CSS selectors | **Unit-tested** | `TextStyleCatalog_Css_*`, `ButtonStyleCatalog_Css_*`, `SectionStyleCatalog_Css_*` |

### Header / Footer palettes (R06)

| # | Check | Status | Evidence |
| --- | --- | --- | --- |
| 7 | Recipe header/footer CSS vars | **Unit-tested** | `StyleRegistryTests.ChromeAppearanceCss_EmitsHeaderAndFooterVars` |
| 8 | Theme Designer Header/Footer sections editable | **Needs CleanHost** | UI wired in `theme-designer.element.ts`; no Vitest covering headerChrome/footerChrome panels |
| 9 | Front-end header/footer pick up `--umbfy-header-*` / `--umbfy-footer-*` | **Needs CleanHost** | Site CSS reads related vars; end-to-end palette override not recorded |

### Property editors (R05)

| # | Check | Status | Evidence |
| --- | --- | --- | --- |
| 10 | Button Style Picker inherit / preset / reset | **Partial** | Implementation + shared PE tests exist historically; re-verify on CleanHost with schema-3 registry ids |
| 11 | Button Style Picker lists sequential customs | **Needs CleanHost** | Palette API must expose recipe customs |
| 12 | Content Style Picker alias registered | **Not verified** | **Planned only** — `Umbfy.StarterKit.PropertyEditorUi.ContentStylePicker` not in `PropertyEditorCatalog` |
| 13 | Section Style Picker alias registered | **Not verified** | **Planned only** — `Umbfy.StarterKit.PropertyEditorUi.SectionStylePicker` not in catalog |
| 14 | Typography / Heading still resolve `text-style.{id}` | **Needs CleanHost** | Role prefix implemented in `TextStyleCatalog` |

### CSS pipeline (R08)

| # | Check | Status | Evidence |
| --- | --- | --- | --- |
| 15 | `umbfy-site.css` remains token-driven layout chrome | **Unit-tested** | `DesignTokenFoundationTests` / `CoreCloseoutTests` / `ThemeDesigner2Tests` read site CSS |
| 16 | Theme CSS path `themes/{hash}` + `/assets/umbfy/` | **Unit-tested** | `AssetPipelineTests` publish/preview paths |
| 17 | `AssetPathValidation` rejects `..` / bad extensions | **Unit-tested** | Asset pipeline tests |
| 18 | Site Builder concatenates ExtraCss into hashed theme file | **Partial** | `UmbfyThemeAssets.Compile` documented; ExtraCss pieces covered in designer/build tests |
| 19 | Publisher path vs Site Builder ExtraCss parity | **Needs CleanHost** | Known dual path — confirm production sites use Site Builder compilation for recipes |

### Umbraco host matrix (R09)

| # | Check | Status | Evidence |
| --- | --- | --- | --- |
| 20 | Umbraco 17 CleanHost: Theme Designer sections 04–08 | **Needs CleanHost** | — |
| 21 | Umbraco 18 CleanHost: same | **Needs CleanHost** | — |
| 22 | Publish theme → front-end CSS updates (hash URL) | **Needs CleanHost** | — |
| 23 | Multi-site / activate pointer | **Needs CleanHost** | Pipeline unit-tested; host smoke pending |
| 24 | Screenshots / video of designer + pickers | **Needs CleanHost** | Attach artifacts when run |

## Summary

| Category | Unit-tested / Partial | Needs CleanHost / Not verified |
| --- | --- | --- |
| Registries & catalog CSS | **Unit-tested** (`StyleRegistryTests`) | — |
| Theme Designer UI | Button add Vitest | Header/Footer/Section panels on host |
| Property editors | Button PE exists (+ validate registry ids) | Content/Section pickers planned; host smoke |
| CSS assets | Strong pipeline + site CSS tests | End-to-end recipe ExtraCss on both compile paths |
| U17/U18 | — | Full CleanHost matrix |

**Do not mark programme R09 “passed” until CleanHost rows 20–24 have logged evidence (screenshots, URLs, or CI host jobs).**
