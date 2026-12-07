# ADR-0016: Production hosting of the Umbraco site as a hardened Linux Docker stack

- **Status:** Accepted
- **Date:** 2026-10-25 (recorded; PRs #287 / #290)
- **Scope:** `deploy/docker`

## Context

Sites built on the packages need a repeatable, secure production deployment on a plain Linux server.

## Decision

- `deploy/docker`: Caddy (TLS, security headers, reverse proxy, health-gated) → web (Umbraco, non-root uid 1654,
  read-only app files, all capabilities dropped, `no-new-privileges`) → SQL Server on an internal network.
- Secrets come from files in `/run/secrets` (`__` in the file name maps to `:`), generated once by
  `deploy/docker/scripts/new-secrets.sh`; nothing secret is passed as an environment variable or committed.
- Nothing development-only ships: no test licence keys, no Development/local settings, no Docker E2E control code;
  the image build fails if any are present.
- `GET /healthz` is 200 only when Umbraco is fully running; Docker and Caddy use it; Caddy hides it publicly.
- Writable paths are explicit (`umbraco/`, `wwwroot/media`, `wwwroot/css`, `wwwroot/scripts`, `Views/`,
  `/data/keys`); logs also go to stdout.
- Base images come from mcr.microsoft.com; Node is installed from nodejs.org with SHA-256 verification (no Docker Hub).

## Consequences

- A package that writes to a new path at runtime must add it to the writable list.
- The Environment Manager Docker harness (`tests/EnvironmentManager/Docker`) is test-only and never production.

## Enforced by

- `deploy/docker/Dockerfile`, `deploy/docker/compose.yaml`, [deploy/docker/README.md](../../../deploy/docker/README.md)
