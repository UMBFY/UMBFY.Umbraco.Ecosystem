# ContentStudio M3: owner decision record

> **Status: partially accepted.** Recommendations are an architect's proposal for the owner (`harikrishna43`) to accept,
> amend or reject. Until a decision is recorded as **Accepted** (in an ADR or an owner-signed amendment to this table),
> the work it gates stays `Needs decision` in [M3-BACKLOG.md](M3-BACKLOG.md).
> Merging [#387](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/pull/387) (M3 readiness docs) or
> [#388](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/pull/388) (ADR-0026) did **not** accept any decision.
>
> - **OD-14** (modular AI provider packaging + BYOK distribution): Accepted for the distribution model only (2026-12-03).
> - **2026-12-04, owner M3.2.2B task brief:** **OD-01**, **OD-04**, **OD-05**, the **M3.2.2 portion of OD-08**, the
>   **connection-table portion of OD-06** and the **connection-audit retention portion of OD-07** are **Accepted**.
>   [ADR-0018](../../architecture/adr/0018-content-generation-schema-driven-byok.md) is Accepted with the
>   [ADR-0026](../../architecture/adr/0026-content-studio-m3-architecture-amendments.md) amendments, and
>   [ADR-0027](../../architecture/adr/0027-content-studio-modular-ai-providers.md) is Accepted for the credential and
>   egress design that matches OD-14 + OD-04/OD-05.
> - **2026-12-04, owner M3.2.3 task brief:** **OD-03** Accepted (OpenAI first; Gemini/Ollama follow-on PRs).
> - **2026-12-04, owner OpenAI E2E content-automation brief:** Prioritize completing the OpenAI end-to-end generation
>   workflow before other provider packages. **Gemini, Ollama, Anthropic, Azure OpenAI, DeepSeek and other providers
>   are temporarily deferred** (OD-03 first-wave names remain Accepted; empty scaffolds still forbidden).
> - **2026-12-04, owner M3 generation architecture approval:** **OD-06**, **OD-07**, **OD-08**, **OD-09**, **OD-10**
>   and **OD-13** are **Accepted** (full scopes below). Authorises M3.3 durable jobs and subsequent M3.4–M3.6
>   generation / proposal / apply work subject to incremental migrations. Does **not** accept OD-02, OD-11 or OD-12.
> - **Still Proposed:** OD-02 (free vs paid / licence keys), OD-11 (scoring policy), OD-12 (Marketing boundary).
> - **2026-12-05, owner M3.8B brief:** **OD-15** and **OD-16** are **Accepted** (BYOAI; prefer direct install↔OpenAI;
>   no mandatory broker; personal ChatGPT connections; interactive generation only; unattended subscription inference
>   disabled). Owner authorises **provider-independent OAuth foundation** (PR B) before OpenAI commercial eligibility.
>   Still **not** OpenAI commercial approval and **not** permission to advertise operational ChatGPT login UI.
>   See [M3.8-SIWC-FEASIBILITY.md](M3.8-SIWC-FEASIBILITY.md) and
>   [ADR-0028](../../architecture/adr/0028-content-studio-siwc-distribution.md).
> - **2026-12-05, owner M3.9 Business & Brand Intelligence brief:** **OD-17** and **OD-18** are **Accepted** for
>   deterministic foundations (structured profiles, site assignment, culture overrides, named BI permissions, schema 9).
>   Authorises M3.9.1 persistence/API work. Does **not** accept licence gating (OD-02), AI discovery transmission
>   beyond OD-05, operational ChatGPT login, vector/crawler infrastructure, or Shared promotion of the profile contract.
>   See [M3.9-BUSINESS-INTELLIGENCE.md](M3.9-BUSINESS-INTELLIGENCE.md) and
>   [ADR-0029](../../architecture/adr/0029-content-studio-business-brand-intelligence.md).
> - **2026-12-24, owner request:** build an **`AI.OpenRouter`** package now, next to `AI.OpenAI` (amends the order in OD-03).
>   Other reserved providers stay deferred.

How to use: record outcomes on the [ARCHITECTURE-APPROVAL.md](ARCHITECTURE-APPROVAL.md) checklist, then change a
decision's **Status** here (`Proposed` → `Accepted` / `Rejected` / `Deferred`), adding the date. Where the decision
touches an ADR, a public contract, licensing, permissions, stored schema or secrets handling, accept or amend the
ADR in the same PR (repo rule 10). Do not infer acceptance from silence or from an implementation PR.

## Summary

| ID | Decision | Recommended option | Gates | Status |
| --- | --- | --- | --- | --- |
| OD-01 | ADR-0018 acceptance | Accept **with** [ADR-0026](../../architecture/adr/0026-content-studio-m3-architecture-amendments.md) (section OD-01) | Everything in M3 | **Accepted** — 2026-12-04 (M3.2.2B brief) |
| OD-02 | Free vs paid boundary | Inventory, health, manual remediation free; provider-backed generation paid | Licence keys; M3.2+ release | Proposed |
| OD-03 | Initial provider packages | OpenAI, Gemini and Ollama as first NuGet packages; others reserved | M3.2.3–M3.2.5 | **Accepted** — 2026-12-04 (M3.2.3); OpenAI E2E prioritized; Gemini/Ollama deferred until OpenAI workflow validated |
| OD-04 | Credential storage | Data Protection-protected, **core**-owned table; deployment-supplied secret later | M3.2.2 | **Accepted** — 2026-12-04 (M3.2.2B brief) |
| OD-05 | Transmission consent | Per provider connection and site, explicit, versioned, revocable | M3.2, M3.3 | **Accepted** — 2026-12-04 (M3.2.2B brief); policy `content-studio-transmission-consent-v1` |
| OD-06 | Job/proposal persistence | Package-owned tables, SQL Server + SQLite, additive forward-only migrations | M3.3 | **Accepted** — 2026-12-04 (connections earlier; jobs/proposals/apply/audit/usage now Accepted; incremental) |
| OD-07 | Retention | Short, content-minimising defaults in `M3-JOBS-PROPOSALS.md` section 10 | M3.3, M3.6 | **Accepted** — 2026-12-04 (connection audit earlier; full job/proposal/usage defaults now Accepted) |
| OD-08 | Permissions | Layered: ContentStudio policies + native node permission + manage-only admin policies | M3.1–M3.6 | **Accepted** — 2026-12-04 (M3.2.2 earlier; generation/review/apply/revert/history now Accepted) |
| OD-09 | Semantic mapping | Persist explicit mappings in package tables; one clear match is used without setup; Shared contract deferred | M3.1 | **Accepted** — 2026-12-04 (owner M3 generation architecture approval); **amended** 2026-12-24 (automatic use of clear matches) |
| OD-10 | Content application | Draft-only via Umbraco's content editing API; existing documents only; per-field revert | M3.4–M3.6 | **Accepted** — 2026-12-04 (owner M3 generation architecture approval) |
| OD-11 | Scoring policy | Keep provisional; rule-level impact in review; no numeric delta until approved | M3.5, M3.7 release | Proposed |
| OD-12 | Marketing boundary | Separate product, file-based brief handoff, no Shared contract yet | MA-001 | Proposed |
| OD-13 | Background execution | Lease-based hosted worker on any enabled node | M3.3 | **Accepted** — 2026-12-04 (owner M3 generation architecture approval) |
| OD-14 | Modular AI provider packaging | Independently installable `ContentStudio.AI.*` NuGets + BYOK; Abstractions family contract (not Shared) | M3.2.* | **Accepted (distribution model only)** — 2026-12-03 owner confirmation |
| OD-15 | SIWC / BYOAI distribution | BYOAI; prefer direct install↔OpenAI; optional callback broker only if proven required; never shared UMBFY AI subscription; keep customer API-key | M3.8 PRs B–E | **Accepted** — 2026-12-05 (owner M3.8B brief) |
| OD-16 | SIWC connection tenancy & background | Personal-by-default; multi-account / multi-install isolation; no cross-user plan sharing; unattended jobs denied until provider+owner permit | M3.8 PRs C–E | **Accepted** — 2026-12-05 (owner M3.8B brief) |
| OD-17 | Business / brand profile domain | Package-owned structured documents; multi-profile; one assignment per site root; culture inheritance; optimistic revisions + audit | M3.9.1+ | **Accepted** — 2026-12-05 (owner M3.9 brief) |
| OD-18 | Business intelligence permissions | Named view/manage/discovery/review policies (OD-08 layering); Settings for manage; Content for view/review | M3.9.1+ | **Accepted** — 2026-12-05 (owner M3.9 brief) |
| OD-19 | Extracted knowledge retention | 90-day terminal item/job retention; purge items with source delete; max items/source + text length bounds | M3.9.3+ | **Proposed** |
| OD-20 | Consent for page text | Separate `page-text` category (first in policy v2, shipped with v3); existing consents must be given again | Translation | **Accepted** when the owner merges policy v3 (OD-22) |
| OD-21 | AI models for each kind of work, and what continues at a limit | Administrator chooses models and their order for each website; never automatic, never without consent | AI connectors | **Accepted** — 2026-12-24 (owner request) |
| OD-22 | Plain words in the consent text | Consent policy v3: plain label for guidance, and names of blocks and fields are mentioned | AI connections | **Accepted** when the owner merges policy v3 |

---

## OD-01 ADR-0018 acceptance

**Question.** Accept ADR-0018 (schema-driven, credential-free, proposal-based content generation) as the baseline for
M3?

**Recommended.** **Accept with amendments** recorded in
[ADR-0026](../../architecture/adr/0026-content-studio-m3-architecture-amendments.md) (not a quiet rewrite of ADR-0018):

1. *Shared contract timing.* Two-consumer rule stands; Content Studio + Starter Kit may satisfy it only in a Shared →
   Hub → packages release; until then Shared profile contract stays deferred (package-owned mappings).
2. *Data-processing wording.* Architectural claim only (no UMBFY-operated inference receiving customer content); no
   absolute legal “processor” claim.
3. *Provider errors.* Sanitized provider messages (scrub + length cap), not raw bodies or prompts.
4. *Gaps ADR-0018 was silent on:* package-owned persistence; granular permissions per verb; retention; durable key
   ring and fail-closed credentials; transmission consent/egress; human approval with draft-only reversible apply.

Owner checklist: [ARCHITECTURE-APPROVAL.md](ARCHITECTURE-APPROVAL.md).

**Alternatives.** (a) Accept as is, and absorb the gaps in implementation PRs (risk: design decisions made in code
review). (b) Reject or supersede with a different architecture (for example a UMBFY-hosted inference service; this
reverses the credential-free principle and the data-processing posture). (c) Defer M3 and ship only M0–M2.

**Consequences.** Acceptance unblocks M3.x planning; it does not by itself make any issue `Ready`. Amendments add one
ADR PR before implementation. Rejecting (b) would require re-deriving licensing, privacy and platform design.

**Risks.** Accepting as is leaves ambiguity about Shared; rushing acceptance to start code risks building on the
unresolved items below.

**Status: Accepted — 2026-12-04** via the owner M3.2.2B task brief. ADR-0018 is Accepted with all nine
ADR-0026 amendments. This acceptance does not make any issue `Ready` by itself and does not accept OD-02, OD-03 or
OD-10…OD-13.

## OD-02 Free vs paid boundary

**Question.** Which capabilities are free (offline, no key) and which require a licence feature key?

**Recommended.** Free core: inventory, schema discovery, health and SEO scoring, manual remediation checklist, semantic
mapping management (it improves read-only scoring too). Paid: provider-backed generation, proposal review/apply/revert,
and later Block Grid, media and bulk capabilities. Feature keys gate **capability, not consumption**, consistent with
ADR-0009 and ADR-0018; keys are append-only; verified offline. Content Studio stays useful with no licence.

**Alternatives.** (a) Everything free in M3, monetise later (risk: price anchoring, harder to introduce later). (b) Mapping
also paid (risk: weakens the free core and the pilot story). (c) Per-seat or consumption licensing (not expressible by
offline verification; rejected by ADR-0018).

**Consequences.** Server-side capability checks on every generation, apply and revert entry point; graceful degradation to
M2 on absence; a documented upgrade path. Need an owner choice of key names and tiers before M3.2 can be released.

**Risks.** Gating mapping makes the free tier less honest about scores; gating too little undermines the commercial case.
A licence bypass is a *capability* bypass only, because UMBFY holds no inference.

**Update 2026-12-24.** The owner chose a free plan with an account and a limited number of new and translated pages, and paid
plans Pro and Agency. All numbers belong to the plan in the portal, not to the package. The key names and the split are in
[LICENSING.md](LICENSING.md). Counting pages is the one exception to "capability, not consumption"; it is counted by the portal
and only for plans with a limit. Prices and the package licence remain owner decisions.

**Status: Proposed** (plan model chosen by the owner; key names and package licence wait for approval)**.**

## OD-03 Initial providers

**Question.** Which **independently installable** provider packages ship first?

**Recommended.** First wave: **`AI.OpenAI`**, **`AI.Gemini`**, **`AI.Ollama`** (hosted + second hosted API shape +
self-hosted). Reserved names for later (do not scaffold empty projects): Anthropic, AzureOpenAI, DeepSeek,
OpenAICompatible. Prefer plain HTTP over vendor SDKs where practical; vendor types never leak into Abstractions/core.

**Alternatives.** (a) OpenAI + Ollama only (faster; weaker proof of multi-vendor descriptors). (b) All reserved names
in one release (rejected: empty packages forbidden). (c) Hosted only (loses tenant-local story).

**Consequences.** Separate NuGets, fixtures and nupkg validation per package; Settings shows only installed packages.

**Risks.** Three first-wave packages increase surface; mitigate with shared Abstractions contract tests and fake HTTP
servers; no production keys in CI.

**Status: Accepted** — 2026-12-04 via owner M3.2.3 task brief (`harikrishna43`). First implementation PR is
`AI.OpenAI` only; Gemini and Ollama remain approved first-wave packages but ship in separate PRs (no empty scaffolds).
**Prioritization (2026-12-04 OpenAI E2E brief):** complete the OpenAI connection → generation → proposal workflow
before implementing Gemini/Ollama or other reserved providers.

## OD-04 Credential storage

**Question.** How are provider credentials stored?

**Recommended.** Data Protection-protected ciphertext in a **Content Studio core**-owned table (not in provider
packages), separate from non-secret connection settings, per-credential sub-purpose, write-only APIs, canary-based
key-ring health, **fail-closed** without a durable shared key ring and an operator attestation. Add
**deployment-supplied secrets** (environment/secret-store reference) as a later second mode for enterprise. Aligns with
OD-14 (providers must not create independent credential databases).

**Alternatives.** (a) Deployment-supplied secrets only (strongest; no in-product setup; worse for agencies and small
sites). (b) Store in Umbraco configuration or content (rejected: readable by editors/exports). (c) Reversible custom
encryption (rejected: do not roll our own).

**Consequences.** A production prerequisite on the customer's hosting (shared key ring, same application name on every
node); setup UX must explain it; restored databases in a different environment show providers as `Unavailable`.

**Risks.** Detection of "durable key ring" is heuristic, so the attestation carries real weight; misconfiguration
leads to unreadable credentials (availability, not confidentiality). A leaked database alone does not reveal keys unless
the key ring is stored beside it: advise separating them.

**Status: Accepted — 2026-12-04** via the owner M3.2.2B task brief, as recommended: Data Protection ciphertext in
the core-owned `umbfyContentStudioAiCredential` table, sub-purpose per credential id, write-only APIs, key-ring canary,
fail-closed without the `UMBFY:ContentStudio:Ai:DurableKeyRingAttested` operator attestation. Deployment-supplied
secrets remain a later, separately approved mode. Operator guidance:
[DATA-PROTECTION-RUNBOOK.md](DATA-PROTECTION-RUNBOOK.md).

## OD-05 Transmission consent

**Question.** How does the customer organisation consent to sending content to a provider, and who can record it?

**Recommended.** Explicit, recorded, **per provider connection and per site**: data categories, exclusion rules,
acknowledgement with who/when and a **policy text version**, invalidated on endpoint host/kind/policy change or credential
removal, and shown (host, categories, item count) in every pre-flight. Recorded by the administrator permission. Consent
copy is owner/legal-approved, not developer prose. No absolute legal claim about UMBFY's role.

**Alternatives.** (a) Installation-wide consent only (simpler; weak for multi-site agencies). (b) Implicit consent by
configuring a key (rejected: an API key is not an informed decision). (c) A separate "consent officer" permission (stronger
separation of duties; more setup).

**Consequences.** One more setup step; a consent record to audit; blocks generation until recorded.

**Risks.** Wording errors create false assurance; users may over-consent. Mitigation: legal review of the text; show the
actual destination every run.

**Status: Accepted — 2026-12-04** via the owner M3.2.2B task brief: per connection and per site (installation-wide
`Guid.Empty` allowed), explicit acknowledgement, recorded categories, destination host and policy version
`content-studio-transmission-consent-v1`, invalidated on provider identity, credential, site scope or policy change, and
revocable. Approved wording: [CONSENT-POLICY-v1.md](CONSENT-POLICY-v1.md). Recording consent sends nothing; no authored
content is transmitted in M3.2.2.

## OD-06 Job and proposal persistence

**Question.** Where do jobs, proposals, apply records and audit live?

**Recommended.** **Package-owned tables** created by the package's own migration plan, supporting **SQL Server and
SQLite**, with additive, idempotent, forward-only migrations, conditional-update concurrency, sentinel values instead of
`NULL` in unique keys, and a disable switch as the rollback path. See [M3-JOBS-PROPOSALS.md](M3-JOBS-PROPOSALS.md).

**Alternatives.** (a) Content nodes (permission and delivery-exposure problems; see the mapping doc). (b) In-memory/files
(not multi-node safe, lost on recycle). (c) An external queue/database (adds infrastructure customers do not have).

**Consequences.** The package becomes a stateful product with a migration lifecycle, retention duty and upgrade
tests on both providers.

**Risks.** First migrations are the hardest to change; SQLite and SQL Server behavioural differences (nulls in unique
indexes, concurrency); table residue after uninstall. Mitigation: design review of schema before the first migration,
both-provider fixtures, documented purge.

**Status: Accepted — 2026-12-04** via the owner M3 generation architecture approval (`harikrishna43`). Scope:

- Package-owned tables for **generation jobs, proposals, proposal items, apply records, audit records and usage
  records**, in addition to the already-Accepted AI connection / credential / consent / connection-audit / key-ring
  canary tables (`content-studio-ai-connections-v1`).
- SQL Server and SQLite; additive migrations; optimistic concurrency; atomic operations; portable types; sentinel
  values instead of `NULL` in unique keys.
- Tables are implemented **incrementally per milestone** (M3.3 jobs first; proposal/apply tables in M3.4–M3.6).
- Connection-table acceptance from the M3.2.2B brief (2026-12-04) is preserved.

## OD-07 Retention

**Question.** How long are jobs, proposals, before/after values, audit and usage kept?

**Recommended.** Defaults in [M3-JOBS-PROPOSALS.md](M3-JOBS-PROPOSALS.md) section 10: terminal jobs 30 days; rejected/stale
proposals 30 days; applied proposal values 180 days then hashes only; audit metadata 12 months; usage 13 months
aggregated; prompts and raw provider output **not stored**; lease-coordinated sweeps; administrator purge.

**Alternatives.** (a) Keep everything until deleted (risk: unbounded customer content in package tables). (b) Store prompts
for diagnostics (opt-in, short retention only). (c) Longer audit windows for regulated customers (configurable).

**Consequences.** Revert is only available inside the retention window; support diagnosis lacks prompts by default.

**Risks.** Too short blocks legitimate revert and audit; too long accumulates sensitive text. Customer-specific legal
retention requirements may differ and are theirs to set within deployment maxima.

**Status: Accepted — 2026-12-04** via the owner M3 generation architecture approval (`harikrishna43`). Approved
defaults (administrators may configure within documented safe limits):

| Data | Retention |
| --- | --- |
| Terminal generation jobs | **30 days** |
| Rejected and stale proposals | **30 days** |
| Applied proposal values | **180 days**, then hashes only |
| Audit metadata | **12 months** |
| Aggregated usage statistics | **13 months** |
| Raw prompts | **Not retained** |
| Raw provider responses | **Not retained** |

Active (non-terminal) jobs are protected from retention cleanup. Connection-audit retention Accepted earlier
(M3.2.2B: 12 months, no secrets/content) is preserved.

## OD-08 Permissions

**Question.** How are the new capabilities authorised?

**Recommended.** **Layered**, default deny:

1. Content Studio policies per verb: **Read** (existing), **Generate**, **Review/Apply**, **Revert**, **Manage mappings**,
   **Manage providers/consent**, **View history**;
2. **plus** native Umbraco permission to update the target node, start-node scope and culture, evaluated server-side
   at request, run and apply time;
3. administrator-only for providers, consent and mappings. Mechanism for expressing 1 in Umbraco's user group
   permissions (custom granular permissions) is confirmed in an implementation spike on both channels; fallback is a
   policy over user group membership configured by the deployment.

Whether a requester may also apply their own proposal (four-eyes) is a configurable policy, default **allowed** for users
holding both permissions.

**Alternatives.** (a) Reuse only Content section access (too coarse; any editor could generate and apply). (b) A new
backoffice section (heavier, separate access model). (c) A package-owned role table (duplicates Umbraco user groups and
will drift).

**Consequences.** `ContentStudioSecurityTests` must be extended (policy per verb; POST/PUT/DELETE permitted only with
the right policy), not relaxed. A permission UI is Umbraco's user group editor, not ours.

**Risks.** A permission spike may show a difference between 17 and 18. A mismatch between ContentStudio permission and native
node permission is a privilege-escalation risk, hence both are required.

**Status: Accepted — 2026-12-04** via the owner M3 generation architecture approval (`harikrishna43`). Scope:

- Granular Content Studio permissions covering: generate content; create generation jobs; cancel generation jobs;
  view authorized jobs and history; review proposals; apply proposals; revert changes; manage semantic mappings;
  manage providers and connections; manage transmission consent.
- Combined with native Umbraco document, start-node and culture authorization; default deny; revalidation at request,
  execution and application time.
- Native Umbraco user-group permissions where supported, with the documented deployment policy fallback where
  necessary.
- Configurable four-eyes approval; self-approval only when the user holds both required permissions **and** the
  deployment policy permits it.
- M3.2.2 connection/credential/consent/test/audit policies Accepted earlier (2026-12-04) are preserved.

## OD-09 Semantic mapping

**Question.** How are semantic roles mapped to properties, stored and governed? See [M3-SEMANTIC-MAPPING.md](M3-SEMANTIC-MAPPING.md).

**Recommended.** Persist **explicit** mappings in package-owned tables (scope: site, type, culture, role; `explicitNone`
supported; binding fingerprint with `Valid/NeedsReview/Broken/Ambiguous`). Generation requires `explicit` and `Valid`.
Suggestions can be promoted by an administrator. JSON export/import for promotion across environments. **Do not** add
`IUmbfyContentProfileProvider` to Shared until the "two consumers" question (OD-01) is settled and a consumer is being
released in the same change. No Starter Kit aliases in Content Studio.

**Alternatives.** (a) Content-node storage (see doc). (b) Allow `suggested` for writes with per-run confirmation (faster
onboarding; higher wrong-field risk). (c) Ship the Shared contract with M3.1 (earlier Starter Kit uplift; speculative contract
risk).

**Consequences.** Explicit mapping work for each site before generation (a deliberate trust step); more pages become
assessable in health, which may shift scores.

**Risks.** Mapping fatigue (mitigated by one-click promote and export/import); drift after schema changes (mitigated by
fingerprints and refusal).

**Status: Accepted — 2026-12-04** via the owner M3 generation architecture approval (`harikrishna43`). Persistent
explicit semantic mappings, schema fingerprints, mapping revisions, drift detection and reconfirmation. Only **valid
explicit** mappings may participate in write-capable AI generation. No unnecessary Shared contracts; no hardcoded
Starter Kit aliases. Mapping persistence shipped under the M3.1 task brief is now formally Accepted under this
decision.

**Amended — 2026-12-24** by the owner (`harikrishna43`), to remove the setup work for each site. This replaces "Only
**valid explicit** mappings may participate" above:

- **Clear matches are used at once.** When nobody has decided about a role and exactly one property is a strong match, in
  an editor Content Studio can write, that property is used. It is worked out from the live schema on every read and never
  stored, so new and changed fields are picked up without any action.
- **Unclear matches wait:** two strong matches, or a name that only looks right. A person can choose, or press "Let AI
  choose". AI then decides only what nobody decided, from field names and never from content, and each choice is stored as a
  mapping marked `Ai` that a person can change. AI never starts this by itself.
- **A person's decision always wins**, also "Not used". A decision made on a composition counts for every type that uses it
  and need not be repeated on each type.
- A decision whose field changed since (`NeedsReview`, `Broken`) is still refused, and is not replaced by an automatic one.
- Unchanged: the text is reviewed before it is saved, and only saved as a draft.

## OD-10 Content application

**Question.** How are accepted proposals written, and what can M3 create?

**Recommended.** Apply **saves a draft only**, through Umbraco's supported content editing API (final choice confirmed
by a spike on both channels), one document and culture per operation, after fresh authorisation, version/value/schema/mapping
checks and re-validation. Revert is a new authorised revision, **per field**, only where the field still holds the applied
value. M3 works on **existing documents** (including blank drafts the author created natively); no automatic node
creation. Reviewer inline edit before accept: permitted if the edited value is revalidated and flagged (owner may
defer). Never publish; never partially apply.

