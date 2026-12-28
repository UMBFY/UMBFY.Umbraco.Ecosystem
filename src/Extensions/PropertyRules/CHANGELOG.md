# Changelog — UMBFY Property Rules

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses
[semantic versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- On a site with the UMBFY Hub, the page with rule problems stands under **UMBFY › Property Rules** instead of as a tab in
  Settings. Without the Hub nothing changes, and the package still does not need it.
- That page has a title, a description and Refresh at the top, and the width of the other pages.

## [0.1.0] - 2026-12-07

First public release. Free, standalone and MIT: no UMBFY Hub, no licence, no account, no
telemetry and no outbound HTTP at runtime.

### Added

- Initial package: conditional visibility, editability and validation for Document Type and
  Element Type properties, driven by a structured rule model (no expressions, no scripting).
- Rule domain model with nestable `and`/`or`/`not` condition groups over a closed operator
  registry, and per-target `onMatch` / `onMismatch` action sets.
- Deterministic evaluation engine with priority-based conflict resolution, dependency graph
  and cycle detection.
- Rule persistence in the host Umbraco database via `PackageMigrationPlan`, keyed on stable
  property GUIDs so renaming a property alias does not break a rule.
- Validator and diagnostics covering missing content types and properties, inapplicable and
  unknown operators, invalid regular expressions, conflicting actions, hidden-and-required
  combinations and conflicts with the content type's own Mandatory setting.
- Backoffice runtime built on Umbraco's own `UmbVariantPropertyGuardManager`, resolving per
  dataset: documents, Block List, Block Grid, nested blocks and a block's settings Element
  Type, each instance independent of its neighbours, with no DOM scraping and no polling. A
  hidden property keeps its value; the package never clears one.
- Rule management UI: a Property Rules tab on the Document Type and Element Type workspace,
  a rule editor with a property picker that offers only the operators a property's editor
  supports, and a Settings dashboard reporting rule health.
- Management API under `/umbraco/management/api/v1/umbfy/property-rules`, with backoffice
  authorization, schema and runtime feeds, validation and diagnostics.
- Server-side enforcement of conditional mandatory on publish, cancelling the publish with a
  per-property, per-culture, per-block message and leaving draft saves alone. Enforcement
  does not fail open: `UMBFY:PropertyRules:OnValidationFailure` chooses between `Block`
  (default) and `Allow`, and `EnforceOnPublish` turns it off.
- Emptiness decided per property editor, so a cleared Multi URL Picker (`"[]"`), an emptied
  Rich Text editor (`"<p></p>"`) and an emptied block collection all count as empty. The C#
  and TypeScript implementations are held together by one shared fixture corpus.
- Import and export of rules as JSON: the whole payload is planned and validated before
  anything is written, then committed in a single scope, so a failure rolls the batch back.
  Cross-environment imports resolve property references by key, and by alias only when the
  administrator allows it, refusing an alias that is unknown or ambiguous rather than
  attaching a rule to the wrong property.
- English and Arabic UI text.

### Compatibility

- Umbraco `[17.0.0, 19.0.0)`; built, unit-tested and driven at runtime on 17.6.2 LTS and
  18.1.1 STS.
