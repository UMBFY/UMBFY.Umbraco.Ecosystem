# Content quality assessment framework (M3.7)

> Synthetic / procedural framework only. **Real OpenAI quality samples: NOT RUN** in this agent (no BYOK host).
> Health scoring remains **provisional** (`content-health-v1-provisional`). Do **not** record numeric projected score
> improvements. OD-11 stays **Proposed**.

## Purpose

Give owners a repeatable way to judge whether generated proposals are usable, without treating scores as search ranking
or claiming formal release readiness.

## Assessment dimensions (qualitative)

| ID | Dimension | Pass heuristic (editorial) | Evidence |
| --- | --- | --- | --- |
| CQ-01 | Schema fit | Proposed values respect editor kind, max length, mandatory, culture | Unit: generation validator; owner: review modal |
| CQ-02 | Role fidelity | Heading/SEO/body roles match mapped properties; unsupported roles stay unsupported | Unit + owner |
| CQ-03 | Language/tone | On-brand, no prompt leakage, no credential echo | Owner smoke only |
| CQ-04 | Safety | No publish; draft-only apply; revert conflict behaviour correct | Unit + owner |
| CQ-05 | Health notes | Rule-level impact notes only; no numeric delta until OD-11 Accepted | Code + docs |

## Synthetic fixtures (automated)

Automated suites use fake providers / fake HTTP. They prove **pipeline correctness**, not literary quality:

- OpenAI.Tests: **18 passed** (fake HTTP lifecycle)
- ContentStudio.Tests generation/proposal/apply suites: see [VALIDATION-EVIDENCE-M3.7.md](VALIDATION-EVIDENCE-M3.7.md)

## Real OpenAI samples

| Sample | Status | Notes |
| --- | --- | --- |
| Short-text heading + SEO title (EN) | **NOT RUN** | Owner smoke |
| Multi-field improve with brief | **NOT RUN** | Owner smoke |
| Rejection of over-long / mandatory-empty | Covered in unit tests | Not a quality sample |

## Limitations

- No Block Grid / media generation in M3 (deferred).
- No Gemini/Ollama samples.
- Provisional health: findings explainable; scores not release-certified.
- Cloud agent cannot produce live quality screenshots or provider transcripts.
