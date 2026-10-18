# Theme Designer Phase E — Measure & harden

**Package:** 0.65.0 · **Depends on:** Phases A–D (0.61–0.64) on `feature/starter-kit`

## 1. Usability protocol (5 non-tech editors)

**Goal:** Confirm a person with no Umbraco training can brand a starter site in under 15 minutes using Essentials only.

| Step | Script | Pass criteria |
| --- | --- | --- |
| 1 | Open Themes → pick or create a design | Finds Designs gallery or Theme Designer without help |
| 2 | Stay on **Essentials** | Does not open All settings unless stuck |
| 3 | Choose a starting look | Checklist “Starting look” completes |
| 4 | Set brand colour from logo or swatch | Live preview updates; contrast summary readable |
| 5 | Pick a font pairing | Heading/body specimen matches intent |
| 6 | Check Home + one inner page in preview | Preview not blank; device chips work |
| 7 | Save & set as site theme | Front-end matches designer |

**Facilitator notes:** Do not coach unless blocked >2 minutes. Record time-to-checklist-complete, whether All settings was opened, and any verbatim confusion.

**Sessions:** Run with 5 participants; file results under `artifacts/starter-kit/usability/` (gitignored) or a shared sheet linked from the UX plan.

## 2. Telemetry (shipped in 0.65)

The Theme Designer dispatches `umbfy:theme-designer` on `window` (bubbles). No data leaves the browser unless a host listener ships it.

| `detail.action` | When | Fields |
| --- | --- | --- |
| `mode` | Essentials ↔ All settings | `mode`: `essentials` \| `all` |
| `section` | Nav section opened | `section`, `mode` |
| `checklist-dismiss` | Hide checklist | `checklistDone`, `checklistTotal`, `mode` |
| `checklist-complete` | All Essentials items done (once/session) | `checklistDone`, `checklistTotal`, `mode` |
| `preview-device` | Desktop/tablet/mobile chip | `device`, `mode` |

**Subscribe example:**

```js
window.addEventListener("umbfy:theme-designer", (e) => {
  // forward e.detail to product analytics
});
```

Product analytics (Hub / Plausible / etc.) should compare Essentials-only sessions vs All settings and funnel checklist completion.

## 3. Editor Guide screenshots (CleanHost)

After installing **0.65+** on CleanHost (U17 or U18):

```powershell
# See tests/StarterKit/CleanHost/Tests/README.md
pwsh ./scripts/Initialize-StarterKitTestDb.ps1 -RunId phase-e -Channel 18 -Scenario installed
pwsh ./scripts/Run-StarterKitCleanHost.ps1 -RunId phase-e -Channel 18 -Scenario installed -NupkgPath <path-to-0.65.nupkg>
```

Capture into `docs/packages/StarterKit/theme-engine/references/editor-guide/` (create folder when attaching):

1. Designs gallery (colour strips + Create Theme)
2. Theme Designer Essentials + checklist
3. Font pairing cards
4. Button look cards (Normal/Hover)
5. Background 3×3 focus pad
6. Developer Custom CSS / Custom JS (All settings)

Update `EDITOR-GUIDE.md` section 6 with those images when files exist. Until then, keep prose; DoD checkbox stays open for image attach.

## 4. Accessibility audit (automated)

| Check | Location |
| --- | --- |
| Every preset builds with no blocking contrast | `ThemeAccessibilityAuditTests` + `ThemeDesignerTests` |
| Body/heading AA (≥ 4.5) on all presets | `ThemeAccessibilityAuditTests` |
| Explicit unreadable text blocks publish + suggestion | `ThemeDesignerTests` |
| Custom CSS sanitised; contrast gate still applies | `ThemeAccessibilityAuditTests` |

Manual CleanHost: spot-check keyboard focus in Theme Designer chrome and preview iframe title.

## 5. Status

| Item | Status |
| --- | --- |
| Telemetry hooks | Shipped (0.65) |
| A11y automated audit | Shipped (0.65) |
| Usability protocol | Documented — sessions pending humans |
| Editor Guide screenshots | Capture checklist ready — attach after CleanHost install |
