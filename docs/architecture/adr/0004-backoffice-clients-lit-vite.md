# ADR-0004: Backoffice UI in Lit + TypeScript + Vite, shipped as static web assets

- **Status:** Accepted
- **Date:** 2026-10-25 (recorded)
- **Scope:** All packages with backoffice UI

## Context

The Umbraco 14+ backoffice is a Web Components application. Package consumers must not need Node.js.

## Decision

- Each package has `UMBFY.Umbraco.<Name>/Client/` (an npm workspace) written in TypeScript + Lit, built with Vite.
- Vite writes the bundle into the Razor Class Library's `wwwroot/App_Plugins/UMBFY.<Name>/`, so `dotnet pack` ships it
  as static web assets. The nupkg needs no Node.js at install time.
- `@umbraco/*` and `@umbraco-cms/*` stay **external** (never bundled); the backoffice provides them.
- Cross-package UI helpers live in `src/Shared/Backoffice` (`@umbfy/umbraco-shared-backoffice`).

## Consequences

- After changing a client, rebuild it (`npm run build:<package>`, e.g. `build:starter-kit`) before `dotnet build`,
  or the host serves stale assets.
- Stale static-web-asset manifests after branch switches are fixed by deleting the project's `obj/` and
  `wwwroot/App_Plugins/` output.
- Generated client files (for example the Starter Kit's `variants.generated.ts`) are produced by tests with
  `UMBFY_UPDATE_GENERATED=1`, never edited by hand.

## Enforced by

- `package.json` workspaces and scripts (`build`, `lint`, `check`, `test`)
- Each package's `Client/vite.config.*` (`rollupOptions.external`)
