# Starter Kit audit tasks — 2026-10-11

Actionable backlog from the full tip audit of `feature/starter-kit` @ 0.24.0.  
Source report: [AUDIT-2026-10-11.md](./AUDIT-2026-10-11.md).

Priority: **P0** block release messaging · **P1** correctness/UX · **P2** product expansion · **P3** polish/tooling.

---

## Docs & roadmap

### TASK-SK-DOC-1 — Realign package status banners (P0)
**Files:** `src/Extensions/StarterKit/README.md`, `docs/packages/StarterKit/README.md`  
**Do:** Set status to SK-00 → SK-08.5 / package `0.24.0`; link SITE-PROVISIONING + CHANGELOG tip.  
**Done when:** Banner matches CHANGELOG; no `0.13.0` claim on tip docs.

### TASK-SK-DOC-2 — Split roadmap IDs from shipped SK-08.x / SK-09 (P0)
**Files:** `docs/packages/StarterKit/README.md` roadmap table  
**Do:**  
- Mark SK-08.1–08.5 and marketing (changelog SK-09) as **Implemented**.  
- Rename remaining “Corporate package” row to **SK-08-CORP** (or SK-16) so it no longer collides with SK-08.x.  
- Rename “Theme preview & variants” Planned row — preview/variants already ship; keep only true gaps.  
- Clarify SK-10 vs work already in 0.23 production validation.  
**Done when:** A new contributor can see what is shipped vs next without reading the full CHANGELOG.

### TASK-SK-DOC-3 — Refresh CLEAN-VALIDATION Corporate notes (P1)
**Files:** `docs/packages/StarterKit/CLEAN-VALIDATION.md`  
**Do:** Remove/replace “Pending until Corporate (SK-08)” where site builder/kits already cover the claim.  
**Done when:** Validation doc matches 0.24 capabilities.

---

## Multi-site & Starter Sites

### TASK-SK-SITE-1 — Document / harden unknown-host behavior (P1)
**Context:** Bare `localhost` and unbound hosts fall through to a published root (Agency in the audit).  
**Do:** Document Culture & Hostnames expectations in STARTER-SITES / SITE-PROVISIONING; optionally add demo note in Starter Sites success copy.  
**Done when:** Multi-site demo docs explain fallback; no surprise “wrong kit” reports.

### TASK-SK-SITE-2 — SaaS home Pricing Table completeness (P2)
**Context:** Home has pricing teaser copy without plans; `/pricing/` has the table.  
**Do:** Either add a compact Pricing Table (or cards) on the SaaS home blueprint, or change teaser CTA to “See plans” linking `/pricing/` only (copy clarity).  
**Done when:** Home does not look like a missing block.

### TASK-SK-SITE-3 — Kit footer logo treatment (P2)
**Context:** Footer forces `brightness(0) invert(1)` on logos; multi-color marks lose brand color.  
**Do:** Per-theme footer logo variant or kit-level opt-out where wordmark should keep color.  
**Done when:** Blank/Agency/SaaS footers keep legible on-brand marks.

---

## Design / components

### TASK-SK-UI-1 — Launch theme FeatureGrid icon contrast (P1)
**Context:** SaaS home sixth feature (“Works everywhere”) appears washed out vs siblings.  
**Do:** Audit FeatureGrid icon tokens under `umbfy.theme.launch`; fix contrast.  
**Done when:** All six features equally legible in desktop screenshot.

### TASK-SK-UI-2 — Dedicated kit a11y pass (P1)
**Do:** Keyboard + axe (or equivalent) on each kit home and contact form; verify mobile nav `hidden` / focus trap; skip-link.  
**Done when:** Findings filed; critical/serious fixed or explicitly deferred.

### TASK-SK-UI-3 — Mega-menu variant (P2)
**Do:** Complete Navigation “mega” variant called out as future-ready in foundation components.  
**Done when:** Variant selectable in Menu/Header designer and used by at least one kit optional blueprint.

---

## Backoffice & testing

### TASK-SK-TEST-1 — Expand property-editor harness (P1)
**Route:** `/__umbfy/validation/property-editors/harness`  
**Do:** Render sample controls for all SK-03 + site-builder designers (Theme/Header/Menu/Footer/Component Designer, Icon/Variant pickers).  
**Done when:** Harness screenshot shows each editor family.

### TASK-SK-TEST-2 — Block Grid / designer browser automation (P1)
**Do:** Playwright (or documented manual checklist with screenshots) opening Block Grid entries, Theme Designer, Header/Menu/Footer designers on an imported kit.  
**Done when:** `TESTING.md` checklist items checked with artifact paths.

