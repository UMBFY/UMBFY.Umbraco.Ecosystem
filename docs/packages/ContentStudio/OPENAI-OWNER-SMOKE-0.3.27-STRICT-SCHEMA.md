# OpenAI owner smoke checklist (0.3.27 strict structured output)

> **NOT RUN** in the cloud agent. Owner-authorized only on a disposable host with a customer-owned
> BYOK key. Never commit keys, paste keys into PRs/issues, or leave keys in checked-in `appsettings`.

## Purpose

Confirm the P1 OpenAI strict-schema hotfix: SEO title / description generation with **business
context enabled** succeeds against the real OpenAI Responses API (no `Invalid schema for
response_format … Missing 'evidenceItemIds'`).

## Preconditions

- [ ] Disposable Umbraco **17** and/or **18** host with Content Studio **0.3.27** + AI.OpenAI **0.1.0**
- [ ] Customer-owned OpenAI API key in host secret store / env only
- [ ] Business profile + knowledge extraction fresh enough for business-aware generation
- [ ] Transmission consent + Data Protection key ring ready
- [ ] Budget / usage cap agreed; no production content mutation

## Steps

1. Install/pack Content Studio **0.3.27** (schema **13** unchanged).
2. Settings → AI Connections: OpenAI connection verified; secret never echoed.
3. Ensure Content Mapping covers SEO title and SEO description for a disposable document type.
4. Open AI Workspace → select disposable content → enable business context / transmitted knowledge.
5. Generate **SEO title only** with business context → proposal Ready for Review (no schema 400).
6. Generate **SEO description only** with business context → same.
7. Optional: multi-field SEO title + description in one job.
8. Confirm proposal review shows values; accept → apply draft only; published unchanged.
9. If the model cites no knowledge, confirm empty `evidenceItemIds` is accepted (job still completes).
10. Record sanitized diagnostics only (no prompts with secrets, no API keys).

## Record

| Channel | Host | SEO title + business | SEO description + business | Result | Notes (no secrets) |
| --- | --- | --- | --- | --- | --- |
| 18 | _owner_ | **NOT RUN** | **NOT RUN** | **NOT RUN** (agent) | |
| 17 | _owner_ | **NOT RUN** | **NOT RUN** | **NOT RUN** (agent) | |

Statuses: PASS / FAIL / BLOCKED / NOT RUN only. Do **not** mark real inference passed unless executed successfully.
