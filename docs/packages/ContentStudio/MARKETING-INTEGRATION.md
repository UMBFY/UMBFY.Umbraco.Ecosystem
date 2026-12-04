# ContentStudio and UMBFY.Marketing: optional integration boundary (proposed)

> **Status: Proposed, owner-gated.** Boundary design only. [ADR-0018](../../architecture/adr/0018-content-generation-schema-driven-byok.md)
> is still **Proposed**. No Marketing code, contract, connector or credential handling is created or implied by this
> document, and no live social connector is part of M3 readiness. `UMBFY.Marketing` is a *proposed* separate product;
> its form (Umbraco package, platform service or both) is undecided (OD-12 in [OWNER-DECISIONS.md](OWNER-DECISIONS.md)).
> See also [M3-ARCHITECTURE.md](M3-ARCHITECTURE.md).

## 1. Purpose and position

Content Studio helps teams create, improve and review **website content** inside Umbraco. A possible sibling product,
UMBFY.Marketing, would help teams plan and publish **campaigns across channels**: brand profiles, campaigns,
LinkedIn and Instagram posts, graphics, a calendar, approvals, scheduled publishing and analytics.

Both involve generation, approval and audit, so they look similar and tempt shared code. They differ in ways that
matter: Content Studio mutates **site content** under **Umbraco permissions** and never publishes; Marketing would
hold **third-party social credentials** and would publish **externally on a schedule**. The boundary exists to keep
those risk profiles separate.

## 2. Hard rules

1. **Content Studio works fully without Marketing.** No Content Studio feature, test or document may require it.
   Absence of Marketing is the default.
2. **No direct package coupling.** Neither product references the other's assemblies. Both follow
   [ADR-0002](../../architecture/adr/0002-dependency-boundaries.md): packages never reference each other; shared
   concepts go through Shared contracts only.