**Alternatives.** (a) Native whole-version rollback as the only revert (simpler; destroys unrelated later edits). (b) Allow
node creation in M3 (needs Create permission modelling and parent/template/culture decisions; better in M4/M7). (c) Direct
database writes (rejected).

**Consequences.** A well-defined, auditable write path; revert is conflict-aware and partial by design; stored before/after
values (retention, OD-07).

**Risks.** Edge cases in variant and invariant content, and in other packages' handlers reacting to saves. A content-editing
API behaviour difference between 17 and 18. Mitigation: spike; dual-channel round-trip tests.

**Status: Accepted — 2026-12-04** via the owner M3 generation architecture approval (`harikrishna43`). Generated
content must first become a validated, reviewable proposal. Authorized editors accept or reject individual proposed
changes. Apply approved changes only to **existing** Umbraco documents as **drafts**. Conflict-aware per-property
revert. Revalidate content versions, existing values, permissions, schema and mapping revisions before applying.
**Never** automatically publish. Implementation remains milestone-gated (M3.4–M3.6); this acceptance authorises those
PRs, it does not ship apply/revert in the M3.3 jobs PR.

## OD-11 Scoring policy

**Question.** Is `content-health-v1-provisional` approved, and may M3 present score impact?

**Recommended.** Keep it **provisional** until the owner approves a test set (existing owner gate). In M3 review, show
**rule-level** before/after impact, not a numeric delta. Approving or changing the policy follows the documented process
(new policy version, updated docs, changelog; superseding ADR if it contradicts ADR-0018).

