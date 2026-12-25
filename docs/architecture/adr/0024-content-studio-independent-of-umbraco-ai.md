# ADR-0024: Content Studio AI remains independent of Umbraco.AI

- **Status:** Accepted — 2026-12-05 (owner M3.9.3 security/release hardening brief, `harikrishna43`)
- **Date:** 2026-12-05
- **Scope:** Content Studio product family (core + AI.Abstractions + AI provider packages)
- **Amends / complements:** [ADR-0018](0018-content-generation-schema-driven-byok.md),
  [ADR-0027](0027-content-studio-modular-ai-providers.md), [ADR-0002](0002-dependency-boundaries.md)

## Context

Umbraco ships an optional `Umbraco.AI` surface. Content Studio already owns its own AI abstractions, provider packages,
credential store, egress gateway and job orchestration (ADR-0027). Coupling to `Umbraco.AI` would:

1. Create direct or transitive package dependencies outside UMBFY’s AI family allow-list.
2. Force customers onto Umbraco’s AI distribution and credential model instead of BYOK / SIWC choices already decided.
3. Blur ownership of prompts, retention, authorization and fail-closed behaviour that Content Studio must control.

UMBFY may study `Umbraco.AI` as a **competitive and technical reference** only. Reference study must never become a
compile-time, NuGet or runtime dependency.

## Decision

1. **UMBFY Content Studio must remain independent of Umbraco.AI.**
2. Do **not** introduce direct or transitive `Umbraco.AI` / `Umbraco.Cms.AI` package or project references in
   `UMBFY.Umbraco.ContentStudio`, `UMBFY.Umbraco.ContentStudio.AI.Abstractions`, or any `UMBFY.Umbraco.ContentStudio.AI.*`
   provider package.
3. Maintain **UMBFY-owned** AI abstractions, providers and orchestration (ADR-0027). Discovery stays DI/composer-based
   within the Content Studio AI family.
4. Deterministic features (inventory, health/SEO, business intelligence, knowledge extraction) must keep working with
   **zero** AI packages and **zero** Umbraco.AI packages installed.
5. Architecture regression tests must fail the build if any Content Studio family csproj or assembly references an
   Umbraco.AI package id / assembly name.

## Consequences

- Contributors may read public Umbraco.AI docs or source for inspiration; they must re-implement needed ideas behind
  UMBFY contracts.
- No shared types, HTTP clients, credential stores or workers with Umbraco.AI.
- Future Umbraco platform AI features are optional customer choices outside Content Studio’s dependency graph.

## Enforced by

- `tests/UMBFY.Umbraco.Architecture.Tests/DependencyBoundaryTests.cs` — Content Studio family must not reference
  Umbraco.AI assemblies; csproj PackageReference/ProjectReference scan for Umbraco.AI identifiers.
- ADR-0027 family allow-list tests (core → Abstractions only; providers → Abstractions only).
- Package docs: `docs/packages/ContentStudio/ARCHITECTURE.md`, `M3-AI-PROVIDERS.md`, `AGENTS.md`.