### TASK-SK-TEST-3 — Headless audit script Host + auth (P3)
**Files:** `scripts/sk-audit-screenshots.mjs`  
**Do:** Use `/etc/hosts` or Chromium host-resolver-rules (not `Host` header); drive Starter Sites via Lit/`umbfy-starter-sites-dashboard` when Bearer redaction blocks API.  
**Done when:** Script imports all five kits and captures distinct FE homes unattended in Cloud Agent.

---

## Product packages & release

### TASK-SK-08-CORP — Scaffold Corporate package (P2)
**Files:** `StarterKits/CorporateStarterKitContract.cs`  
**Do:** Scaffold `UMBFY.Umbraco.StarterKit.Corporate` NuGet per contract; wire pack/test gates.  
**Done when:** Package builds, CleanHost optional reference, docs row Implemented.

### TASK-SK-11 — Pro package boundaries (P2)
**Do:** Define what moves to `.Pro` vs stays in core StarterKit; stub project + docs.  

### TASK-SK-12 — Enterprise package boundaries (P2)
**Do:** Same for `.Enterprise` (SSO-oriented / multi-brand extras as designed).  

### TASK-SK-10 — Install/upgrade hardening close-out (P2)
**Do:** Inventory 0.23 gate vs remaining SK-10 checklist; close or split remaining items.  

### TASK-SK-13 — Marketplace / NuGet.org readiness (P2)
**Do:** Package readme, icon, marketplace JSON, publish checklist; do not claim published until live.  

### TASK-SK-UX-STUDIO — Design Studio dashboard (P3 / deferred)
**Do:** Custom Component Explorer deferred in COMPONENT-CATALOG — schedule or cut from near-term roadmap.  

### TASK-SK-UX-ANALYTICS — Analytics dispatch runtime (P3)
**Do:** Beyond tracking metadata — optional runtime dispatch with consent gate (ties to marketing).  

---

## Suggested delivery order

1. TASK-SK-DOC-1, TASK-SK-DOC-2 (unblocks all planning)  
2. TASK-SK-UI-1, TASK-SK-SITE-2 (visible kit polish)  
3. TASK-SK-TEST-1, TASK-SK-TEST-2 (backoffice confidence)  
4. TASK-SK-SITE-1, TASK-SK-DOC-3, TASK-SK-UI-2  
5. TASK-SK-08-CORP → SK-11/12 → SK-13 (package split / release)

---

## Status after 0.26.0 (audit close-out)

| Task | Status |
| --- | --- |
| TASK-SK-DOC-1, DOC-2 | **Done**: banners at 0.26.0; roadmap split into Shipped (by version) and Next |
| TASK-SK-DOC-3 | **Done**: CLEAN-VALIDATION "pending" list replaced by where each item lives now |
| TASK-SK-SITE-1 | **Done**: WEBSITE-SETTINGS § "Hostnames that no website claims", STARTER-SITES note, dashboard hint |
| TASK-SK-SITE-2 | **Done**: the home has a 3-plan Pricing Table. The audit saw an empty section because its entrance animation never ran in a full-page capture; automated browsers now see every section |
| TASK-SK-UI-1 | **Done**: icon colours were identical (same animation cause); icons now also centre with centred text |
| TASK-SK-UI-2 | **Done**: axe 0 violations on 16 sites (home + contact, 1440/390); 2 contrast issues fixed |
| TASK-SK-TEST-1 | **Done**: the harness can only prove the bundle loads (editors need backoffice contexts), so the gallery runs in the backoffice: `scripts/sk-backoffice-gallery.mjs` |
| TASK-SK-TEST-2 | **Done**: same script; TESTING.md documents it |
| TASK-SK-SITE-3 | **Done (0.27.0)**: Company › Logo for Dark Backgrounds, and Footer Design › Logo on dark backgrounds (automatic / its own colours / white). Every kit ships a light logo, so dark and brand footers keep the brand mark's colour |
| TASK-SK-UI-3 | **Done (0.27.0)**: the mega menu shipped in 0.14/0.20 (menu item › Show as Mega Menu, Menu Designer; the SaaS kit uses it). The catalogue entry still called it "future" and pointed at a type that doesn't exist; it now points at the Menu type and describes the shipped menu |
| TASK-SK-TEST-3 | **Done (0.27.0)**: `scripts/sk-audit-screenshots.mjs` maps hostnames with `--host-resolver-rules` and imports through the dashboard's own controls. One unattended run imported all five kits, and every page answered 200 with five distinct homes |
| TASK-SK-08-CORP, SK-11, SK-12, SK-13, UX-* | Open: next phases |
