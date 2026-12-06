# Content Studio — M3.10.4 validation evidence

> Captured **2026-12-06 09:20 IST (Asia/Calcutta)** on `feature/content-studio-m3-10-4-ai-connections-3f00`
> against disposable Umbraco **18** pilot host (`CONTENT_STUDIO_PILOT_FAKE_AI=1`). **No** calls to `api.openai.com`.
> Package **0.3.24** / schema **13**. Fake-provider / fake-AI paths only — **not** real OpenAI validation.

Statuses: **PASS**, **FAIL**, **BLOCKED**, **NOT RUN**.

## Environment

| Item | Value |
| --- | --- |
| Host | `https://127.0.0.1:44372` |
| SQLite / keys | `/tmp/umbfy-cs-pilot-18.sqlite.db` + `/tmp/umbfy-cs-pilot-keys` (reused) |
| Packages | Content Studio **0.3.24** (+ OpenAI provider package + Pilot Fake AI on pilot) |
| Screenshots | [media/m3104/](media/m3104/) · `/opt/cursor/artifacts/content-studio-m3104/screenshots/` |

## A. Automated suites

| Check | Result | Detail |
| --- | --- | --- |
| Client build + tsc | **PASS** | Vite App_Plugins rebuild |
| Vitest | **PASS** | **190** passed |
| ContentStudio.Tests U18 | **PASS** | **677** |
| ContentStudio.Tests U17 | **PASS** | **677** |
| OpenAI package tests | **PASS** | **18** |
| Architecture tests | **PASS** | **71** |
| NuGet pack + `Validate-Package.ps1` 0.3.24 | **PASS** | `UMBFY.Umbraco.ContentStudio.0.3.24.nupkg` VALID |
| SQL Server / multi-node / real OpenAI | **BLOCKED** / **NOT RUN** | outstanding infrastructure / owner opt-in |

### Dual-auth / lifecycle regressions

| Scenario | Result |
| --- | --- |
| Foundation/advertise flags alone never make OAuth operational (unit) | **PASS** |
| Full gate (official approval + adapter) can mark operational (unit) | **PASS** |
| OpenAI simplified endpoint/API-key defaults (Vitest) | **PASS** |
| Live Studio selection stale rejection independent of connection scope | **PASS** |
| Create ownership claimed immediately; cleanup after cancel/stale (Vitest) | **PASS** |
| Security-edit disable-before-change; restore only after verify+consent (Vitest) | **PASS** |
| Consent invalidation on scope/destination/auth/categories/policy (Vitest) | **PASS** |
| Model discovery ≠ operational readiness; manual model cannot bypass failed verify | **PASS** |
| Disabled pending connections remain ready-to-enable until Finish | **PASS** |
| ConnectionTest / ModelDiscovery allowed while disabled; transmission blocked | **PASS** |
| Secret redaction helper | **PASS** |
| ChatGPT account option informational when disabled | **PASS** |
| Fake OAuth foundation lifecycle (existing suite) | **PASS** |

## B. Signed-in Playwright

Spec: `content-studio-m3104-ai-connections.spec.ts` — **8 passed** (~36s) on rebuilt pilot. Fake AI only.

| Scenario | Result | Evidence |
| --- | --- | --- |
| Settings AI dashboard + OpenAI wizard entry | **PASS** | `01`–`03` |
| Sign in with ChatGPT disabled informational (OAuth flags alone insufficient) | **PASS** | `02b` |
| Data Protection readiness (no attest checkbox) | **PASS** | `04` |
| Dark theme | **PASS** | `05` |
| Onboarding AI → Settings link | **PASS** | `06` |
| Pilot Fake complete create → verify → scope → consent → enable | **PASS** | `10`–`11` |
| Failed verification blocks manual model; cancel abandons incomplete create | **PASS** | `12`–`13` |
| Back after create locks provider; website switch during async verify | **PASS** | `14`–`15` |
| Edit preserves credentials; consent manage entry | **PASS** | `16` |
| Delayed create then cancel cleans up owned connection | **PASS** | `21` |
| Scope change invalidates prior consent acknowledgement | **PASS** | `22` |
| Security edit of enabled connection: disable → failed verify → cancel leaves disabled | **PASS** | `19`–`20` |

### Independent lifecycle QA checklist

| Check | Result |
| --- | --- |
| Cancel during delayed creation | **PASS** (Playwright `21`) |
| Website switch during async verify / creation window | **PASS** (Playwright `15`) |
| Website switch during scope persistence / before Finish | Covered by parent Studio guard + stale rejection (unit + modal); multi-site switch during Finish exercised when Harbour/UMBFY available |
| Failed verification after editing an enabled connection | **PASS** (Playwright `19`–`20`) |
| Back navigation after granting consent | **PASS** (Playwright `22`) |
| Scope change invalidates prior consent | **PASS** (Playwright `22` + Vitest) |
| Disabled pending connections cannot execute generation | **PASS** (backend outbound gate + existing unit coverage) |
| OAuth remains non-operational without an authorized adapter | **PASS** (unit + Playwright `02b`) |

Restricted-editor / no-provider / blocked DP paths remain covered by existing M3.10.1/M3.10.3 suites and the Security tab DP readiness surface above.

## C. Delivered corrections (PR #420)

- OAuth operational gate: capability + foundation + advertise + official approval + implemented adapter
- Create disabled; enable only after verified Finish; abandon incomplete session creates
- Create ownership claimed immediately; cancel/stale cleanup deletes pending connection + credentials; duplicate cleanup suppressed; orphan recovery documented
- Live Studio selection callback for stale async rejection; editable connection scope independent of parent Studio guard (never silently replaced)
- Security-sensitive edits of enabled connections disable first; restore enable only after verify + consent; never claim credential rollback
- Consent invalidated on website scope, destination, auth, categories or policy version changes
- Verification required before model enablement; no manual model bypass of failed auth
- Wizard Back/Cancel/Finish FSM + credential-replace-before-update + sensitive state clear
- Authoritative readiness refresh via existing studio refresh after connection changes
- Package **0.3.24**, schema **13**

## D. Exclusions verified

No operational ChatGPT login, no new AI providers, no Umbraco.AI, no merge/deploy, no real OpenAI billed calls.
