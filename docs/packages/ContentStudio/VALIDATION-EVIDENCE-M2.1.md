# ContentStudio M2.1 validation evidence

> Captured on **2026-12-02** against package **0.3.0** on task branch `task/content-studio-m3-readiness`
> (integration tip `feature/ai-content-automation` @ `42732479`, merge of #386). **ADR-0018 remains Proposed.**
> Scoring policy `content-health-v1-provisional` is **not** owner-approved.

Statuses used below: **PASS**, **FAIL**, **BLOCKED**, **NOT RUN**.

## Environment

| Item | Value |
| --- | --- |
| Host | Local validation host `UMBFY.Umbraco.Web` (Umbraco **18**), `https://localhost:44382` |
| Host process | `UMBFY.Umbraco.Web` PID 45140 (existing session; not stopped for this run) |
| Content fixture | Starter Kit site **My Website** (en-US): home, About, Contact, Privacy, Terms, Site map, Page not found, Block Grid/List content, media |
| Package | `UMBFY.Umbraco.ContentStudio` 0.3.0 (project reference into the host) |
| Operator | Administrator with Content section access |

Screenshots (committed): [`evidence/m2.1/`](evidence/m2.1/)  
Local operator copies also under gitignored `artifacts/cs-m21-screenshots/` and `artifacts/cs003-ui-screenshots/`.

---

## A. Automated package verification

| Check | Result | Evidence |
| --- | --- | --- |
| Unit tests Umbraco 18 | **PASS** | `dotnet test …ContentStudio.Tests` → **146 passed** (0 failed); see `artifacts/cs-m21-verify.log` |
| Unit tests Umbraco 17 | **PASS** | `-p:UmbracoChannel=17` → **146 passed** (0 failed) |
| Client (Vitest) | **PASS** | **30 passed** (5 files) |
| `dotnet pack` Release | **PASS** | `artifacts/cs-m21-nupkg/UMBFY.Umbraco.ContentStudio.0.3.0.nupkg` (119496 bytes) + `.snupkg` |
| Architecture tests | **PASS** | **64 passed** with `-p:BuildProjectReferences=false` (host held Web DLL lock) |
| Full `scripts/verify.sh` / `verify.ps1` | **NOT RUN** | ContentStudio-scoped dual-channel tests + architecture used instead. Compare any future full-verify failures to a clean integration-branch baseline before attributing to this PR. |

### Package metadata spot-check (from packed package / csproj)

| Item | Observation |
| --- | --- |
| Package id / version | `UMBFY.Umbraco.ContentStudio` `0.3.0` |
| Umbraco range | `[17.0.0,19.0.0)` via dual-channel props |
| Hub / Shared | Hub NuGet dependency; Shared contracts only |
| Sibling packages | None referenced (architecture boundary) |
| Static assets | RCL + Vite client; no source maps in pack (package convention) |
| README / CHANGELOG | Present under `src/Extensions/ContentStudio/` |

---

## B. Runtime — Umbraco 18 (Starter Kit host)

| Scenario | Result | Notes |
| --- | --- | --- |
| Content Studio dashboard registration | **PASS** | Content section tab; Overview / All content / Health & SEO / Schema |
| Hub registration | **PASS** | Version `0.3.0` shown on Overview; Hub dashboard still loads (prior M1 screenshot) |
| Overview site intelligence | **PASS** | 15 document types, 118 element types, 23 block editors, 17 visible content, 622 supported / 354 unsupported properties; fingerprint `6269f6cffee7…`; culture `en-US` |
| Overview health summary | **PASS** | Website **86/100**, coverage **57%**, 17 pages assessed, 8 needing improvement, 0 high-priority; category averages Content 100 / SEO **33** / A11y 100 / Structure 100 |
| Health & SEO list + filters | **PASS** | Draft/Published scope, category, severity, search; pager; rows for home + pages with scores/findings/priority |
| Assessment findings (remediation copy) | **PASS** | Top actions: meta description, SEO title, length advisory |
| Document workspace Health & SEO | **PASS** | Live assessment on **My Website** (~80 overall, SEO findings on suggested `metaTitle` / description) — prior session screenshot; host still serving 0.3.0 |
| Schema discovery UI | **PASS** | Prior M1 screenshot + Overview fingerprint |
| All content inventory | **PASS** | Prior M1 screenshot; filters/pagination present |
| Draft vs published scope control | **PASS** | UI select wired; default Draft (saved edits) |
| Unsupported / unknown properties | **PASS** | Overview reports 354 unsupported/unknown; rules treat unmapped as `unknown` (coverage only) |
| Truncated assessment | **NOT RUN** | Site has 17 pages ≪ 500 scan cap; truncation path covered by unit tests + UI warn strings |
| Read-only (no content/media mutation) | **PASS** | All Management APIs remain `GET`; security tests assert no anonymous + policy on controllers; no write endpoints in package |
| Anonymous Management API | **PASS** | All probed endpoints return **401** `missing_token` (status, health summary, health list, inventory, schema) |
| Restricted editor (start-node) | **BLOCKED** | No disposable restricted user provisioned in this session. Unit coverage: `ContentAccessScopeTests`, permissionRestricted rule statuses, inventory/auth tests |
| User without Content section | **BLOCKED** | Same; endpoint policy `ContentStudioAuthorizationPolicies.Read` covered by `ContentStudioEndpointAuthorizationTests` / security tests |
| Culture permissions / multilingual | **BLOCKED** | Host fixture is single culture `en-US`; multi-culture path not exercised live |
| Cross-site isolation | **BLOCKED** | Single-site host; access-scope unit tests cover start-node path isolation |
| Umbraco **17** disposable host UI | **NOT RUN** | Dual-channel **unit** tests PASS; separate 17 host + screenshots not spun for this PR (document as remaining gap) |
| Custom non–Starter Kit site | **NOT RUN** | Starter Kit fixture used; generic engine has no Starter Kit alias hardcoding in health rules (semantic suggestions only) |

### Screenshot index

| File | What |
| --- | --- |
| [evidence/m2.1/cs-m21-overview-health.png](evidence/m2.1/cs-m21-overview-health.png) | Overview: site intelligence + provisional health summary (86/100, SEO 33) |
| [evidence/m2.1/cs-m21-health-seo-dashboard.png](evidence/m2.1/cs-m21-health-seo-dashboard.png) | Health & SEO tab summary |
| [evidence/m2.1/cs-m21-health-list.png](evidence/m2.1/cs-m21-health-list.png) | Per-page scores (e.g. Page not found 70/SEO 0; About/Contact/Home 80/SEO 33) |
| [evidence/m2.1/m1-overview.png](evidence/m2.1/m1-overview.png) | M1 Overview (registration context) |
| [evidence/m2.1/m1-all-content.png](evidence/m2.1/m1-all-content.png) | M1 All content inventory |
| [evidence/m2.1/m1-schema.png](evidence/m2.1/m1-schema.png) | M1 Schema discovery |

---

## C. Scoring policy observation (provisional — **not approved**)

Weights in force: Content 30% / SEO 30% / A11y 20% / Structure 20%. Minimum coverage **35%**. Improvement threshold **80**.

### Observed on Starter Kit fixture (draft scope)

| Metric | Value |
| --- | --- |
| Site average overall | **86** |
| Average coverage | **57%** |
| SEO readiness average | **33** |
| Other category averages | **100** |
| Pages needing improvement | **8** of 17 (threshold 80) |
| High-priority findings | **0** |

**Interpretation**

1. **High overall despite weak SEO.** With Content/A11y/Structure at 100, weighted overall ≈ `0.3×100 + 0.3×33 + 0.2×100 + 0.2×100 ≈ 79.9` ≈ 80 per page; site mean **86** still reads as “healthy” while SEO is clearly the only failing category. Editors must rely on category breakdown and top actions, not the headline alone.
2. **Coverage 57% > 35%.** Scores are shown; many rules are `unknown`/`notApplicable` (unmapped SEO properties until suggested aliases resolve). At **35%** minimum, a page can surface a confident-looking score while nearly two-thirds of rules never decided. Raising the floor would withhold more site averages and reduce misleading “green” headlines.
3. **Improvement threshold 80.** Eight pages flagged despite many overall scores of **80** (borderline). Pages at exactly 80 are not “needing improvement” by the `< 80` rule; medium priority still appears from warning findings (SEO title/description). Threshold is usable but couples “needs work” to warnings as much as the number.
4. **Page not found** scored **70** / SEO **0** — useful signal for utility pages if SEO rules apply; product may want utility/redirect document types marked `notApplicable` for SEO (owner decision / mapping).

### Alternative coverage floors (illustrative, not implemented)

| Min coverage | Effect on this fixture | Risk |
| --- | --- | --- |
| **0.35** (current) | Scores shown at 57% coverage | Headline can look strong while SEO mappings are thin |
| **0.50** | Still shows scores here | Hides more sites with sparse mappings — better honesty |
| **0.65** | Would **withhold** this site’s average (57% < 65%) | Forces mapping work before any site score; may frustrate pilots |
| **0.80** | Withholds almost all Starter Kit pages until explicit mappings | Aligns with “scores only when we know”; blocks M2 value |

**Recommendation (Proposed only, OD-11):** keep `content-health-v1-provisional` for pilots; prefer **raising minimum coverage toward 0.50** and/or **capping overall when any weighted category is below a floor** so SEO 33 cannot hide behind three 100s. Do **not** mark policy Accepted in this PR.

---

## D. Security findings (this run)

| Finding | Severity | Status |
| --- | --- | --- |
| Anonymous GET → 401 on all Content Studio Management routes probed | Expected | **PASS** |
| No write / publish endpoints in package | Expected | **PASS** |
| Live restricted-editor and no-Content-section UI matrix | Evidence gap | **BLOCKED** (unit/security tests exist) |
| Credential / AI / outbound | N/A | Not in M2; designed only in M3 docs |

No secrets, provider calls or content mutations performed.

---

## E. Defects fixed in this readiness PR

None required for M2 runtime on the Starter Kit host after #386. Remaining gaps are **evidence** (17 host UI, restricted users, multi-culture, custom site, full verify script), not product defects observed in admin UI.

Minor UX note (non-blocking): Health filter apply button reuses localisation key `contentStudio_statusRetry` (“Try again”) — consider a dedicated “Apply” string in a later polish issue.

---

## F. Remaining blockers / owner gates

1. **ADR-0018** and [OWNER-DECISIONS.md](OWNER-DECISIONS.md) OD-01…OD-13 — all **Proposed**.
2. **Scoring policy** approval (OD-11) before treating scores as production.
3. Complete live matrix: Umbraco 17 host UI, restricted editor, no-Content user, multi-culture, custom site.
4. Full repository `verify` vs clean integration baseline when host DLL locks are cleared.
5. No M3 implementation until decisions Accepted; backlog in [M3-BACKLOG.md](M3-BACKLOG.md) stays `Needs decision`.
