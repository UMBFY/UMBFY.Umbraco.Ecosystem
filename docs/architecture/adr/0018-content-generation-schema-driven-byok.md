# ADR-0018: Content generation is schema-driven, credential-free and proposal-based

- **Status:** Accepted (with the [ADR-0019](0019-content-studio-m3-architecture-amendments.md) amendments) —
  2026-12-04, owner M3.2.2B task brief (OD-01)
- **Date:** 2026-11-20
- **Scope:** Repo (new package), Shared, Starter Kit
- **Amendments:** [ADR-0019](0019-content-studio-m3-architecture-amendments.md) clarifies this ADR for Content Studio
  M3 and is accepted with it. Where the two differ, ADR-0019 governs. Acceptance does not accept OD-02, OD-03 or
  OD-10…OD-13 in [OWNER-DECISIONS.md](../../packages/ContentStudio/OWNER-DECISIONS.md).

## Context

Agencies spend billable hours on content work that is mechanical rather than creative: alt text for a media library,
meta titles and descriptions, filling a second culture from the first, drafting a page from a brief. A package that
does this well is sellable to the whole Umbraco market, not only to Starter Kit customers.

Three forces shape how it must be built.

**Who it serves.** Coupling generation to Starter Kit element types would limit the market to existing customers and
would need a package-to-package reference, which [ADR-0002](0002-dependency-boundaries.md) forbids. The engine has to
work against whatever schema a site already has.

**Who pays for inference.** Reselling model capacity would make UMBFY a data processor for every customer's content,
require metered server-side state that offline licences ([ADR-0009](0009-licensing-signed-offline-licences.md)) cannot
carry, and exclude the buyers most able to pay — public sector and enterprise clients who require content to stay in
their own tenant under their own agreement. The defensible asset is the CMS integration (schema introspection,
property-editor mapping, correct Block Grid writing), not access to a model.

**What a generator may touch.** Model output is untrusted and non-deterministic. It must never reach a published page
without a human accepting it, and it must never run in the render path ([ADR-0015](0015-render-path-no-external-calls.md)).

## Decision

- **Generation reads the site's own schema.** Capability is derived at runtime from Umbraco's content types, element
  types, data types and Block Grid configuration. No package's types are special-cased and no package is referenced.
- **Property editors map to a closed set of generation primitives** (short text, rich text, image slot, link slot,
  enumeration, number, date, composition), each carrying the constraints declared in Umbraco — max length, allowed
  values, allowed types, mandatory. Unknown editors are skipped and reported, never guessed at.
- **Model output is schema-constrained and validated before it can be applied.** A JSON Schema is derived from the
  capability profile and used to constrain output; the result is validated against it. Output that does not validate
  is rejected and retried. A partially valid result is never partially applied.
- **Generation proposes; a person applies.** Every run produces a reviewable proposal that an editor accepts per
  field or per block. Nothing is written to content until accepted, and every applied change is reversible.
- **Credentials belong to the customer.** UMBFY ships the package and never supplies, resells or proxies model
  capacity. Provider credentials are configured on the customer's own installation, protected with Data Protection,
  and are never logged, rendered or returned by a backoffice API (as [ADR-0015](0015-render-path-no-external-calls.md)
  already requires for integration secrets). Architecturally, UMBFY does not operate an inference service that receives
  customer content under this design; legal roles under a given regulation are outside this ADR (see
  [ADR-0019](0019-content-studio-m3-architecture-amendments.md) §2).
- **Providers sit behind an adapter.** Hosted and self-hosted providers are interchangeable; no provider's types leak
  into the engine, and swapping one does not change generation behaviour.
- **Generation never runs in the render path.** It is a backoffice action or a background job, and a site with no
  credentials configured renders exactly as before.
- **Packages describe their own types through Shared.** A package may publish authoring guidance — what a type is
  for, what a property should say, when to use a variant — via an optional Shared contract discovered by DI, in the
  shape of the existing provider contracts:

  ```csharp
  namespace UMBFY.Umbraco.Shared.ContentProfiles;

  /// <summary>Optional authoring guidance a package publishes for its own content and element types.</summary>
  public interface IUmbfyContentProfileProvider
  {
      string PackageId { get; }

      bool HasProfiles { get; }

      Task<UmbfyContentProfileSet> GetProfilesAsync(CancellationToken cancellationToken = default);
  }
  ```

  Profiles address types and properties **by alias** and carry no Umbraco types, so Shared stays free of
  version-specific APIs. The generator works without any provider; a provider only makes its own types generate
  better. Starter Kit implements one; a customer's own code may implement one for bespoke types.
- **The contract lands in Shared only when Shared's two-consumer rule and release order are satisfied.** Shared is
  published and additive-only and requires **two or more consumers** before a type is added. The shape is recorded
  here. Content Studio alone is not a release of the contract; Content Studio (reader) plus Starter Kit (implementer)
  may satisfy the rule when both ship in the same Shared → Hub → packages train
  ([ADR-0019](0019-content-studio-m3-architecture-amendments.md) §1). Until then, Content Studio uses package-owned
  mappings rather than a Shared profile contract.

### Where the code lives

| Concern | Home |
| --- | --- |
| Schema introspection, profile assembly, proposal/apply, provider adapters, backoffice UI | the new package |
| Authoring guidance for Starter Kit types | Starter Kit, via the Shared contract |
| The profile contract and its payload types | Shared |
| Licence feature keys gating which capabilities are unlocked | Licensing, per [ADR-0009](0009-licensing-signed-offline-licences.md) |

Nothing is added to the platform: with no metered inference there is no server-side consumption state to keep.

## Consequences

- The package is sellable to any Umbraco site, and generates best on sites built with UMBFY packages. That is a
  reason to buy more of the ecosystem rather than a barrier to entry.
- Licence feature keys gate **capability**, not consumption, which offline verification can express. Tiers are sets
  of capabilities.
- A new capability is not done until its output is schema-validated and has a proposal view; "it produced text" is
  not a finished feature.
- Provider credentials require a persisted Data Protection key ring. On hosting that defaults to an ephemeral ring
  the credential is lost on recycle, so the package must detect this and say so at setup rather than failing later.
- Cost falls on the customer's own account, so the UI must estimate before a bulk run and report after, and must cap
  or confirm large runs. Cost visibility becomes a feature rather than a support burden.
- Support questions about provider keys, quotas and bills arrive anyway; the package must surface **sanitized**
  provider errors (secret scrubbing and length cap), not raw bodies or prompts
  ([ADR-0019](0019-content-studio-m3-architecture-amendments.md) §3).
- Existing site content fed back into a prompt is untrusted input and must be treated as such.

## Enforced by

- `tests/UMBFY.Umbraco.Architecture.Tests` — the package references Shared and Umbraco only, never another package
- Package tests asserting: unknown property editors are skipped and reported; output failing schema validation is
  rejected whole; no write occurs without an accepted proposal; credentials never appear in API responses, logs or
  diagnostics snapshots
- A render-path test asserting a site with no credentials configured renders unchanged
- [ADR-0002](0002-dependency-boundaries.md), [ADR-0009](0009-licensing-signed-offline-licences.md),
  [ADR-0015](0015-render-path-no-external-calls.md)
