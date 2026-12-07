# ADR-0019: Property Rules is a standalone conditional-behaviour engine built on Umbraco property guards

- Status: Accepted
- Date: 2026-12-06
- Supersedes: none
- Related: ADR-0002 (dependency boundaries), ADR-0003 (both Umbraco channels)

## Context

`UMBFY.Umbraco.PropertyRules` gives administrators a no-code conditional engine for
Document Type and Element Type properties: show/hide, enable/disable/read-only and
conditional-mandatory validation driven by the values of other properties.

Two constraints shape the design and both conflict with existing repo convention:

1. **It must be a completely free, standalone community package.** No Hub, no Shared,
   no licensing, no activation, no telemetry, no external service, no other UMBFY
   package — directly or transitively. Every other extension in this monorepo
   `ProjectReference`s both `UMBFY.Umbraco.Shared` and `UMBFY.Umbraco.Hub`, so
   installing any of them installs the Hub. Property Rules must not.
2. **It must feel native.** Property editors are not replaced or wrapped; the engine
   drives Umbraco's own property guard and validation primitives.

## Decision

### D1. No Shared, no Hub — self-contained package

The project references only `Umbraco.Cms.Core`, `Umbraco.Cms.Infrastructure`,
`Umbraco.Cms.Web.Common` and `Umbraco.Cms.Api.Management`. Helpers normally taken
from Shared (`Ensure`, options plumbing, diagnostics) are reimplemented internally
and kept `internal` so they never become public surface. `AddUmbfyPackage`,
`IUmbfyLicenseContext` and the Hub registry are deliberately not used.

Consequence: Property Rules does not appear in the Hub's package list, and does not
get the Hub's portal sync, licence cache or update checks. That is the intended
trade-off for a package that must install with zero account.

A new architecture test (`PropertyRules_MustNotReferenceAnyUmbfyAssembly`) asserts the
compiled assembly references no `UMBFY.*` assembly at all, so a future change that
reaches for Shared or Hub fails CI rather than silently shipping a dependency.

### D2. Runtime uses the native property guard managers, not the DOM

