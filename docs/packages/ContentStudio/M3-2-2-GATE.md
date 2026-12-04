# M3.2.2 architecture gate report

> Prepared on the `task/content-studio-m3-2-2-ai-connections` branch after combined #390 + #391 validation.
> Owner: `harikrishna43`. This document does **not** accept any OD.

## Owner-confirmed facts (already Accepted)

| Item | Status |
| --- | --- |
| Customer-owned AI provider API keys (BYOK) | Confirmed / OD-14 distribution |
| Independently installable AI provider packages | **OD-14 Accepted** |
| Official account-based / keyless auth where permitted | Product direction confirmed; **implementation still gated** |
| ADR-0020 packaging + discovery direction | Distribution facts match OD-14; full ADR still **Proposed** |

## Required Acceptances before production credential storage / egress

| Decision | Current status | Blocks |
| --- | --- | --- |
| **OD-01** ADR-0018 + ADR-0019 | **Proposed** | Entire M3 production surface |
| **OD-04** Credential storage (Data Protection, core-owned) | **Proposed** | Connection/credential tables, encryption, key-ring canary |
| **OD-05** Transmission consent | **Proposed** | Consent tables, consent UI, content-bound egress |
| **OD-08** Permissions model | **Proposed** | Granular manage-connections / manage-credentials policies |
| Persistence / retention for connections & consent | OD-06/OD-07 **Proposed** (mapping tables already shipped under M3.1 task brief) | Audit retention defaults for AI connections |
| ADR-0020 full acceptance | **Proposed** (distribution only confirmed) | Treating credential/egress design as Accepted |

## Implemented in this PR (authorized without OD-04)

- Combined regression of #390 (AI Abstractions + discovery) and #391 (semantic mapping) on the integration tip.
- Extensible authentication contracts on `UMBFY.Umbraco.ContentStudio.AI.Abstractions` **0.2.0** (typed credential materials, reserved OAuth/enterprise modes, redacted `ToString`).
- Discovery API filters authentication modes to `AiImplementedAuthenticationModes` so Settings cannot advertise unimplemented logins.
- Gate documentation and backlog status update.

## Explicitly BLOCKED (not implemented)

1. Package migrations for AI connections, protected credentials, transmission consent, connection audit.
2. ASP.NET Core Data Protection credential persistence, rotation, key-ring canary, fail-closed behaviour.
3. Management APIs for connection CRUD, credential replace/delete, consent create/revoke.
4. Granular authorization policies beyond existing Read / ManageMappings interim wiring.
5. SSRF / egress gate and real (or fake-HTTP) outbound connection tests against providers.
6. Settings UI for add/edit connection, credential entry, consent management, connection test actions.
7. Concrete OpenAI / Gemini / Ollama packages.
8. Any transmission of authored website content.

## Owner actions to unblock full M3.2.2

1. Accept **OD-01**, **OD-04**, **OD-05**, and the M3.2.2 portion of **OD-08** (plus retention notes for connection audit) on [ARCHITECTURE-APPROVAL.md](ARCHITECTURE-APPROVAL.md) / [OWNER-DECISIONS.md](OWNER-DECISIONS.md).
2. Confirm consent copy / policy version string for OD-05.
3. Confirm Data Protection key-ring runbook expectations for IIS / Azure / containers / multi-node (OD-04).
4. Re-open implementation on a follow-up task branch after those rows are **Accepted**.
