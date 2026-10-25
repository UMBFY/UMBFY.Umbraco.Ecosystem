# ADR-0013: Theme engine: recipe → semantic tokens → hashed, scoped CSS

- **Status:** Accepted
- **Date:** 2026-10-25 (recorded; SK-08.3, semantic tokens SK-08.4.1)
- **Scope:** Starter Kit

## Context

Agencies need many brand looks per install (per site, even per page), editable in the backoffice, readable (WCAG),
fast, cacheable, and safe on load-balanced servers.

## Decision

- A Theme is content (a Theme node) holding a **recipe**; the recipe compiles to **semantic tokens**
  (`--umbfy-…` custom properties) that every component's CSS reads. Components never hard-code colours or fonts.
- Each published theme is compiled once to `/assets/umbfy/themes/umbfy-theme.{hash}.css` with an immutable cache
  header, scoped to `[data-umbfy-theme="umbfy.design.{nodeKey:N}"]`. A change gives a new hash, so no purge is
  needed; servers that lack the file regenerate it.
- Contrast is checked against WCAG when themes are built and edited; foregrounds can be derived automatically.
- Google fonts can be self-hosted (downloaded once, served from `/assets/umbfy/fonts/`) so visitors never contact
  Google.

## Consequences

- New visual options are new tokens + recipe fields + designer controls, not per-component CSS.

## Enforced by

- `ThemeEngine/` and `ThemeEngine/Designer/` (`ThemeRecipe.CurrentSchemaVersion`)
- [docs/packages/StarterKit/THEME-DESIGNER.md](../../packages/StarterKit/THEME-DESIGNER.md), [GLOBAL-STYLE-TOKENS.md](../../packages/StarterKit/GLOBAL-STYLE-TOKENS.md)
