# Changelog — UMBFY Property Rules

All notable changes to this package are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the package uses
[semantic versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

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
