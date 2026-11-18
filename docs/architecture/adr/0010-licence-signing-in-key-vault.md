# ADR-0010: The licence signing key lives in Azure Key Vault; test keys never count in Production

- **Status:** Accepted
- **Date:** 2026-10-25 (recorded; PR #284)
- **Scope:** Platform API, Admin, packages that verify licences

## Context

Whoever holds the private signing key can mint licences for every customer. It must not sit in config files, CI
secrets or developer machines. Development and E2E tests still need to sign licences.

## Decision

- Production signing uses `KeyVaultUmbfyLicenseSigner`: Key Vault signs (RS256) and the private key never leaves the
  vault. The API's managed identity needs only the **Key Vault Crypto User** role on that key.
- Operators issue licence keys from **Admin**; the API signs and records them (`IssuedLicenceKey`).
- Development signing uses a local PEM (`tools/SignTestLicense`, or the Starter Kit issuer with
  `UMBFY__StarterKit__Licensing__Issuer__PrivateKeyFile`) that is never committed.
- Test public keys are trusted only outside Production (`EnvironmentManagerTrustedKeys`: never when
  `IsProduction()`); the production Docker image deletes test keys and fails the build if any remain.
- Key rotation: add the new public key (new key id) to the packages first, release, then switch signing.

## Consequences

- Losing Key Vault access stops new licence issuance, not existing sites (they verify offline).
- Private keys, PEMs and `deploy/docker/secrets/` are never committed.

## Enforced by

- `src/Ecosystem/UMBFY.Ecosystem.Infrastructure/Licensing/LicenceSigning.cs`
- `src/Extensions/EnvironmentManager/UMBFY.Umbraco.EnvironmentManager/Licensing/EnvironmentManagerTrustedKeys.cs`
- `deploy/docker/Dockerfile` (test key removal check)
- [docs/runbooks/license-issuance-failure.md](../../runbooks/license-issuance-failure.md)
