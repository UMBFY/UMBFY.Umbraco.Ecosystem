# ContentStudio M3: persistent semantic mapping

> **Amended 2026-12-24 (OD-09):** where this document says that generation needs an explicit mapping, one clear automatic
> match is now enough, and a mapping made on a composition counts for the types that use it. See
> [OWNER-DECISIONS.md](OWNER-DECISIONS.md), OD-09.

> **Status: Design Accepted for OD-09 (2026-12-04).** This document remains the design reference. Mapping persistence
> implementation is milestone work (M3.1 / write-capable generation gates), not this file.
> [ADR-0018](../../architecture/adr/0018-content-generation-schema-driven-byok.md) is **Accepted** with ADR-0026.
> Decisions: [OWNER-DECISIONS.md](OWNER-DECISIONS.md) (OD-09 Accepted). Part of the
> [M3 architecture](M3-ARCHITECTURE.md).

## 1. Why this exists

Both the health rules (M2) and generation (M3) must know **which property on this site's content types plays which
editorial role**: which field is the page heading, which is the SEO description, which text is the CTA label. Umbraco
does not know this; aliases are arbitrary (`seoDescription`, `metaDesc`, `pageSummary`, `introText`).

Today `SemanticPropertyResolver` offers two sources:

- `explicit`: a map passed to its constructor. **In-memory only**; nothing populates it in production, so every
  mapping is effectively `suggested` or `unmapped`.
- `suggested`: alias and editor-kind heuristics (`seoTitle`, `metaDescription`, `bodyText`, ...).

That is acceptable for read-only scoring, where an unmapped role degrades to "not assessed". It is **not** acceptable
for generation, where a wrong guess means writing a model's text into the wrong field. M3 therefore needs mappings
that are site-owned, persisted, reviewable, auditable and tied to the schema they were made against.

## 2. Roles

A semantic role is a stable, package-defined identifier describing editorial intent, not a property alias. Roles are
**append-only** (the same rule ADR-0009 applies to licence feature keys): ids are never reused or repurposed.

| Role id | Intent | Typical primitive | Exists in code today | Used by |
| --- | --- | --- | --- | --- |
| `pageHeading` | Primary heading / H1 of the page | short text | Yes | Health, generation |
| `supportingHeading` | Subheading / standfirst under the heading | short or long text | No (new) | Generation |
| `mainContent` | Principal body copy | rich text / long text (Block Grid is M4) | Yes | Health, generation |
| `seoTitle` | Title used for search and browser tab | short text | Yes | Health, generation |
| `seoDescription` | Meta description | long text | Yes | Health, generation |
| `canonicalUrl` | Canonical URL override | short text / URL | Yes | Health (read only) |
| `robots` (indexability) | Whether the page may be indexed | boolean / dropdown / text | Yes | Health (read only) |
| `socialTitle` | Share/Open Graph title | short text | Yes | Health (not yet assessed), generation |
| `socialDescription` | Share/Open Graph description | long text | Yes | Health (not yet assessed), generation |
| `socialImage` | Share/Open Graph image | media picker | Yes | Health; image writes are out of M3 |
| `imageAltText` | Alternative text for an image | short text | Yes | Health; alt-text proposals are M5 |
| `ctaText` | Call-to-action label | short text | No (new) | Generation (M4 consumer, mappable in M3) |
| `ctaDestination` | Call-to-action target | link / content picker | No (new) | Read only; **never generated** (a CTA target is never invented) |
| `componentPurpose` | Free-text statement of what a component/element type is for | guidance only | No (new) | Prompt guidance for M4 |

Notes:

- `robots` is named **indexability** in the product brief; the stable id stays `robots` because it exists in code and
  tests. The display label may say "Indexability".
- `canonicalUrl`, `robots`, `ctaDestination` and `socialImage` are mappable so health rules can read them, but M3
  generation does **not write** to them. Writing links, canonical URLs and indexability is outside the M3 text
  primitive set and is high-risk (an invented canonical or a `noindex` is a site-damaging change).