3. **No speculative Shared contracts.** A Shared type is added only when two real consumers exist and in the same
   change that introduces them ([ADR-0018](../../architecture/adr/0018-content-generation-schema-driven-byok.md)
   and Shared's own rule). Nothing in this document justifies adding one now.
4. **No credential sharing by default.** Each product stores only the credentials it needs, protected separately.
   Content Studio AI credentials live in **Content Studio core** ([ADR-0020](../../architecture/adr/0020-content-studio-modular-ai-providers.md));
   Marketing must not reference `ContentStudio.AI.*` packages or that store. A future portable Abstractions-like contract
   in Shared is only considered when two consumers exist (ADR-0019 §1) — not in M3.
5. **No bypass of local content permissions.** Marketing never writes Umbraco content with its own authority.
6. **No live social connectors in readiness.** No LinkedIn or Instagram OAuth, tokens, API calls or scheduled
   publishing are built, stubbed or tested against real accounts in this PR or in M3.
7. **Separate state machines.** Content Studio's job/proposal states and any Marketing approval states are
   independent. Neither is overloaded to carry the other's meaning.

## 3. Capability map and who owns what

| Concern | Content Studio (M3 and later) | UMBFY.Marketing (proposed) |
| --- | --- | --- |
| Source of truth for | Site content, schema, semantic mappings, proposals, apply/revert audit | Brand profiles, campaigns, channel posts, calendar, approvals, channel analytics |
| Generation | Text/SEO proposals for site fields (M3); Block Grid (M4); media (M5) | Channel copy and graphics for campaigns |
| Approval | Per-item review, **draft save only** | Post approval before scheduling |
| Publishing | **Never**; native Umbraco only | Scheduled publish to external channels |
| Credentials | Model provider credentials (BYOK) | Social channel tokens; possibly its own model credentials |
| Analytics | Opt-in search insights (M6), aggregate per page | Channel engagement analytics |
| Permissions model | Umbraco content permissions plus Content Studio policies | Its own, plus platform roles if hosted |

## 4. Reusing a campaign brief without duplicating credentials or bypassing permissions

The useful overlap is the **brief**: a campaign says what is being promoted, to whom, with what tone and call to
action, and the website content for it should say the same thing. The integration design is a **data handoff, not a
code dependency**.

### 4.1 The brief as a portable document

A **campaign brief** is a schema-versioned JSON document that contains only descriptive intent:

- campaign id (opaque), title, objective, audience, key messages, tone/brand-voice references, mandatory phrases and
  prohibited claims, call-to-action intent and target page **reference**, dates;
- **no** credentials, tokens, endpoints, channel account identifiers or analytics identities;
- a schema version and a stable source marker (`source: marketing`), so a receiver can ignore unknown versions.

The brief schema is a **data format owned by documentation**, not a Shared assembly type, until two consumers exist.
Two coupled products can agree on a documented JSON shape without sharing a binary.

### 4.2 Flow (user-initiated, local permissions)

```mermaid
sequenceDiagram
  participant M as Marketing (separate product)
  participant U as Authorised editor
  participant C as Content Studio
  participant X as Umbraco content services
  M-->>U: export campaign brief (JSON file or copy)
  U->>C: import brief into the Create & Improve brief (preview)
  C->>C: validate schema version, strip unknown fields, size cap, treat as untrusted
  C->>C: generate proposal with the customer's own provider (M3 flow)
  U->>C: review and accept items
  C->>X: save draft under the editor's Umbraco permissions
```

Properties of this flow:

- **The editor is the bridge.** Import is a user action in the Content Studio UI. There is no background service
  pushing briefs into Content Studio and no Marketing process with write access to content.
- **Local permissions decide.** Content Studio applies its normal checks: policy, native update permission on the
  target node, start-node scope, culture. The brief grants nothing; it is untrusted input like any other content, so
  instructions inside it carry no authority.
- **Content Studio's provider credentials are never given to Marketing, and vice versa.** The brief contains none.
  Each product resolves its own credentials from its own protected store.
- **Provenance only:** the proposal may record `brief source = marketing, campaign id` as a text label for audit. It
  stores no Marketing credentials or URLs it could call.
- A campaign that needs a website landing page uses the **normal** proposal path above. Marketing never creates or
  edits the page.

### 4.3 What about one model key for both products?

A customer reasonably does not want to enter the same model key twice. Two points:

- Data Protection payloads are scoped by purpose, so one package **cannot** decrypt another's credentials by design.
  That isolation is a security feature (blast radius, separate consent) and should not be bypassed.
- A single shared provider-connection capability would need a **broker contract in Shared**, with per-consumer
  consent and per-consumer limits. That is a real design, and it is **explicitly deferred**: it requires two actual
  consumers, an owner decision on credential isolation, and the Shared release order. Until then, the supported
  answer is: configure each product separately, or let Marketing use no model at all.

This is recorded as an option and a risk in OD-12 rather than designed here.

### 4.4 The reverse direction

Content Studio does not push anything to Marketing. If, later, Marketing wanted "this page was updated" events, the
safe shape is a documented, signed, minimal webhook or an exported summary with no content values, designed with its
own security review. Not in scope.

## 5. Areas of overlap that need an explicit position

| Area | Position |
| --- | --- |
| **Graphics and image generation** | Content Studio's media work is M5 and gated by provenance, rights and consent. Marketing's graphics are Marketing's concern. Neither depends on the other. Any shared "asset provenance" model is a later Shared candidate only with two consumers |
| **Calendar and scheduled publish** | Marketing schedules **external posts**. Umbraco's native scheduled publishing handles **pages**. Content Studio **never** schedules or publishes. A campaign calendar showing both is a Marketing UI concern reading each system's own data through its own authorised API |
| **Approvals** | Distinct: a Marketing post approval is not a Content Studio proposal decision. Using one to imply the other would blur accountability and is rejected |
| **Analytics** | Marketing channel analytics and Content Studio's M6 search insights are different data with different consent and retention. They may be **displayed together** by a UI but are not merged in storage |
| **Brand voice / brand profile** | Content Studio has a site-level brand voice text (M3). Marketing would have richer brand profiles. A brand profile **may** be exported as text the editor pastes into brand voice; there is no automatic sync |
| **Instagram data** | Starter Kit has an Instagram feed integration with its own credentials and snapshot model under [ADR-0015](../../architecture/adr/0015-render-path-no-external-calls.md). It is **not** a source of credentials, data or code for either Content Studio or Marketing |
| **Hosting** | Marketing needs always-on scheduling and OAuth token refresh, which suggests a platform service rather than something running inside a customer's Umbraco process. That is a Marketing architecture decision, not a Content Studio dependency |

## 6. Security and compliance posture

- A campaign brief is imported as **untrusted content**: size-limited, schema-validated, unknown fields dropped,
  never executed, and passed to the model only in labelled data segments (see
  [M3-ARCHITECTURE.md](M3-ARCHITECTURE.md) section 4.3).
- Imported briefs are subject to the same transmission consent as any other text sent to the provider.
- Marketing's social credentials, if ever stored, carry their own protection and permission model and are **out of
  Content Studio's threat model entirely**: Content Studio never holds, requests or proxies them.
- Neither product exposes an API that returns the other's credentials, and no shared secret store is introduced.
- Licensing: Marketing capabilities, if any, are separate feature keys under ADR-0009; Content Studio features are not
  unlocked by owning Marketing, or vice versa, unless the owner explicitly bundles them (OD-02).

## 7. Explicitly not in scope for the readiness PR (and for M3)

- Any `UMBFY.Marketing` package, project, solution entry, contract, DTO or test.
- Any Shared contract for campaigns, briefs, provider connections or assets.
- Any LinkedIn, Instagram or other social connector, OAuth flow, token store or scheduled publisher.
- Any automatic transfer of content between the products.
- Marketing graphics or analytics.
- Backlog item **MA-001** is a *foundation proposal* for the Marketing product and is `Needs decision`
  ([M3-BACKLOG.md](M3-BACKLOG.md)); it does not start until the owner approves the Marketing boundary.

## 8. Open questions for the owner

1. Is UMBFY.Marketing a separate Umbraco package family, a platform service, or both?
2. Does the owner want the brief handoff by **file import/export** (recommended, no coupling), or a documented API?
3. Is a future shared provider-connection broker acceptable, given the isolation trade-off in section 4.3?
4. Are Content Studio and Marketing licensed independently or bundled?
5. Which approval authority governs a landing page generated from a campaign: Umbraco's normal editor workflow
   (recommended) or Marketing's?