**Alternatives.** (a) Approve now and show score deltas (faster, unvalidated claim). (b) Hide all scoring in review (loses
the feedback loop).

**Consequences.** M3 can ship without the scoring decision; the score impact feature is an additive later change.

**Risks.** Persisted mappings change coverage and scores: do not present them as a production capability without approval.

**Status: Proposed.**

## OD-12 Marketing boundary

**Question.** What is the boundary between Content Studio and the proposed UMBFY.Marketing? See
[MARKETING-INTEGRATION.md](MARKETING-INTEGRATION.md).

**Recommended.** Separate product; no direct coupling; no speculative Shared contract; brief handoff by **user-initiated
import/export of a documented JSON brief**; separate credential stores; separate state machines; Content Studio never
publishes; no live social connectors in readiness. MA-001 stays `Needs decision` until the owner approves the Marketing
product form (package, platform service or both).

**Alternatives.** (a) A shared provider-connection broker in Shared (avoids re-entering keys; needs two consumers and
weakens credential isolation). (b) Marketing as a feature inside Content Studio (couples two risk profiles, social
credentials in the CMS package). (c) Drop Marketing for now.

**Consequences.** Clean separation and independent releases; a customer using both configures two credential sets.

**Risks.** Duplicate configuration friction; temptation to couple later. A Marketing service holding social tokens has a
different threat model that needs its own ADR.

