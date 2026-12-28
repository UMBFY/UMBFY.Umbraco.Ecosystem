# Starter Kit QA — 0.99.0 end-to-end full validation

**Branch tip:** `feature/starter-kit` @ `e53425b` (+ this PR)  
**Package:** `UMBFY.Umbraco.StarterKit` **0.99.0**  
**Validated:** 2026-10-24 (Asia/Calcutta)  
**CleanHost run:** `e2e-20261024-121134` · U18 · `http://127.0.0.1:5080`  
**Ecosystem:** API `:5088` · Customer Portal `:5175` · Admin `:5195` (local Development demo seed)

## 1. What was validated

| Gate | Result |
| --- | --- |
| Pack Shared 1.1.0 + Hub 1.0.0 + StarterKit 0.99.0 | **OK** |
| StarterKit unit tests (pack) | **1422** passed |
| Sk099 licensing suite | **45** passed |
| Ecosystem Portal tests | **11** passed |
| CleanHost U18 installed | Runtime **Run** |
| Component library HTML | **200** · ~402 KB |
| Library JSON index | **30** components · **164** variants |
| Per-component pages | **30 / 30** (`/__umbfy/validation/component-library/{id}`) |
| Variant screenshots | **164 / 164** |
| Customer portal login + sections | **OK** (demo@umbfy.local) |
| Admin portal login + Licence keys | **OK** (ops@umbfy.local SuperAdmin) |
| Package licence modes (unit) | Development / Free / Licensed / Grace / locked hosts |

## 2. Component pages (all variations)

CleanHost now exposes:

| Route | Purpose |
| --- | --- |
| `GET /__umbfy/validation/component-library` | Full matrix (every component × every variant) |
| `GET /__umbfy/validation/component-library/index` | JSON index with `pageUrl` per component |
| `GET /__umbfy/validation/component-library/{componentId}` | **One page per component with all of its variants** |

Implementation: `IComponentLibraryDocument.RenderComponentPageHtmlAsync` + lean 0.99 CleanHost program (removed deleted Theme/PageBuilder APIs).

### Matrix (30 / 164)

Index artifact: `/opt/cursor/artifacts/screenshots/sk-e2e-full-validation/component-library-index.json`

Includes Hero (9), Text Section (6), Feature Grid (5), Card Grid (6), Content + Media (9), CTA (5), FAQ (6), Testimonials (8), Statistics (6), Logo Cloud, Pricing, Gallery, Icon List, Related Content, Video, Tabs, Team, Process, Countdown, Schedule, Case Study, Header, Footer, Navigation, Section, Columns, Button Group, Social Links, Breadcrumbs, Branding.

## 3. Portal validation (admin + customer)

Production hosts `portal.umbfy.com` / `admin.umbfy.com` do **not** resolve from this environment. Validation used the local Ecosystem stack with Development demo seed:

| Surface | Creds | Evidence |
| --- | --- | --- |
| Customer Portal | `demo@umbfy.local` / `DemoPassword12!` | Login → Dashboard (Demo Organization · Healthy) · Licenses · Packages · Support · Register |
| Admin | `ops@umbfy.local` / `OpsPassword12!` | Login → Dashboard (1 org, 7 published pkgs) · **Licence keys** · Products · Plans · Subscriptions · Finance · Support · Audit |

Admin **Licence keys** correctly reports signing **Not configured** locally (Key Vault `Ecosystem:LicenceSigning` not set in Dev). Issue path is documented in `docs/packages/StarterKit/LICENSING.md`.

## 4. Package licensing

| Layer | Result |
| --- | --- |
| `Sk099LicensingTests` | **45** passed — host classification, signed `UMBFY1.` keys, grace, plan feature gates, Basics-only lock on uncovered hosts |
| Local development hosts | Every feature without a key (`localhost`, `*.local`, `*.test`) |
| Admin key issuance UI | Reachable; signing blocked until Key Vault configured (expected for local) |
| Evidence JSON | `artifacts/sk-e2e-full-validation/licensing-evidence.json` |

## 5. Screenshot index

Directory: `/opt/cursor/artifacts/screenshots/sk-e2e-full-validation/`

| Area | Files |
| --- | --- |
| FE library | `fe-component-library-top.png`, `fe-component-library-full.png`, `fe-component-library-mobile.png` |
| Per-component pages | `components/fe-comp-*` (**30**) |
| Per-variant crops | `variants/fe-var-*` (**164**) |
| Customer portal | `portal/portal-*.png` |
| Admin portal | `admin/admin-*.png` |
| Backoffice | `backoffice/bo-00-login.png` |
| Capture report | `capture-report.json` (**220** shots, **0** errors) |

## 6. Findings

| Finding | Severity | Notes |
| --- | --- | --- |
| CleanHost `Program.Installed` referenced removed 0.68 types (`PageBuilder`, `IThemeAssetPublisher`, …) | Fixed | Rewrote lean 0.99 validation surface |
| Production portal DNS not reachable here | Info | Local Ecosystem Portal/Admin used instead |
| Admin licence signing Key Vault | Info | UI healthy; issuance needs vault config in shared environments |

## 7. How to re-run

```bash
pwsh scripts/Pack-Extension.ps1 -Name StarterKit
pwsh scripts/Initialize-StarterKitTestDb.ps1 -Channel 18 -Scenario installed -RunId e2e-local
pwsh scripts/Run-StarterKitCleanHost.ps1 -Channel 18 -Scenario installed -RunId e2e-local -Urls http://127.0.0.1:5080
# wait for /__umbfy/validation/runtime isRun=true
node tools/starterkit-qa/e2e-capture.mjs
```
