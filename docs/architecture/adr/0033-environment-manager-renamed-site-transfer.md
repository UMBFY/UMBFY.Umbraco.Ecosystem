# ADR-0033: Environment Manager is renamed Site Transfer

- **Status:** Proposed
- **Date:** 2026-12-27
- **Scope:** UMBFY.Umbraco.SiteTransfer (was UMBFY.Umbraco.EnvironmentManager)

## Context

The package moves schema, content and media between Umbraco sites (ADR-0032). "Environment Manager" reads as hosting or
server configuration. The package is not on nuget.org yet, and a package id cannot be changed after it is published.
Deploy, Sync and Publisher are names of existing Umbraco products.

## Decision

1. The package is **Site Transfer**, `UMBFY.Umbraco.SiteTransfer`. Id, namespaces, settings section
   (`UMBFY:SiteTransfer`), section alias, permissions, routes and assets all follow.
2. What is stored or issued keeps the former name: table names, the migration plan and its states, the data protection
   purpose, the licence file location and licence feature keys.
3. Licences issued for the former package id are accepted. New ones are issued for the new id.
4. An "environment" is still what a site is called in the package: Local, Staging, Production.
5. Earlier ADRs and delivery records are not rewritten.

## Consequences

- Test installations update their settings and permissions, and upgrade both sites together.
- The product in the Portal, licence signing and the page on docs.umbfy.com need the new id and address.
- Changing a stored name later needs a migration.

## Enforced by

`FormerNameTests` in `src/Extensions/SiteTransfer/tests/UMBFY.Umbraco.SiteTransfer.Tests`.