**Status: Proposed.**

## OD-13 Background execution model

**Question.** How does background generation run across nodes?

**Recommended.** A hosted background service on each node **that is enabled by deployment configuration**, claiming work
via database leases with heartbeat, idempotency keys, bounded retries, and graceful shutdown. Correctness does not depend
on Umbraco's server role.

**Alternatives.** (a) Run only on the scheduling-publisher node (simpler, single point and tied to Umbraco role semantics).
(b) Use Umbraco's own background job infrastructure (less control over leases and retries; confirm availability on both
channels). (c) Synchronous generation inside the request (rejected: timeouts, no cancel/recovery, unsafe on load-balanced
sites).

**Consequences.** Lease and clock-skew handling must be tested; SQLite deployments are single-node by nature.

**Risks.** Double provider calls after crash (bounded, disclosed); lease tuning.

**Status: Accepted — 2026-12-04** via the owner M3 generation architecture approval (`harikrishna43`). Durable,
deployment-enabled hosted background workers with database-backed leases, atomic job claiming, heartbeats, lease
renewal, idempotency, bounded retries, cancellation, graceful shutdown, restart recovery, and multi-node coordination
on SQL Server. SQLite is supported for **single-node** deployments. No required Redis, Hangfire, RabbitMQ or
mandatory external cloud infrastructure. Do **not** blindly retry uncertain paid provider requests. Do **not** claim
exactly-once provider execution.

