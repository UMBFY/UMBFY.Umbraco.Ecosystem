# Validation evidence — OpenAI E2E PR A (fixtures + provider validation)

Branch: `feature/content-studio-openai-content-generation-3f00`  
Base: `feature/ai-content-automation` @ `d87bdae8` (#394)  
Packages: Content Studio **0.3.4**, AI.Abstractions **0.2.0**, AI.OpenAI **0.1.0** (unchanged versions)

## Scope of this PR

- Representative kit-independent content fixtures (schema, semantic mapping export, EN/DA page values).
- OpenAI connection lifecycle tests through Content Studio services (fake HTTP only).
- OpenAI package boundary tests.
- Delivery plan / backlog / owner-decision prioritization: OpenAI-first; other providers deferred.
- Owner smoke procedure for customer-owned keys (manual).

**Not in this PR:** durable jobs, generation engine, proposals, AI Studio workspace, live API calls, Gemini/Ollama.

## Decision gate status

| Decision | Status for PR A |
| --- | --- |
| OD-03 OpenAI | Accepted — validation authorised |
| OD-06 / OD-07 / OD-08 generation / OD-10 / OD-13 | Still Proposed — PR B/C/D blocked |
| OD-02 | Still Proposed — commercial gating before paid release |

## Automated results

| Check | Result |
| --- | --- |
| RepresentativeWebsiteFixtureTests | **PASS** (5) |
| OpenAiConnectionLifecycleTests | **PASS** (7) |
| OpenAI.Tests U18 (fake HTTP + package boundary) | **PASS** (18/18) |
| OpenAI.Tests U17 channel | **PASS** (18/18) |
| ContentStudio.Tests U18 | **PASS** (330/330) |
| ContentStudio.Tests U17 channel | **PASS** (330/330) |
| Architecture DependencyBoundary / ContentStudio | **PASS** (33) |
| Client lint / vitest | **NOT RUN** (no Client changes) |
| Live disposable Umbraco 17/18 host install matrix | **NOT RUN** — owner smoke |
| Real OpenAI API with customer key | **NOT RUN** — requires owner permission + budget |

## Live-host / owner smoke

Procedure: [OPENAI-PROVIDER.md](OPENAI-PROVIDER.md). Never commit keys, logs containing secrets, or production-site mutations.

## Remaining blockers for PR B+

1. Owner Accept OD-06 (job/proposal tables), OD-07 (job/proposal retention), OD-13 (lease worker).
2. Owner Accept OD-08 generation / review / apply / history verbs (and OD-09/OD-10 as required for C/D).
3. Disposable host evidence + optional authorised real OpenAI connectivity smoke.
