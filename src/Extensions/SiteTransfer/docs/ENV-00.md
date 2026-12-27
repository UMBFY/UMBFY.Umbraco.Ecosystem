# ENV-00 — Environment Manager Foundation

## Purpose

Create the Environment Manager package foundation inside the UMBFY ecosystem using existing package conventions.

## In scope

- Package identity and scaffolding
- Domain foundation (environment, capabilities, snapshots, comparison)
- Persistence for registered environment metadata
- Management API for local metadata
- Backoffice section foundation
- Deny-by-default remote mutation safety
- Tests, docs, CI/build integration

## Out of scope

ENV-00 does not perform environment promotion, synchronization, or remote environment mutation.

Also excluded: schema/content/media promotion, rollback, deployments, Hub deployment, NuGet/app/Azure deployment, automatic conflict resolution, live licensing.

## Validation gate

Restore, backend build, frontend build, tests, package boot, migrations, Management API, backoffice extension, architecture tests, existing package regression, no remote mutation path, no insecure secrets persistence.