---

## OD-14 Modular AI provider packaging (distribution)

**Question.** How are AI providers distributed and discovered?

**Owner confirmation (2026-12-03).** Providers use **customer-owned API keys** and ship as **independently installable
NuGet packages**. Customers install only the providers they need. Content Studio **discovers** installed providers via
documented DI/composer registration and shows configuration only for those packages. Core intelligence/SEO works with
**zero** AI provider packages. Abstraction is `UMBFY.Umbraco.ContentStudio.AI.Abstractions` (family contract, **not**
Shared). See [ADR-0027](../../architecture/adr/0027-content-studio-modular-ai-providers.md) and
[M3-AI-PROVIDERS.md](M3-AI-PROVIDERS.md).

**Accepted (distribution model only).** Does **not** accept OD-01…OD-13, credential storage implementation (OD-04),
consent text (OD-05), first-wave package set (OD-03), or authorise production adapters.

**Status: Accepted (distribution model only)** — 2026-12-03.

## OD-15 Sign in with ChatGPT distribution architecture (BYOAI)

**Question.** Under **Bring Your Own AI**, how may Content Studio offer official Sign in with ChatGPT / ChatGPT plan
usage on independently hosted customer Umbraco sites — without UMBFY funding AI consumption, without embedding OAuth
client secrets, and without misusing OpenAI’s open-source registration flow?

