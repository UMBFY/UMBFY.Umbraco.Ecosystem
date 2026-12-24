# ADR-0025: Content Studio is a content engine for any Umbraco site and any AI model

- **Status:** Proposed
- **Date:** 2026-12-23
- **Scope:** Content Studio product family
- **Amends:** [ADR-0018](0018-content-generation-schema-driven-byok.md), [ADR-0020](0020-content-studio-modular-ai-providers.md).
  [ADR-0023](0023-content-studio-independent-of-umbraco-ai.md) is unchanged.

## Context

The owner set the direction: Content Studio serves **any Umbraco site**, works with **any AI model** without depending on
Umbraco.AI, and focuses on **content**: what to write for marketing, search and AI answer tools, which blocks suit it,
translation, and images. The previous plan produced block suggestions without content and had one provider package.

## Decision

1. **Content first.** Every feature produces reviewable content for an existing schema. Content Studio never creates
   document types, data types or templates, and never publishes.
2. **Any site.** Core knows no Starter Kit type. Custom property editors join through an adapter contract in Shared; an
   editor without an adapter is skipped and reported, never guessed.
3. **Any model.** `ContentStudio.AI.OpenAICompatible` covers services with a Chat Completions compatible API, including
   self-hosted ones. A dedicated provider package is added only for a service this one cannot serve well.
4. **Server validation is the contract.** Models may lack schema enforcement, so core validates every answer and retries
   with the reasons. No feature may rely on a provider guarantee.
5. **One pipeline.** Text, translation, block content and image suggestions share jobs, consent, proposals, approval,
   draft apply and revert.
6. **Generated images stay private until approved.** Umbraco media has no draft state, so nothing enters the media library
   before a person approves it.

## Consequences

- The Starter Kit gets adapters like any other package and no special treatment in core.
- Weaker models give weaker content. The compatibility modes make them usable, not equal.
- Milestones M4.3 to M4.8 are replaced by the plan in
  [CONTENT-ENGINE-DESIGN.md](../../packages/ContentStudio/CONTENT-ENGINE-DESIGN.md).

## Enforced by

- `DependencyBoundaryTests`: provider packages reference AI.Abstractions only; no Umbraco.AI reference in the family.