Verified against `@umbraco-cms/backoffice` 17.6.2 (the Umbraco 17 LTS floor; the
package's dependency range stays `[17.0.0,19.0.0)` per ADR-0003):

| Capability | Native API | Where |
| --- | --- | --- |
| Hide a property | `propertyViewGuard.addRule({ permitted: false, propertyType, variantId, datasetVariantId })` | `UmbVariantPropertyGuardManager` |
| Make read-only / disabled | `propertyWriteGuard.addRule(...)` | same |
| Observe a source value | the owner's `values` observable; `propertyValueByAlias(alias, variantId)` for a single property | `UmbElementPropertyDataOwner` |
| Conditional required message | `validation.messages.addMessage(type, path, body, key)` / `removeMessageByKey` | `UmbValidationMessagesManager` |
| Hook code into a workspace | `type: 'workspaceContext'` manifest + `Umb.Condition.WorkspaceAlias` | `ManifestWorkspaceContext` |
| Property value JSON path | `UmbDataPathPropertyValueQuery({ alias, culture, segment })` | `@umbraco-cms/backoffice/validation` |

**We only ever deny, and we only ever remove our own denials.** Reading
`UmbVariantPropertyGuardManager.#resolvePermission` settles the semantics: a matching
rule with `permitted: false` wins outright, otherwise a matching `permitted: true`
wins, otherwise the manager's own fallback decides. The fallback is *not* fixed —
`UmbContentDetailWorkspaceBase` and `UmbBlockElementManager` call
`fallbackToPermitted()`, but Umbraco's own document property-value user-permission
workspace context calls `fallbackToNotPermitted()` and then permits individual
properties.

So:

- "Hide" adds a rule with `permitted: false`.
- "Show" **removes our own rule** and never adds `permitted: true`. A permit would
  override a `fallbackToNotPermitted()` set by another extension, which would hand an
  editor a property their user permissions deny. This is a security constraint, not a
  stylistic one.
- Nothing calls `clearRules()`: the managers are shared with Umbraco core and with any
  other package, so our rules carry a `umbfyPropertyRules:` unique and are added and
  removed one at a time.

It follows that the engine *cannot* reveal a property Umbraco itself hides — correct
behaviour, and recorded as a documented limitation.

Rule matching compares `variantId` and `datasetVariantId` **by culture only**; segment
is ignored by the guard manager. A rule with no `propertyType` matches every property,
so we always set it.

### D3. One runtime abstraction for documents and blocks

`UmbElementPropertyDataOwner` is implemented by **both** `UmbContentWorkspaceContext`
(documents, media, members) and `UmbBlockElementManager` (Block List, Block Grid,
nested blocks, block settings). It gives us `structure`, `values`,
`propertyValueByAlias` and `getPropertyValue` from one shape.

One correction to an earlier reading, recorded because the difference matters:
`propertyViewGuard` and `propertyWriteGuard` are **not** declared on
`UmbElementPropertyDataOwner`. That interface declares only `readOnlyGuard`. Each of
the two concrete types declares its own `propertyViewGuard` / `propertyWriteGuard`
pair — `UmbContentWorkspaceContext` adds them to the interface it extends, and
`UmbBlockElementManager` declares them as fields. Both pairs are
`UmbVariantPropertyGuardManager`, so a small local interface (`PropertyRuleDataOwner`)
unifies them structurally, and the runtime controller is still written once. But we
depend on two concrete declarations, not on one published interface, which is the
narrower and more accurate statement of the risk in D-Risks below.

Per-block-instance isolation is a property of the platform rather than of our
bookkeeping. Umbraco instantiates `workspaceContext` extensions once per workspace;
`workspace.element.ts` does so for the document workspace and the block editing modal,
and `inline-list-block`, `block-grid-block-inline` and `inline-single-block` each do so
explicitly against their own host. So two Journey Cards on one page get two runtimes
over two `UmbBlockElementManager` instances and cannot share conditional state.

Culture isolation comes from the `variantId` / `datasetVariantId` on each guard rule
and from the JSON path of each validation message.

**Verified platform limitation.** An inline-edited block inside a Rich Text Editor
(`block-rte-entry-inline.element.ts`) establishes no block workspace context and runs
no `workspaceContext` extensions, so rules are not applied there. Umbraco's own
document property-value user permissions have the same gap. Opening the block in its
editing modal does apply the rules, and the server enforces every conditional
requirement on publish regardless (D7).

### D4. Structured rule data, never executable expressions

Conditions are a typed, nestable `and`/`or`/`not` group over a closed operator
registry. There is no expression language, no scripting, no `eval`, no dynamic C#.
Regular-expression operators run through a bounded matcher (input-length cap and
match timeout) because author-supplied patterns are attacker-controlled input in a
multi-author backoffice.

### D5. Rules are persisted by stable GUID, keyed on content type

Rules live in package-owned tables in the existing Umbraco database
(`umbfyPropertyRules`, `umbfyPropertyRuleTargets`) via `PackageMigrationPlan`, with
dialect-safe SQL so SQL Server and SQLite both work. Persistence identifies content
types and properties by **key (GUID)**, with the alias stored alongside purely as a
human-readable and recovery hint. Renaming a property alias therefore does not break
a rule; deleting a property degrades the rule to a diagnosable "missing reference"
rather than silently changing behaviour, and nothing is auto-deleted.

### D6. Client and server evaluate from one shared fixture corpus

Conditional-mandatory validation that only exists in the browser is not validation.
The same rule spec is evaluated by `RuleEvaluator` (C#) during publish and by
`evaluateRule` (TypeScript) in the editor. Divergence is prevented by a single
corpus of JSON fixtures under `tests/fixtures/` consumed by both the xUnit and
Vitest suites; a fixture either passes in both or CI fails.

### D7. Server-side enforcement sits on publish, not save

`ContentPublishingNotification` is cancelled with a per-property, per-culture,
per-block message when a conditionally-required property is empty. Draft saves are
left alone, matching Umbraco's own behaviour — an editor can always save an
incomplete draft.

Enforcement does not fail open. If rule evaluation itself cannot be completed — a
malformed stored value, a schema that will not load, a defect in the package — the
publish is refused and the editor is told why, in words naming the two settings
that change the outcome. `UMBFY:PropertyRules:OnValidationFailure` chooses between
`Block` (the default) and `Allow`, and `EnforceOnPublish` turns enforcement off
altogether. Logging a fault and publishing anyway, which is what the handler did
first, turns any defect here into silently unenforced requirements with nobody
told; a refused publish is visible and recoverable, and the draft is still saved.

Values are read per property, at that property's own variance. Umbraco keeps an
invariant property's value under no culture, so asking for it by culture returns
null; a validator that asks for the publishing culture regardless reads every
invariant property — block editors among them — as empty and skips it.

Hiding and disabling are **editing affordances, not authorization**. The package
makes no claim that a hidden property is protected; the Management API enforces
backoffice authorization on the server, but a hidden property remains writable
through the Content API by design.

## Consequences

- Property Rules installs with `dotnet add package UMBFY.Umbraco.PropertyRules` and
  needs no account, key or configuration.
- It is the first package in this monorepo with no UMBFY dependency, so it also
  serves as the reference shape for future free community packages.
- Any Umbraco release that changes the guard managers or
  `UmbElementPropertyDataOwner` is a breaking change for the runtime. The
  compatibility matrix in `docs/packages/PropertyRules/COMPATIBILITY.md` records the
  versions actually verified, not the versions the range permits.