**Recommended.**

1. **BYOAI:** UMBFY does not purchase, provide, resell or share AI subscriptions or API credits. Each customer uses
   their own OpenAI API key or ChatGPT plan allowance. Content Studio licensing is independent of AI consumption.
2. Treat operational SIWC as **blocked** until OpenAI commercial partner eligibility and a registered client exist for
   UMBFY Content Studio (verify distribution rules for multi-install NuGet hosts).
3. **Do not** use OSS dynamic client registration for commercial NuGet installs.
4. Keep **customer-owned API-key** authentication fully supported (with or without SIWC).
5. Prefer **direct** authentication between the customer-hosted Umbraco installation and OpenAI whenever officially
   supported (customer-host callback / OpenAI-approved multi-install redirect pattern; tokens DP-stored on that
   install; inference install → OpenAI).
6. Design an **optional** UMBFY OAuth **callback broker** only if OpenAI’s written commercial rules make a central
   registered redirect **technically required**. The broker must not fund inference, must not hold a shared customer
   subscription, must not be mandatory for API-key customers, and needs a follow-up ADR before implementation.
7. Accept draft [ADR-0028](../../architecture/adr/0028-content-studio-siwc-distribution.md) when choosing a path.
8. This clarification is **not** OpenAI partner approval and **not** approval of a mandatory centralized service.