- `ctaText`, `ctaDestination` and `componentPurpose` are defined now because mappings are persisted state and
  adding roles later is cheap, but the consumer is Block Grid (M4). Persisting them in M3 is optional and can be
  deferred without changing the model.
- `componentPurpose` is not a property mapping. It is guidance text attached to an element or document type (see
  the guidance tier in section 4).

## 3. Scope of a mapping

A mapping is addressed on four axes.

| Axis | Values | Notes |
| --- | --- | --- |
| **Site** | A site root document key, or the installation default | Multi-site installations are common for agencies; the same document type can be used with different conventions on different sites |
| **Type** | Document type, element type, or composition | Addressed by content type **key** (stable) with the alias stored for display. Aliases can be renamed |
| **Culture** | One culture (`en-GB`) or all cultures | Needed only when a site genuinely uses different properties per language; guidance such as tone per language belongs to brand voice, not mapping |
| **Role** | One role id from section 2 | One property per role per scope |

### 3.1 Resolution order

For a role on a document type, on a site, in a culture, the resolver evaluates in this order and stops at the first
hit:

1. Explicit mapping: site + document type + culture
2. Explicit mapping: site + document type + all cultures
3. Explicit mapping: site + a composition the type uses (compositions evaluated in a deterministic order, for example
   by composition key; a conflict between two compositions at the same level is reported as ambiguous, not resolved
   arbitrarily)
4. Explicit mapping: installation default for the type (steps 1–3 repeated with the installation default as the site)
5. Optional package guidance (section 4.3), **only when such a provider exists**
6. Suggested heuristic (existing behaviour)
7. Unmapped

An explicit mapping can also state **"this type intentionally has no property for this role"** (`explicitNone`).
This is different from unmapped: it lets a utility page be assessed as *not applicable* rather than *unknown*, and it
tells generation not to ask for the role. It is the persisted, reviewable form of what the existing utility-page
heuristic does implicitly.

The result type keeps today's confidence vocabulary (`explicit`, `suggested`, `unmapped`) and adds the source of the
hit, so finding evidence can say "explicit, site mapping revision 7, set by an administrator".

## 4. Explicit, suggested and optional profile guidance

Three tiers with different authority. Mixing them is the main way a design like this goes wrong.

### 4.1 Explicit (authoritative, persisted)

- Created and changed only by users holding the mapping-management permission.
- Persisted, versioned (a revision counter per site), audited, exportable.
- The only tier that may authorise a **write-capable** generation. A `suggested` result alone never does
  (recommended default; OD-09).
- Validated on save: the property exists on the type (including via compositions), its editor kind is plausible for
  the role (a text role cannot map to a media picker), and the kind is a supported primitive for the intended use.
  Validation failures are shown, not silently corrected.

### 4.2 Suggested (computed, never persisted as truth)

- Produced by heuristics over alias and editor kind, exactly as today. Shown to administrators as a **suggestion with
  its reason and confidence**.
- An administrator can **promote** a suggestion to explicit. Promotion creates an explicit row with
  `source = promotedSuggestion`, so audit shows it began as a heuristic.
- Health scoring may continue to read suggested mappings and says so in the evidence (no behaviour change from M2).
- Suggestions are recomputed from the live schema, so they never go stale in storage.

### 4.3 Optional profile guidance (from packages, only when justified)

ADR-0018 records an optional Shared contract, `IUmbfyContentProfileProvider`, by which a package (Starter Kit being
the intended first) publishes authoring guidance about its own types: what a type is for, what a property should say,
when to use a variant.

- **Not added speculatively.** ADR-0018 says the contract lands in Shared in the same change that introduces the
  consuming package, and Shared's own rule requires two or more consumers. The two statements can be read
  differently (does "consumer" mean the package that *reads* the contract, or the packages that *use* it?). This is
  recorded as an owner question in OD-09 so that the Shared release order (Shared → Hub → packages) is planned once,
  not discovered mid-implementation.
