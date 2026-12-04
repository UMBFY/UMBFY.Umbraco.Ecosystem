# ContentStudio M3.4 validation evidence

> Captured on **2026-12-04** against package **0.3.6** on task branch
> `feature/content-studio-m3-4-content-generation-3f00`. Scope: schema-driven structured generation, whole-output
> validation, rich-text subset sanitiser, ReadyForReview proposal persistence (atomic with job Complete), read APIs.
> `UMBFY.Umbraco.ContentStudio.AI.Abstractions` stays **0.2.0**; `UMBFY.Umbraco.ContentStudio.AI.OpenAI` stays **0.1.0**.
> Base: `origin/feature/ai-content-automation` @ `0a9186cb` / #397. Architecture approvals: #396.
> Accepted: OD-01, OD-04, OD-05, OD-06, OD-07, OD-08, OD-09, OD-10, OD-13, OD-14 (scopes as recorded).
> OD-02 / OD-11 / OD-12 remain **Proposed**.

Statuses used below: **PASS**, **FAIL**, **BLOCKED**, **NOT RUN**.

## Environment

| Item | Value |
| --- | --- |
| Machine | Linux cloud agent VM, .NET SDK 10 |
| Umbraco | 18.1.1 (default channel) and 17.6.2 (`-p:UmbracoChannel=17`) |
| Databases | SQLite (in-process schema DDL). SQL Server schema tests require `CONTENT_STUDIO_SQLSERVER_CONNECTION` |
| Host site | Not started (no signed-in backoffice session in this run) |

## A. Automated verification

| Check | Result | Evidence |
| --- | --- | --- |
| ContentStudio.Tests (Umbraco 18, Release, `SkipClientBuild=true`) | **PASS** | `386 passed`, 0 failed |
| Composer registers `SchemaDrivenGenerationJobExecutor` (not Fake / not OpenAI) | **PASS** | `ContentStudioComposerTests` |
| Migration plan ends at `content-studio-proposals-v1`; SchemaVersion `4` | **PASS** | `ContentStudioMigrationPlanTests` |
| Validator rejects extra field / wrong type / over-length / malformed JSON | **PASS** | `GenerationOutputValidatorTests` |
| Rich-text script / handlers / javascript: rejected; safe subset normalised | **PASS** | `RichTextSubsetSanitizerTests` / validator |
| Atomic proposal + Complete on valid fake structured output | **PASS** | `SchemaDrivenGenerationJobExecutorTests` |
| Invalid output → no proposal; job stays Running for worker fail path | **PASS** | `SchemaDrivenGenerationJobExecutorTests` |
| Prompt-injection brief does not widen JSON schema / roles | **PASS** | `SchemaDrivenGenerationJobExecutorTests` |
| Excluded document type → no provider call | **PASS** | `SchemaDrivenGenerationJobExecutorTests` |
| Context assembler omits out-of-plan properties | **PASS** | `SchemaDrivenGenerationJobExecutorTests` |
| Security: `ViewProposals` GET-only proposals controller | **PASS** | `ContentStudioSecurityTests` |
| Secret-shaped property names on proposal view models | **PASS** | `SecretLeakageTests` |
| Umbraco 17 compatibility project | **PASS** | `3 passed` (`UmbracoChannel=17`) |
| OpenAI.Tests (fake HTTP) | **PASS** | `18 passed` |
| Client Vitest (`@umbfy/umbraco-content-studio` 0.3.6) | **PASS** | `45 passed` |
| NuGet pack 0.3.6 | **PASS** | `artifacts/packages/ContentStudio/UMBFY.Umbraco.ContentStudio.0.3.6.nupkg` |
| SQL Server schema tests (live disposable DB) | **NOT RUN** | `CONTENT_STUDIO_SQLSERVER_CONNECTION` unset |
| Full `scripts/verify.sh` / architecture suite | **NOT RUN** | Targeted Content Studio validation executed instead |
| Live OpenAI / paid provider calls | **NOT RUN** | Fake structured provider / fake HTTP only |
| Signed-in backoffice smoke (17/18) | **NOT RUN** | No host session in this agent |

## B. Database validation

| Database | Result | Notes |
| --- | --- | --- |
| SQLite | **PASS** | `ContentStudioSqliteSchemaTests` — proposal / proposal-item tables + job unique indexes |
| SQL Server | **NOT RUN** | Env var unset; migration plan and DTO indexes covered by unit tests |
| Upgrade 0.3.5 → 0.3.6 on an existing site | **NOT RUN** | Needs a running host. Additive step `content-studio-proposals-v1` (plan tests **PASS**) |

## C. Architecture decisions exercised

| Decision | Result |
| --- | --- |
| OD-06 proposal + item tables; additive migration; portable NPoco DTOs | **PASS** (code + SQLite schema + plan); live SQL Server **NOT RUN** |
| OD-07 retention defaults; raw prompts/responses not retained | **PASS** (design: validated values only on items; no raw response storage) |
| OD-08 ViewProposals + existing generation verbs | **PASS** |
| OD-09 only Valid explicit mappings write-eligible | **PASS** (plan builder) |
| OD-10 proposals only; no apply/publish in this slice | **PASS** |
| OD-13 lease worker; Completed requires ProposalId; atomic Complete+proposal | **PASS** |
| Core provider-independent; no OpenAI reference in production DI | **PASS** |

## Remaining gaps

1. Live SQL Server disposable-database schema run.
2. Hosted Umbraco 17/18 signed-in backoffice smoke for jobs + proposals APIs.
3. Live provider call with real consent/egress (optional owner smoke).
4. M3.5 proposal review UI / decision endpoints.
5. Full `scripts/verify.sh` / architecture suite not re-run for this slice alone.