**Alternatives.** (a) Defer SIWC UX / API key only until eligibility (D — default). (b) Per-customer OAuth apps.
(c) Mandatory broker without proving necessity (**rejected** by BYOAI clarification). (d) Abuse OSS SIWC for commercial
sites (**rejected**). (e) Shared UMBFY ChatGPT/API subscription (**rejected**).

**Consequences.** PRs C–E cannot advertise ChatGPT login until this is Accepted and OpenAI eligibility is confirmed.
PR B may proceed only with explicit owner allowance for unadvertised OAuth contracts.

**Risks.** Direct multi-install redirects may be disallowed by OpenAI (then broker fallback). Deferral delays ChatGPT
account mode but preserves BYOAI integrity.

**Status: Accepted — 2026-12-05** via the owner M3.8B brief (`harikrishna43`). BYOAI; prefer direct install↔OpenAI;
optional broker only if OpenAI confirms necessity and a separate ADR is approved; no shared UMBFY AI subscription;
API-key retained; provider-independent OAuth foundation authorised before commercial SIWC eligibility. **Does not**
grant OpenAI commercial approval or operational ChatGPT login UI.

## OD-16 SIWC connection tenancy and background execution

**Question.** Who may use a ChatGPT-plan (or API-key) connection across users and installations, and may OD-13 workers
run unattended jobs against a ChatGPT-plan connection?

**Recommended.**

1. ChatGPT account connections are **personal by default**: bound to the authorizing Umbraco user key + installation.
2. Credentials and account ownership stay isolated by **installation** and **authorized user**. Support many independent
   customer accounts/installations; never a shared UMBFY-backed pool.
3. Other editors must not list, resolve, refresh or consume another user’s ChatGPT-plan credential.
4. Organization-scoped sharing only when OpenAI permits it **and** explicit workspace/admin authorization exists
   (Business admin “Use ChatGPT plan” style controls are provider-side; Content Studio still needs its own grant).
5. Unattended / scheduled / bulk generation for ChatGPT-plan connections stays **disabled** until OpenAI documents
   permission **and** the owner accepts an amendment. Interactive, user-triggered generation is the default.
6. Refresh-token presence is **not** authorization for autonomous work.
7. Never silently fall back between ChatGPT plan usage and API-key billing modes; any billing-mode change requires
   explicit user authorization.

**Alternatives.** (a) Site-admin shared ChatGPT connection (rejected without provider+owner approval). (b) Full OD-13
parity with API keys immediately (rejected until provider confirms). (c) Cross-install credential reuse (**rejected**).

**Consequences.** Schema/API changes for owner principal on connections; worker policy checks; UI status for
reauthorization and usage limits.

**Risks.** Stricter than today’s API-key site connections — intentional for subscription-abuse prevention under BYOAI.

**Status: Accepted — 2026-12-05** via the owner M3.8B brief (`harikrishna43`). Personal-by-default ChatGPT
connections isolated by installation and authorized user; user-initiated generation only where officially authorized;
unattended/scheduled subscription-backed inference remains disabled until separately permitted. **Does not** grant
OpenAI commercial approval.

## OD-17 Business and brand profile domain

**Question.** How should Content Studio persist company facts, brand voice and website knowledge so generation can
become business-aware without a free-text prompt dump, a UMBFY-hosted knowledge cloud, or Starter Kit coupling?

**Recommended.**

1. Package-owned **structured** `BusinessDocument` and `BrandDocument` JSON with explicit schema versions.
2. **Multiple profiles** per installation; **at most one active assignment** per website root.
3. **Culture overrides** as partial documents that inherit missing fields from the profile baseline.
4. Optimistic **revision** concurrency and append-only **audit** on every mutation.
5. Knowledge-source rows track provenance (id, culture, source revision, extraction time); extraction and AI discovery
   land in later M3.9 PRs. No silent auto-update of approved profiles from AI suggestions.
6. Accept [ADR-0029](../../architecture/adr/0029-content-studio-business-brand-intelligence.md).

**Alternatives.** (a) Single free-text company brief (**rejected**). (b) Hardcode Starter Kit aliases (**rejected**).
(c) Mandatory vector/cloud knowledge service (**rejected** for M3.9). (d) Promote Shared contract immediately
(**deferred** until a second consumer exists).

**Consequences.** Schema generation 9; M3.9.1 CRUD/assignment APIs; later PRs consume the same tables.

**Status: Accepted — 2026-12-05** via the owner M3.9 Business & Brand Intelligence brief (`harikrishna43`).

## OD-18 Business intelligence permissions

**Question.** Which granular permissions gate business-profile, brand, knowledge, discovery and suggestion-review
actions?