- **Until it is decided, nothing in Content Studio depends on it.** Mapping works with tiers 4.1 and 4.2 alone. The
  generator "works without any provider; a provider only makes its own types generate better", per the ADR.
- **No Starter Kit hardcoding.** Content Studio contains no Starter Kit aliases, document type names or
  conventions. If Starter Kit guidance is wanted before the contract exists, the zero-coupling route is a documented,
  versioned **mapping export** (JSON, section 7) that a customer imports; it is data owned by the customer, not code
  shared between packages.
- If a provider exists, its guidance sits **below** explicit mappings in the resolution order and **above** heuristics.
  It can supply a mapping and purpose text, never override a site-owner decision. Contradictions are surfaced.

### 4.4 Guidance beyond the property (also persisted, same scopes)

For a type or role, an administrator may attach plain-text guidance used in prompts:

- **Purpose** of a document or element type (feeds `componentPurpose`).
- **Role guidance**: what a good value looks like for this site (for example "SEO description: lead with the
  outcome, no superlatives").
- **Tighter constraints**: a maximum length lower than Umbraco's; never a looser one.

Guidance is customer-authored text. It is sent to the provider as part of the request, so it is covered by
transmission consent ([M3-PROVIDERS-BYOK.md](M3-PROVIDERS-BYOK.md)) and must not be treated as secret storage.

## 5. Schema-change detection

A mapping is only trustworthy while the schema it was made against still holds. Umbraco developers rename aliases,
change editors and swap data types routinely, usually without telling anyone who configured a mapping.

### 5.1 Binding fingerprint

Each explicit mapping stores a **binding fingerprint**: a hash over exactly what the mapping depends on, not the whole
schema:

- content type key and alias;
- property type key, alias, editor alias, data type key;
- the data type's update stamp (or a hash of the relevant configuration where available);
- the resolved editor kind (`PropertyEditorKind`).

The existing `SchemaFingerprint` is a whole-schema hash that includes every type's `UpdateDate`; it changes whenever
anything is saved. It remains the cheap "something changed" signal and the cache key. The binding fingerprint is
narrower, so an unrelated content type edit does not invalidate mappings.

### 5.2 Mapping status

| Status | Meaning | Effect on generation | Effect on health |
| --- | --- | --- | --- |
| `Valid` | Binding fingerprint matches the live schema | Eligible | Used as `explicit` |
| `NeedsReview` | Property still resolves but its editor, data type or configuration changed | **Refused** until an administrator re-confirms | Used, with a visible "mapping needs review" note |
| `Broken` | Type or property no longer exists (or kind is now unsupported) | Refused | Reported as `unknown`, never `fail` |
| `Ambiguous` | Two composition-level mappings conflict | Refused | `unknown` |

Re-confirming a `NeedsReview` mapping stores the new fingerprint and increments the revision. It requires the
management permission, so a developer's schema change cannot silently authorise writes to a changed field.

### 5.3 When detection runs

- **Correctness never depends on a notification.** Status is evaluated **lazily on read and at generation time** by
  comparing stored and live fingerprints, using a short in-process cache keyed by the whole-schema fingerprint.
  This is deliberately robust on multi-node, where a content type saved on one node is seen by another node only
  after Umbraco's distributed cache refresh.
- Optionally, content type and data type saved/deleted notifications can pre-warm or persist the status as an
  optimisation. They are a convenience, never the authority.
- A proposal records the **mapping revision** and the binding fingerprints of the properties it targets. Apply
  re-checks them (see [M3-JOBS-PROPOSALS.md](M3-JOBS-PROPOSALS.md)); a drift between review and apply makes the
  proposal `Stale`.
- Drift is surfaced to administrators as a count and list in Settings, and as a note in the document workspace when
  the user lacks permission to fix it.

## 6. Storage options

### 6.1 Options

| Option | Description |
| --- | --- |
| **A. Package-owned tables** | Tables created and versioned by the package's own migration plan, accessed only through package repositories |
| B. Content nodes | A settings doc type and nodes in the content or settings tree holding mapping data as properties |
| C. Configuration (`appsettings` / options) | Mappings in deployment configuration |
| D. Key/value store | Umbraco's key-value table with a serialised blob |

### 6.2 Comparison

| Concern | A. Package tables | B. Content nodes | C. Configuration | D. Key/value |
| --- | --- | --- | --- | --- |
| **Permissions** | Our own policies (read vs manage), plus native checks on the *target* content; node permissions are irrelevant | Inherits node permissions: any editor with node access can alter mappings; Content Guard-style workflows or unpublish/delete can change behaviour; permission model does not distinguish "may map" from "may edit content" | Deployment access only; no in-product management | Whole-blob; no granular permission or audit |
| **Migrations lifecycle** | Package migration plan, ordered, idempotent on SQLite and SQL Server, state recorded by Umbraco; additive evolution | Needs document types created and kept compatible; customers can edit those types; ADR-0011 style additive-schema discipline would have to be re-imagined for a *settings* schema; upgrades fight user changes | None; but schema changes are file edits | None, but no relational integrity, no per-row concurrency |
| **Concurrency & audit** | Row-level revision, conditional updates, explicit audit rows | Umbraco content versioning; audit is "document saved", not "role X now maps to Y" | None | Last write wins |
| **Multi-node** | Shared database; correct by construction | Shared database and cache refresh; cache lag | Per node files; drift risk between nodes | Shared database |
| **Environment promotion** | Does not travel with content sync tools; needs explicit export/import | Travels with content sync tools (a benefit, and a risk: staging mappings overwrite production's) | Travels with deployment (a benefit for IaC) | Does not travel |
| **Delivery exposure** | None | Must be excluded from Delivery API and templates; easy to forget | None | None |
| **Uninstall residue** | Tables remain unless purged; documented purge | Orphan doc types and nodes | None | Orphan key |
| **Rendering risk** | None (never read on render path) | Readable on render paths by mistake | None | None |

### 6.3 Recommendation (proposed, not implemented)

**Option A: package-owned tables**, for mappings, guidance, mapping audit, and the jobs/proposals described in
[M3-JOBS-PROPOSALS.md](M3-JOBS-PROPOSALS.md). Reasons:

1. Mapping management is a *different permission* from editing content, and tables let the package express that
   precisely.
2. M3 needs package-owned persistence for jobs, proposals and audit anyway ([ARCHITECTURE.md](ARCHITECTURE.md) section 6
   already proposes `umbfyContentStudio*` tables). One persistence mechanism, one migration plan, one retention
   story.
3. It avoids creating document types in the customer's schema for a feature that is configuration, in keeping with
   the additive-schema posture of ADR-0011.
4. Content nodes make a mapping editable, publishable, deletable and visible to the Delivery API by accident.

Mitigating A's weakness (promotion across environments) with a **versioned JSON export/import** of mappings and
guidance (section 7), which also serves as the portable form of any package-supplied guidance and as backup.
Configuration (C) remains appropriate for **deployment-owned security settings** (egress allowlist, worker toggle),
which should deliberately not be editable from the backoffice (see [M3-PROVIDERS-BYOK.md](M3-PROVIDERS-BYOK.md)).

### 6.4 Illustrative shape (not a contract; names to be finalised in migration design)

`umbfyContentStudioSemanticMapping` (one row per site / type / culture / role):

| Column | Notes |
| --- | --- |
| `Id` (GUID) | Primary key |
| `SiteRootKey` (GUID) | `Guid.Empty` = installation default |
| `ScopeKind` | `DocumentType`, `ElementType`, `Composition` |
| `ContentTypeKey` (GUID), `ContentTypeAlias` | Key is authoritative; alias for display/diagnostics |
| `Culture` (string) | Empty string = all cultures |
| `Role` | Role id |
| `Disposition` | `Property` or `None` (`explicitNone`) |
| `PropertyTypeKey` (GUID, nullable), `PropertyAlias` | Null when `Disposition = None` |
| `Source` | `Explicit`, `PromotedSuggestion`, `Imported` |
| `BindingFingerprint`, `Status` | Section 5 |
| `Revision` (int) | Optimistic concurrency token; incremented on every change |
| `CreatedUtc/By`, `UpdatedUtc/By` | Principal keys, not names |

Portability notes that matter for **both** database providers:

- Use sentinel values (`Guid.Empty`, empty string) instead of `NULL` in uniqueness keys. SQL Server treats `NULL`s
  as equal in a unique index; SQLite treats them as distinct, so a nullable key would enforce uniqueness on one
  provider and not the other.
- Unique index on `(SiteRootKey, ScopeKind, ContentTypeKey, Culture, Role)`.
- Integer `Revision` with `UPDATE ... WHERE Id = @id AND Revision = @expected`, not a SQL Server `rowversion`.
- All timestamps UTC; GUIDs as the repository's existing portable representation.

A separate `umbfyContentStudioSemanticGuidance` table (type/role scope, text, tighter constraint) and a small
`umbfyContentStudioSemanticAudit` table (who changed what, before/after property alias, not content) accompany it.

## 7. Export and import

- **Export** produces a schema-versioned JSON document: roles and property **aliases and content type aliases** (plus
  keys for same-site restore), guidance text, no credentials, no content values, no user identities beyond optional
  display names.
- **Import** is a *preview then apply* operation that maps aliases to the target site's keys, validates every row
  like a manual edit, reports unresolved aliases, and creates rows with `source = Imported` and status computed from
  the live schema. It never auto-confirms `NeedsReview` rows and never changes brand-voice or provider settings.
- Both require the mapping-management permission and are audited.

## 8. Permissions

| Action | Proposed requirement |
| --- | --- |
| View effective mappings and their confidence | Existing Content section read access (as the health view today) |
| Create, change, promote, delete, import, export mappings and guidance | New **manage mappings** policy (administrator by default) |
| Re-confirm a `NeedsReview` mapping | Same as manage |
| Generate using a mapping | The generate policy, plus native update permission on the node, plus mapping `Valid` and explicit |

Default-deny for unknown roles. Exact policy and Umbraco-permission wiring is OD-08.

## 9. Interaction with scoring and existing code

- Health rules continue to read `explicit` and `suggested` mappings. Persisting explicit mappings means more pages
  move from `unknown` to assessed, which **raises coverage** and can change scores. Because the scoring policy is
  provisional ([SCORING-POLICY.md](../../../src/Extensions/ContentStudio/docs/SCORING-POLICY.md)), this is a reason to
  keep the owner approval gate (OD-11) separate from the mapping rollout: mapping can ship without presenting scores
  as production.
- The constructor-injected dictionary in `SemanticPropertyResolver` is replaced by a resolver chain reading the
  repository. The existing `explicit` / `suggested` / `unmapped` result and role ids stay compatible so existing tests
  and findings evidence remain valid.
- Roles that a rule does not yet assess (`robots`, social roles) stay "resolved but not assessed" until a rule is
  added through the normal rule-addition process.

## 10. Explicitly not in scope

- Implementing any of the above, including tables, migrations and endpoints.
- Adding `IUmbfyContentProfileProvider` or any other contract to Shared.
- Any Starter Kit alias, type name or convention in Content Studio code.
- Auto-mapping that writes explicit rows without a human action.
- Mapping Block Grid internals (area and layout selection is M4).

## 11. Open questions for the owner

1. May generation use `suggested` mappings with an explicit per-run confirmation, or only `explicit` (recommended)?
2. Is the installation-default scope needed in v1, or is site-level enough?
3. Is the Shared guidance contract justified by the ADR's "two consumers" rule given Content Studio reads it and
   Starter Kit implements it, or does the owner want a second implementer first?
4. Should mappings be promotable between environments only by export/import (recommended), or via a deployment tool?
