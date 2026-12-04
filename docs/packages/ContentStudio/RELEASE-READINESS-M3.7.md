# Release readiness checklist (M3.7)

> **Formal M3 release: NOT READY.** Technical QA for the assembled OpenAI-first workflow progressed on 2026-12-04
> (package **0.3.9**), but formal release readiness remains blocked.

## Distinction

| Gate | Meaning | Verdict |
| --- | --- | --- |
| **Technical QA** | Automated tests, packs, recovery hardening, documented owner-run gaps | **Partial PASS** — unit/client/arch/pack green; live host/SQL/OpenAI/browser/multi-node gaps remain |
| **Formal release readiness** | Owner decisions + live evidence + commercial/scoring gates | **NOT READY** |

## Checklist

| Item | Required | Status |
| --- | --- | --- |
| OD-01 / ADR-0018+0019 Accepted | Yes | PASS |
| OD-03 OpenAI-first; Gemini/Ollama deferred | Yes | PASS (deferred packages not in release) |
| OD-04/05/06/07/08/09/10/13 Accepted | Yes | PASS |
| **OD-02** free vs paid / licence keys | Yes for formal release | **Proposed — BLOCKER** |
| **OD-11** scoring policy finalisation | Yes for formal release | **Proposed — BLOCKER** (health remains provisional; no numeric projected improvements) |
| OD-12 Marketing | No (separate product) | Proposed / out of scope |
| ContentStudio 17+18 unit tests | Yes | PASS (428 / 3) |
| OpenAI fake-HTTP tests | Yes | PASS (18) |
| Client check/test/build | Yes | PASS (61 vitest) |
| NuGet pack core + Abstractions + OpenAI | Yes | PASS (0.3.9 / 0.2.0 / 0.1.0) |
| Architecture tests | Yes | PASS (68) |
| Apply/revert BookkeepingIncomplete recovery | Yes | PASS (0.3.9 fix + tests) |
| SQL Server disposable schema | Yes for formal | **NOT RUN** (`CONTENT_STUDIO_SQLSERVER_CONNECTION`) |
| Live host 17/18 + Playwright | Yes for formal | **BLOCKED / NOT RUN** |
| Owner OpenAI BYOK smoke | Yes for formal | **NOT RUN** |
| Multi-node shared DB + key ring | Yes for formal | **NOT RUN** |
| No Gemini/Ollama/Block Grid gen/media gen/Marketing in this release | Yes | PASS (not implemented) |

## Owner actions before formal M3 release proposal

1. Accept or amend **OD-02** and **OD-11**.
2. Run [M3-7-LOCAL-VALIDATION.md](M3-7-LOCAL-VALIDATION.md) on Windows/self-hosted with SQL + disposable hosts.
3. Complete [OPENAI-OWNER-SMOKE-M3.7.md](OPENAI-OWNER-SMOKE-M3.7.md).
4. Attach Playwright evidence under an agreed path (do not invent screenshots).
5. Re-evaluate [DEFECT-REGISTER-M3.7.md](DEFECT-REGISTER-M3.7.md).

Until then: **do not tag, publish to NuGet, or deploy** from this work.