**Recommended.** Follow OD-08: named Content Studio policy constants for

1. View business profiles  
2. Manage business profiles (including site assignment and culture overrides)  
3. Manage brand guidelines  
4. Manage knowledge sources  
5. Run business discovery  
6. Review and approve suggestions  

Initial bindings: view/review → Content section; manage/discovery → Settings section; always layered with native
Browse (and Update where later discovery/generation requires it) on named site roots. Distinct constant names so a
later release can bind granular Umbraco permissions without touching controllers.

**Alternatives.** (a) Reuse only `Read` / `ManageMappings` (**rejected** — wrong product surface). (b) Invent a new
Umbraco section (**deferred**).

**Consequences.** `ContentStudioAuthorizationPolicies` grows; security tests assert every BI controller declares a
named policy from `All`.

**Status: Accepted — 2026-12-05** via the owner M3.9 Business & Brand Intelligence brief (`harikrishna43`).

## OD-19 Extracted knowledge retention

**Question.** How long should Content Studio retain deterministically extracted website knowledge items and extraction
jobs, and what bounds prevent unbounded growth?

**Recommended (four separate concerns — do not collapse into one silent policy).**

| Concern | Recommended default | Config |
| --- | --- | --- |
| **Current knowledge** (latest items for a live source) | Retain until superseded, source delete, or item retention expiry | `ItemRetentionDays` (default 90) |
| **Superseded knowledge** | Removed immediately on successful re-extract (`ReplaceSourceItems`) | n/a (transactional replace) |
| **Terminal jobs** (Completed/Failed/Cancelled) | Purge after 90 days | `JobRetentionDays` (default 90) |
| **Audit** (business audit rows for knowledge actions) | Follow existing business-audit retention; not swept by knowledge worker | separate OD / deployment |

1. **Immediate access invalidation:** deleting a knowledge source (or delete-items API) **immediately** removes that
   source's extracted items — retention never delays operator-initiated purge. Revoked Browse / archived profile /
   reassigned website must fail closed on read and on background extract (no stale authorization from registration).
2. **Hard bounds:** enforce `MaxKnowledgeItemsPerSource` (500), `MaxKnowledgeExtractedTextLength` (20_000),
   `MaxExtractionDescendants` (200), block nesting/item caps. Truncate rather than fail the whole source when caps bind.
3. Active (Queued/Running) jobs are **never** swept by retention.
4. Extracted text is **never logged**; failure codes are controlled (never raw exception messages that may contain
   property values).
5. **Do not silently finalize** this policy as Accepted: ship configurable sweeps and document Proposed status until
   the owner accepts OD-19.

**Alternatives.** (a) Indefinite retention (**rejected** — unbounded growth). (b) Immediate delete after generation
context use (**deferred** until M3.9.5). (c) Per-site retention overrides (**deferred**).

**Consequences.** Schema generation 10; worker sweeps terminal jobs and expired items under separate knobs; operators
must re-extract after purge if knowledge is still needed.

**Status: Proposed** — recommended defaults and separate knobs ship in M3.9.3; owner acceptance still required before
treating the 90-day windows as binding product policy.

---

## OD-20 Consent for page text

**Question.** Translation sends every text of a page to the AI provider. Policy v1 covers mapped fields, briefs, guidance,
media names and business knowledge, but not the rest of a page. May the policy get a category for it?

**Recommended.** Yes: policy v2 ([proposed wording](CONSENT-POLICY-v2.md)) adds `page-text`, "All text of a page that an
editor chooses to translate". Without it a translation job sends nothing and fails with an explanation.

**Alternatives.** (a) Translate mapped fields only: needs no new policy, but leaves out all block text. (b) Reword an
existing category: silently widens what administrators already agreed to.

**Consequences.** Every existing consent stops applying until an administrator gives it again, for all AI features.

**Status: Accepted** when the owner merges policy v3 (OD-22), which includes this category.

---

## OD-21 AI models for each kind of work, and what continues at a limit

**Question.** May a job go on with another model or service when the credit or limit of the first one is used up?

**Decision.** Yes, but only with models that an administrator listed for that kind of work on that website, and only over
connections with consent. The person who starts the job sees the names first, and the job shows afterwards what was used.
Nothing is listed by default. Details: [ADR-0031](../../architecture/adr/0031-content-studio-ai-routing-and-fallback.md).

**Status: Accepted** — 2026-12-24 (owner request).

---

## OD-22 Plain words in the consent text

**Question.** "Content Studio semantic guidance text" does not tell an administrator what is sent. May the policy say it plainly?

**Decision.** Yes: [policy v3](CONSENT-POLICY-v3.md) calls it "Help texts, notes and other guidance about your fields and
blocks". It also says that the names of page types, blocks and fields go with every request that needs them. They always did,
but the policy did not say so. What Content Studio sends does not change.

**Consequences.** Administrators give consent once more for each AI connection. v2 was never released, so a released version
goes from v1 to v3 and asks only once.

**Status: Accepted** when the owner merges the change — requested by the owner on 2026-12-24.

---

## Decisions this record deliberately does not make

Release timing; pricing; any merge, tag, publication or deployment; which customer pilots M3; OpenAI partner approval;
acceptance of production risk beyond the OD-14 distribution facts above; OD-02 licence feature keys for BI; Shared
promotion of the business-profile contract. Those remain owner actions outside documentation PRs.
